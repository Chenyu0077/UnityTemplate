//------------------------------
// ZEngine
// 动态分类音频管理器
//------------------------------

using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Audio;
using ZEngine.Core;
using ZEngine.Manager.Log;
using ZEngine.Manager.Resource;

namespace ZEngine.Manager.Audio
{
    /// <summary>
    /// 框架不内置业务分类；业务层通过 RegisterLayer 注册字符串逻辑层，并决定混音路由。
    /// 混音组与暴露参数是构建内的稳定资产，业务层仅选择和映射，不在运行时创建 AudioMixer 结构。
    /// </summary>
    public class AudioManager : ManagerSingleton<AudioManager>, IManager, IAudioManager
    {
        private const int DefaultPrewarmVoiceCount = 24;
        private const int DefaultMaxVoiceCount = 48;
        private const float SilenceDecibels = -80f;

        private sealed class Channel
        {
            public readonly AudioSource Primary;
            public readonly AudioSource Secondary;
            public bool PrimaryIsActive = true;
            public bool IsMuted;
            public float Volume = 1f;
            public string MixerGroupName;
            public string MixerVolumeParameter;
            public FadeOperation Fade;

            public AudioSource ActiveSource { get { return PrimaryIsActive ? Primary : Secondary; } }
            public AudioSource StandbySource { get { return PrimaryIsActive ? Secondary : Primary; } }

            public Channel(string layer, Transform parent)
            {
                Primary = CreateSource("[频道_" + layer + "]", parent);
                Secondary = CreateSource("[频道_" + layer + "（淡入淡出）]", parent);
            }
        }

        private sealed class FadeOperation
        {
            public AudioSource From;
            public AudioSource To;
            public float Duration;
            public float Elapsed;
        }

        private sealed class PooledVoice
        {
            public readonly AudioSource Source;
            public bool Active;
            public bool UseDistance;
            public bool UseSpatial2D;
            public Vector3 WorldPosition;
            public float BaseVolume;
            public float MinDistance;
            public float MaxDistance;
            public string Layer;
            public int Priority;
            public ulong StartedOrder;

            public PooledVoice(int index, Transform parent)
            {
                Source = CreateSource("[短音效_" + index + "]", parent);
            }

            public void Stop()
            {
                if (Source != null)
                {
                    Source.Stop();
                    Source.clip = null;
                    Source.loop = false;
                    Source.panStereo = 0f;
                }
                Active = false;
                UseDistance = false;
                UseSpatial2D = false;
                Layer = null;
            }
        }

        private readonly Dictionary<string, AssetAudio> _assets = new Dictionary<string, AssetAudio>(500, StringComparer.Ordinal);
        private readonly Dictionary<string, HashSet<string>> _assetOwners = new Dictionary<string, HashSet<string>>(500, StringComparer.Ordinal);
        private readonly Dictionary<string, Channel> _channels = new Dictionary<string, Channel>(StringComparer.Ordinal);
        private readonly List<PooledVoice> _voices = new List<PooledVoice>(DefaultMaxVoiceCount);
        private readonly Dictionary<string, uint> _playRequestVersions = new Dictionary<string, uint>(StringComparer.Ordinal);
        private readonly Dictionary<string, uint> _oneShotCancellationVersions = new Dictionary<string, uint>(StringComparer.Ordinal);
        private readonly Dictionary<string, AudioMixerGroup> _mixerGroups = new Dictionary<string, AudioMixerGroup>(StringComparer.Ordinal);
        private readonly HashSet<string> _unavailableMixerVolumeParameters = new HashSet<string>(StringComparer.Ordinal);

        private Transform _soundListener;
        private AudioMixer _mixer;
        private string _masterMixerVolumeParameter;
        private float _masterVolume = 1f;
        private bool _masterMuted;
        private int _maxConcurrentSounds = DefaultMaxVoiceCount;
        private ulong _voiceOrder;
        private int _requestedOneShots;
        private int _startedOneShots;
        private int _droppedOneShots;
        private int _stolenOneShots;

        public void OnInit(object param)
        {
            if (!ZEngineMain.Contains(typeof(ResourceManager)))
                throw new Exception(nameof(AudioManager) + "依赖于" + nameof(ResourceManager));
            if (!ZEngineMain.Contains(typeof(LogManager)))
                throw new Exception(nameof(AudioManager) + "依赖于" + nameof(LogManager));

            _root = new GameObject("[Z][音频管理器]");
            GameObject.DontDestroyOnLoad(_root);
            for (int i = 0; i < DefaultPrewarmVoiceCount; i++)
                _voices.Add(new PooledVoice(i, _root.transform));
        }

        public void OnUpdate()
        {
            TryResolveSoundListener();
            UpdateFades();
            UpdateVoices();
        }

        public void OnGUI() { }

        public void OnDestroy()
        {
            ReleaseAll();
            DestroySingleton();
        }

        #region 动态逻辑层与混音器配置

        public bool RegisterLayer(string layer, AudioLayerSettings settings)
        {
            layer = NormalizeLayerName(layer);
            settings = NormalizeLayerSettings(settings);

            Channel channel;
            if (_channels.TryGetValue(layer, out channel))
            {
                ApplyLayerSettings(channel, settings);
                RefreshActiveVoiceMixerRouting(layer);
                RefreshChannelVolume(layer);
                return false;
            }

            channel = new Channel(layer, _root.transform);
            _channels.Add(layer, channel);
            _playRequestVersions.Add(layer, 0);
            _oneShotCancellationVersions.Add(layer, 0);
            ApplyLayerSettings(channel, settings);
            RefreshChannelVolume(layer);
            return true;
        }

        public bool UnregisterLayer(string layer)
        {
            layer = NormalizeLayerName(layer);
            Channel channel;
            if (!_channels.TryGetValue(layer, out channel))
                return false;

            // 注销时仍要移除该逻辑层的所有权；否则资源会变成无法通过公开接口回收的孤儿缓存。
            // 当前注销语义会回收仅属于该逻辑层的资源；共享资源保留给仍在使用它的逻辑层。
            Release(layer);

            _channels.Remove(layer);
            _playRequestVersions.Remove(layer);
            _oneShotCancellationVersions.Remove(layer);
            UnityEngine.Object.Destroy(channel.Primary.gameObject);
            UnityEngine.Object.Destroy(channel.Secondary.gameObject);
            return true;
        }

        public bool HasLayer(string layer)
        {
            return !string.IsNullOrWhiteSpace(layer) && _channels.ContainsKey(layer.Trim());
        }

        public void ConfigureMixer(AudioMixer mixer, string masterVolumeParameter = null)
        {
            _mixer = mixer;
            _masterMixerVolumeParameter = NormalizeOptionalName(masterVolumeParameter);
            _mixerGroups.Clear();
            _unavailableMixerVolumeParameters.Clear();
            foreach (Channel channel in _channels.Values)
                ApplyChannelMixerRouting(channel);
            RefreshActiveVoiceMixerRouting();
            RefreshAllVolumes();
        }

        #endregion

        #region 资源生命周期

        public AudioSource GetAudioSource(string layer)
        {
            return GetChannel(layer).ActiveSource;
        }

        public void Preload(string location, string layer)
        {
            location = NormalizeLocation(location);
            if (location == null)
                return;
            layer = NormalizeLayerName(layer);
            GetChannel(layer);
            GetOrCreateAsset(location, layer).Load(null).Forget(Debug.LogException);
        }

        public void ReleaseAll()
        {
            StopAllOneShots();
            foreach (KeyValuePair<string, Channel> pair in _channels)
            {
                _playRequestVersions[pair.Key] = _playRequestVersions[pair.Key] + 1;
                Channel channel = pair.Value;
                channel.Primary.Stop();
                channel.Secondary.Stop();
                channel.Primary.clip = null;
                channel.Secondary.clip = null;
                channel.Fade = null;
            }

            foreach (AssetAudio asset in _assets.Values)
                asset.UnLoad();
            _assets.Clear();
            _assetOwners.Clear();
        }

        public void Release(string layer)
        {
            layer = NormalizeLayerName(layer);
            Stop(layer);
            List<string> locations = new List<string>();
            foreach (KeyValuePair<string, HashSet<string>> pair in _assetOwners)
            {
                if (pair.Value.Contains(layer))
                    locations.Add(pair.Key);
            }
            for (int i = 0; i < locations.Count; i++)
                ReleaseAssetOwner(locations[i], layer);
        }

        public void Release(string layer, string location)
        {
            location = NormalizeLocation(location);
            if (location == null)
                return;
            layer = NormalizeLayerName(layer);
            GetChannel(layer);
            ReleaseAssetOwner(location, layer);
        }

        #endregion

        #region 长驻频道（音乐/环境循环）

        public void PlayChannel(string layer, string location, bool loop, float fadeSeconds = 0f)
        {
            location = NormalizeLocation(location);
            if (location == null)
                return;

            layer = NormalizeLayerName(layer);
            Channel requestedChannel = GetChannel(layer);
            uint requestVersion = _playRequestVersions[layer] + 1;
            _playRequestVersions[layer] = requestVersion;
            AssetAudio asset = GetOrCreateAsset(location, layer);
            asset.Load(delegate(AudioClip clip)
            {
                if (!IsChannelRequestCurrent(layer, requestedChannel, requestVersion) || clip == null || !IsAssetOwnedBy(location, layer))
                    return;
                PlayChannelClip(layer, clip, loop, fadeSeconds);
            }).Forget(Debug.LogException);
        }

        public void PlayChannel(string layer, AudioClip clip, bool loop, float fadeSeconds = 0f)
        {
            if (clip == null)
                return;
            layer = NormalizeLayerName(layer);
            GetChannel(layer);
            _playRequestVersions[layer] = _playRequestVersions[layer] + 1;
            PlayChannelClip(layer, clip, loop, fadeSeconds);
        }

        private void PlayChannelClip(string layer, AudioClip clip, bool loop, float fadeSeconds)
        {
            Channel channel = GetChannel(layer);
            AudioSource current = channel.ActiveSource;
            AudioSource next = channel.StandbySource;
            if (current.isPlaying && current.clip == clip && current.loop == loop)
                return;

            next.Stop();
            next.clip = clip;
            next.loop = loop;
            next.pitch = 1f;
            next.volume = 0f;
            next.Play();

            float directVolume = GetDirectVolume(layer);
            if (!current.isPlaying || fadeSeconds <= 0f)
            {
                current.Stop();
                current.clip = null;
                next.volume = directVolume;
                channel.PrimaryIsActive = !channel.PrimaryIsActive;
                channel.Fade = null;
                return;
            }

            channel.Fade = new FadeOperation
            {
                From = current,
                To = next,
                Duration = Mathf.Max(0.01f, fadeSeconds),
                Elapsed = 0f,
            };
            channel.PrimaryIsActive = !channel.PrimaryIsActive;
        }

        #endregion

        #region 一次性音效（短音效）

        public void PlaySound(string location, string layer, float volume = 1f, float pitch = 1f)
        {
            location = NormalizeLocation(location);
            if (location == null)
                return;
            layer = NormalizeLayerName(layer);
            GetChannel(layer);
            if (IsMute(layer))
                return;

            AudioPlayOptions options = AudioPlayOptions.Default2D;
            options.Layer = layer;
            options.Volume = Mathf.Clamp01(volume);
            options.Pitch = pitch;
            QueueOneShot(location, Normalize(options, false), false, Vector3.zero);
        }

        public void PlaySound(AudioClip clip, string layer, float volume = 1f, float pitch = 1f)
        {
            if (clip == null)
                return;
            layer = NormalizeLayerName(layer);
            GetChannel(layer);
            if (IsMute(layer))
                return;

            AudioPlayOptions options = AudioPlayOptions.Default2D;
            options.Layer = layer;
            options.Volume = Mathf.Clamp01(volume);
            options.Pitch = pitch;
            PlayOneShotClip(clip, Normalize(options, false), false, Vector3.zero);
        }

        public void PlaySound(AudioSource audioSource, string location, string layer)
        {
            if (audioSource == null || !audioSource.isActiveAndEnabled)
                return;
            location = NormalizeLocation(location);
            if (location == null)
                return;
            layer = NormalizeLayerName(layer);
            Channel requestedChannel = GetChannel(layer);
            if (IsMute(layer))
                return;

            uint cancellationVersion = _oneShotCancellationVersions[layer];
            AssetAudio asset = GetOrCreateAsset(location, layer);
            asset.Load(delegate(AudioClip clip)
            {
                if (clip != null && audioSource != null && audioSource.isActiveAndEnabled &&
                    IsAssetOwnedBy(location, layer) && IsOneShotRequestCurrent(layer, requestedChannel, cancellationVersion))
                {
                    Channel channel = GetChannel(layer);
                    audioSource.outputAudioMixerGroup = ResolveMixerGroup(channel.MixerGroupName);
                    audioSource.PlayOneShot(clip, GetDirectVolume(layer));
                }
            }).Forget(Debug.LogException);
        }

        public void SetSoundListener(Transform listener)
        {
            _soundListener = listener;
        }

        public void PlaySoundAtPosition(string location, Vector3 worldPosition, AudioPlayOptions options)
        {
            location = NormalizeLocation(location);
            if (location == null)
                return;
            options = Normalize(options, true);
            if (IsMute(options.Layer))
                return;
            QueueOneShot(location, options, true, worldPosition);
        }

        public void PlaySoundAtPosition(AudioClip clip, Vector3 worldPosition, AudioPlayOptions options)
        {
            if (clip == null)
                return;
            options = Normalize(options, true);
            if (IsMute(options.Layer))
                return;
            PlayOneShotClip(clip, options, true, worldPosition);
        }

        public void StopAllOneShots()
        {
            List<string> layers = new List<string>(_oneShotCancellationVersions.Keys);
            for (int i = 0; i < layers.Count; i++)
            {
                string layer = layers[i];
                _oneShotCancellationVersions[layer] = _oneShotCancellationVersions[layer] + 1;
            }
            for (int i = 0; i < _voices.Count; i++)
                _voices[i].Stop();
        }

        public int GetActiveOneShotCount()
        {
            int count = 0;
            for (int i = 0; i < _voices.Count; i++)
            {
                if (_voices[i].Active)
                    count++;
            }
            return count;
        }

        public void SetMaxConcurrentSounds(int maxConcurrentSounds)
        {
            _maxConcurrentSounds = Mathf.Max(1, maxConcurrentSounds);
            while (GetActiveOneShotCount() > _maxConcurrentSounds && StopLowestPriorityVoice())
            {
            }
        }


        private void QueueOneShot(string location, AudioPlayOptions options, bool useDistance, Vector3 worldPosition)
        {
            Channel requestedChannel = GetChannel(options.Layer);
            uint cancellationVersion = _oneShotCancellationVersions[options.Layer];
            AssetAudio asset = GetOrCreateAsset(location, options.Layer);
            asset.Load(delegate(AudioClip clip)
            {
                if (clip != null && IsOneShotRequestCurrent(options.Layer, requestedChannel, cancellationVersion) &&
                    !IsMute(options.Layer) && IsAssetOwnedBy(location, options.Layer))
                {
                    PlayOneShotClip(clip, options, useDistance, worldPosition);
                }
            }).Forget(Debug.LogException);
        }

        private void PlayOneShotClip(AudioClip clip, AudioPlayOptions options, bool useDistance, Vector3 worldPosition)
        {
            _requestedOneShots++;
            bool stoleExistingVoice;
            PooledVoice voice = AcquireVoice(options, out stoleExistingVoice);
            if (voice == null)
            {
                _droppedOneShots++;
                return;
            }
            if (stoleExistingVoice)
                _stolenOneShots++;

            Channel channel = GetChannel(options.Layer);
            voice.Source.Stop();
            voice.Source.clip = clip;
            voice.Source.loop = options.Loop;
            voice.Source.pitch = GetPitch(options);
            voice.Source.priority = Mathf.Clamp(256 - options.Priority * 2, 0, 256);
            voice.Source.transform.position = worldPosition;
            voice.Source.outputAudioMixerGroup = ResolveMixerGroup(channel.MixerGroupName);

            voice.Active = true;
            voice.UseDistance = useDistance;
            voice.UseSpatial2D = useDistance && options.EnableSpatial2D;
            voice.WorldPosition = worldPosition;
            voice.BaseVolume = options.Volume;
            voice.MinDistance = options.MinDistance;
            voice.MaxDistance = options.MaxDistance;
            voice.Layer = options.Layer;
            voice.Priority = options.Priority;
            voice.StartedOrder = ++_voiceOrder;
            voice.Source.volume = CalculateVoiceVolume(voice);
            voice.Source.panStereo = CalculateVoicePan(voice);
            voice.Source.Play();
            _startedOneShots++;
        }

        private bool StopLowestPriorityVoice()
        {
            PooledVoice candidate = null;
            for (int i = 0; i < _voices.Count; i++)
            {
                PooledVoice current = _voices[i];
                if (!current.Active)
                    continue;
                if (candidate == null || current.Priority < candidate.Priority ||
                    (current.Priority == candidate.Priority && current.StartedOrder < candidate.StartedOrder))
                {
                    candidate = current;
                }
            }
            if (candidate == null)
                return false;
            candidate.Stop();
            return true;
        }

        private PooledVoice AcquireVoice(AudioPlayOptions options, out bool stoleExistingVoice)
        {
            stoleExistingVoice = false;

            // 对象池可以在上限较大时扩容；之后降低上限也不重排对象。
            // 因此不能把列表前 N 个对象误认为是唯一可用的 N 个声部。
            if (GetActiveOneShotCount() < _maxConcurrentSounds)
            {
                for (int i = 0; i < _voices.Count; i++)
                {
                    if (!_voices[i].Active)
                        return _voices[i];
                }

                if (_voices.Count < _maxConcurrentSounds)
                {
                    PooledVoice voice = new PooledVoice(_voices.Count, _root.transform);
                    _voices.Add(voice);
                    return voice;
                }
            }

            PooledVoice candidate = null;
            for (int i = 0; i < _voices.Count; i++)
            {
                PooledVoice current = _voices[i];
                if (!current.Active)
                    continue;
                if (candidate == null || current.Priority < candidate.Priority ||
                    (current.Priority == candidate.Priority && current.StartedOrder < candidate.StartedOrder))
                {
                    candidate = current;
                }
            }

            if (candidate == null || candidate.Priority > options.Priority)
                return null;
            candidate.Stop();
            stoleExistingVoice = true;
            return candidate;
        }

        #endregion

        #region 音量与播放控制

        public void Stop(string layer)
        {
            layer = NormalizeLayerName(layer);
            Channel channel = GetChannel(layer);
            _playRequestVersions[layer] = _playRequestVersions[layer] + 1;
            _oneShotCancellationVersions[layer] = _oneShotCancellationVersions[layer] + 1;

            channel.Primary.Stop();
            channel.Secondary.Stop();
            channel.Primary.clip = null;
            channel.Secondary.clip = null;
            channel.Fade = null;
            for (int i = 0; i < _voices.Count; i++)
            {
                if (_voices[i].Active && _voices[i].Layer == layer)
                    _voices[i].Stop();
            }
        }

        public void Mute(bool isMute)
        {
            _masterMuted = isMute;
            RefreshAllVolumes();
        }

        public void Mute(string layer, bool isMute)
        {
            layer = NormalizeLayerName(layer);
            GetChannel(layer).IsMuted = isMute;
            RefreshChannelVolume(layer);
        }

        public bool IsMute(string layer)
        {
            layer = NormalizeLayerName(layer);
            return _masterMuted || GetChannel(layer).IsMuted;
        }

        public void Volume(float volume)
        {
            volume = Mathf.Clamp01(volume);
            foreach (Channel channel in _channels.Values)
                channel.Volume = volume;
            RefreshAllVolumes();
        }

        public void Volume(string layer, float volume)
        {
            layer = NormalizeLayerName(layer);
            GetChannel(layer).Volume = Mathf.Clamp01(volume);
            RefreshChannelVolume(layer);
        }

        public float GetVolume(string layer)
        {
            layer = NormalizeLayerName(layer);
            return GetChannel(layer).Volume;
        }

        public void SetMasterVolume(float volume)
        {
            _masterVolume = Mathf.Clamp01(volume);
            RefreshAllVolumes();
        }

        public float GetMasterVolume()
        {
            return _masterVolume;
        }

        #endregion

        #region 更新与混音辅助

        private void UpdateFades()
        {
            foreach (KeyValuePair<string, Channel> pair in _channels)
            {
                Channel channel = pair.Value;
                FadeOperation fade = channel.Fade;
                if (fade == null)
                    continue;

                fade.Elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(fade.Elapsed / fade.Duration);
                float volume = GetDirectVolume(pair.Key);
                fade.From.volume = volume * (1f - progress);
                fade.To.volume = volume * progress;
                if (progress >= 1f)
                {
                    fade.From.Stop();
                    fade.From.clip = null;
                    fade.To.volume = volume;
                    channel.Fade = null;
                }
            }
        }

        private void UpdateVoices()
        {
            for (int i = 0; i < _voices.Count; i++)
            {
                PooledVoice voice = _voices[i];
                if (!voice.Active)
                    continue;
                if (!voice.Source.isPlaying)
                {
                    voice.Stop();
                    continue;
                }
                voice.Source.volume = CalculateVoiceVolume(voice);
                voice.Source.panStereo = CalculateVoicePan(voice);
            }
        }

        private void RefreshAllVolumes()
        {
            RefreshMasterMixerVolume();
            foreach (string layer in _channels.Keys)
                RefreshChannelVolume(layer);
            for (int i = 0; i < _voices.Count; i++)
            {
                if (_voices[i].Active)
                    _voices[i].Source.volume = CalculateVoiceVolume(_voices[i]);
            }
        }

        private void RefreshChannelVolume(string layer)
        {
            Channel channel = GetChannel(layer);
            RefreshLayerMixerVolume(channel);
            float volume = GetDirectVolume(layer);
            FadeOperation fade = channel.Fade;
            if (fade == null)
            {
                channel.ActiveSource.volume = volume;
                channel.StandbySource.volume = 0f;
                return;
            }

            float progress = Mathf.Clamp01(fade.Elapsed / fade.Duration);
            fade.From.volume = volume * (1f - progress);
            fade.To.volume = volume * progress;
        }

        private void ApplyLayerSettings(Channel channel, AudioLayerSettings settings)
        {
            channel.Volume = settings.Volume;
            channel.IsMuted = settings.IsMuted;
            channel.MixerGroupName = settings.MixerGroupName;
            channel.MixerVolumeParameter = settings.MixerVolumeParameter;
            ApplyChannelMixerRouting(channel);
        }

        private void ApplyChannelMixerRouting(Channel channel)
        {
            AudioMixerGroup group = ResolveMixerGroup(channel.MixerGroupName);
            channel.Primary.outputAudioMixerGroup = group;
            channel.Secondary.outputAudioMixerGroup = group;
        }

        private void RefreshActiveVoiceMixerRouting(string layer = null)
        {
            for (int i = 0; i < _voices.Count; i++)
            {
                PooledVoice voice = _voices[i];
                if (!voice.Active || (layer != null && voice.Layer != layer))
                    continue;

                Channel channel;
                if (_channels.TryGetValue(voice.Layer, out channel))
                    voice.Source.outputAudioMixerGroup = ResolveMixerGroup(channel.MixerGroupName);
            }
        }

        private void RefreshMasterMixerVolume()
        {
            if (HasMasterMixerVolumeParameter())
                TrySetMixerVolumeParameter(_masterMixerVolumeParameter, _masterMuted ? 0f : _masterVolume);
        }

        private void RefreshLayerMixerVolume(Channel channel)
        {
            if (HasLayerMixerVolumeParameter(channel))
                TrySetMixerVolumeParameter(channel.MixerVolumeParameter, channel.IsMuted ? 0f : channel.Volume);
        }

        private bool TrySetMixerVolumeParameter(string parameter, float volume)
        {
            if (_mixer == null || string.IsNullOrEmpty(parameter))
                return false;

            bool succeeded = _mixer.SetFloat(parameter, ToDecibels(volume));
            if (!succeeded && _unavailableMixerVolumeParameters.Add(parameter))
            {
                Debug.LogWarning("[音频管理器] AudioMixer 未暴露音量参数，已回退到 AudioSource 音量控制：" + parameter);
            }
            return succeeded;
        }

        private float CalculateVoiceVolume(PooledVoice voice)
        {
            float attenuation = 1f;
            if (voice.UseDistance && _soundListener != null)
            {
                float distance = Vector2.Distance(
                    new Vector2(_soundListener.position.x, _soundListener.position.y),
                    new Vector2(voice.WorldPosition.x, voice.WorldPosition.y));

                if (voice.MaxDistance <= voice.MinDistance)
                    attenuation = distance <= voice.MinDistance ? 1f : 0f;
                else
                    attenuation = 1f - Mathf.Clamp01(
                        (distance - voice.MinDistance) / (voice.MaxDistance - voice.MinDistance));
            }

            return voice.BaseVolume * attenuation * GetDirectVolume(voice.Layer);
        }

        /// <summary>
        /// 计算二维左右声像。该算法只使用 XY 平面，不开启 Unity 的 3D Spatial Audio；
        /// 声源位于监听器右侧时返回正值，左侧时返回负值，正前/后方保持居中。
        /// </summary>
        private float CalculateVoicePan(PooledVoice voice)
        {
            if (!voice.UseSpatial2D || _soundListener == null)
                return 0f;

            Vector2 offset = new Vector2(
                voice.WorldPosition.x - _soundListener.position.x,
                voice.WorldPosition.y - _soundListener.position.y);
            if (offset.sqrMagnitude <= 0.0001f)
                return 0f;

            Vector2 listenerRight = new Vector2(_soundListener.right.x, _soundListener.right.y);
            if (listenerRight.sqrMagnitude <= 0.0001f)
                listenerRight = Vector2.right;

            return Mathf.Clamp(Vector2.Dot(offset.normalized, listenerRight.normalized), -1f, 1f);
        }
        private float GetDirectVolume(string layer)
        {
            Channel channel = GetChannel(layer);
            float master = HasMasterMixerVolumeParameter() ? 1f : (_masterMuted ? 0f : _masterVolume);
            float category = HasLayerMixerVolumeParameter(channel) ? 1f : (channel.IsMuted ? 0f : channel.Volume);
            return master * category;
        }

        private bool HasMasterMixerVolumeParameter()
        {
            return _mixer != null && !string.IsNullOrEmpty(_masterMixerVolumeParameter) &&
                   !_unavailableMixerVolumeParameters.Contains(_masterMixerVolumeParameter);
        }

        private bool HasLayerMixerVolumeParameter(Channel channel)
        {
            return _mixer != null && !string.IsNullOrEmpty(channel.MixerVolumeParameter) &&
                   !_unavailableMixerVolumeParameters.Contains(channel.MixerVolumeParameter);
        }

        private AudioMixerGroup ResolveMixerGroup(string groupName)
        {
            if (_mixer == null || string.IsNullOrEmpty(groupName))
                return null;

            AudioMixerGroup group;
            if (_mixerGroups.TryGetValue(groupName, out group))
                return group;

            AudioMixerGroup[] candidates = _mixer.FindMatchingGroups(groupName);
            group = null;
            for (int i = 0; i < candidates.Length; i++)
            {
                if (candidates[i].name == groupName)
                {
                    group = candidates[i];
                    break;
                }
            }

            _mixerGroups.Add(groupName, group);
            if (group == null)
                Debug.LogWarning("[音频管理器] 未在已配置的 AudioMixer 中找到混音组：" + groupName);
            return group;
        }

        private void TryResolveSoundListener()
        {
            if (_soundListener != null)
                return;

            Camera mainCamera = Camera.main;
            if (mainCamera != null)
                _soundListener = mainCamera.transform;
        }

        private AssetAudio GetOrCreateAsset(string location, string layer)
        {
            AssetAudio asset;
            if (!_assets.TryGetValue(location, out asset))
            {
                asset = new AssetAudio(location);
                _assets.Add(location, asset);
            }

            TrackAssetOwner(location, layer);
            return asset;
        }

        private void TrackAssetOwner(string location, string layer)
        {
            HashSet<string> owners;
            if (!_assetOwners.TryGetValue(location, out owners))
            {
                owners = new HashSet<string>(StringComparer.Ordinal);
                _assetOwners.Add(location, owners);
            }

            owners.Add(layer);
        }

        private bool IsAssetOwnedBy(string location, string layer)
        {
            HashSet<string> owners;
            return _assetOwners.TryGetValue(location, out owners) && owners.Contains(layer);
        }

        private void ReleaseAssetOwner(string location, string layer)
        {
            HashSet<string> owners;
            if (!_assetOwners.TryGetValue(location, out owners) || !owners.Remove(layer))
                return;

            if (owners.Count > 0)
                return;

            _assetOwners.Remove(location);

            AssetAudio asset;
            if (_assets.TryGetValue(location, out asset))
            {
                asset.UnLoad();
                _assets.Remove(location);
            }
        }

        private bool IsChannelRequestCurrent(string layer, Channel requestedChannel, uint requestVersion)
        {
            Channel currentChannel;
            uint currentVersion;
            return _channels.TryGetValue(layer, out currentChannel) && ReferenceEquals(currentChannel, requestedChannel) &&
                   _playRequestVersions.TryGetValue(layer, out currentVersion) && currentVersion == requestVersion;
        }

        private bool IsOneShotRequestCurrent(string layer, Channel requestedChannel, uint cancellationVersion)
        {
            Channel currentChannel;
            uint currentVersion;
            return _channels.TryGetValue(layer, out currentChannel) && ReferenceEquals(currentChannel, requestedChannel) &&
                   _oneShotCancellationVersions.TryGetValue(layer, out currentVersion) && currentVersion == cancellationVersion;
        }

        private static string NormalizeLocation(string location)
        {
            return string.IsNullOrWhiteSpace(location) ? null : location.Trim();
        }

        private Channel GetChannel(string layer)
        {
            layer = NormalizeLayerName(layer);
            Channel channel;
            if (!_channels.TryGetValue(layer, out channel))
                throw new InvalidOperationException(
                    "音频逻辑层未注册：" + layer + "。请在业务层启动阶段调用 RegisterLayer。");
            return channel;
        }

        private static string NormalizeLayerName(string layer)
        {
            if (string.IsNullOrWhiteSpace(layer))
                throw new ArgumentException(
                    "音频逻辑层不能为空；请传入业务层注册的逻辑分类名称。", nameof(layer));
            return layer.Trim();
        }

        private static string NormalizeOptionalName(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static AudioLayerSettings NormalizeLayerSettings(AudioLayerSettings settings)
        {
            settings.Volume = Mathf.Clamp01(settings.Volume);
            settings.MixerGroupName = NormalizeOptionalName(settings.MixerGroupName);
            settings.MixerVolumeParameter = NormalizeOptionalName(settings.MixerVolumeParameter);
            return settings;
        }

        private AudioPlayOptions Normalize(AudioPlayOptions options, bool isPositionSound)
        {
            options.Layer = NormalizeLayerName(options.Layer);
            GetChannel(options.Layer);
            options.Volume = Mathf.Clamp01(options.Volume);
            options.Pitch = Mathf.Clamp(options.Pitch == 0f ? 1f : options.Pitch, -3f, 3f);
            options.RandomPitch = Mathf.Clamp01(options.RandomPitch);
            options.Priority = Mathf.Clamp(options.Priority, 0, 100);
            options.MinDistance = Mathf.Max(0f, options.MinDistance);
            options.MaxDistance = Mathf.Max(options.MinDistance, options.MaxDistance);

            if (!isPositionSound)
            {
                options.MinDistance = 0f;
                options.MaxDistance = 0f;
            }

            return options;
        }

        private static float GetPitch(AudioPlayOptions options)
        {
            float randomOffset = options.RandomPitch <= 0f
                ? 0f
                : UnityEngine.Random.Range(-options.RandomPitch, options.RandomPitch);
            return Mathf.Clamp(options.Pitch + randomOffset, -3f, 3f);
        }

        private static float ToDecibels(float volume)
        {
            return volume <= 0.0001f
                ? SilenceDecibels
                : Mathf.Clamp(20f * Mathf.Log10(volume), SilenceDecibels, 0f);
        }

        private static AudioSource CreateSource(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 1f;
            source.pitch = 1f;
            return source;
        }

        #endregion
    }
}


