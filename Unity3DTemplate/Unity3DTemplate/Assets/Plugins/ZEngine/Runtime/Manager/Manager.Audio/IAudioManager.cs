//------------------------------
// ZEngine
// 作者: Chenyu
//------------------------------

using UnityEngine;
using UnityEngine.Audio;

namespace ZEngine.Manager.Audio
{
    /// <summary>
    /// 音频框架只识别由调用方注册的字符串逻辑层；具体分类和 AudioMixer 映射由业务层决定。
    /// </summary>
    public interface IAudioManager
    {
        bool RegisterLayer(string layer, AudioLayerSettings settings);
        bool UnregisterLayer(string layer);
        bool HasLayer(string layer);
        void ConfigureMixer(AudioMixer mixer, string masterVolumeParameter = null);

        AudioSource GetAudioSource(string layer);
        void Preload(string location, string layer);
        void ReleaseAll();
        void Release(string layer);
        void Release(string layer, string location);

        void PlayChannel(string layer, string location, bool loop, float fadeSeconds = 0f);
        void PlayChannel(string layer, AudioClip clip, bool loop, float fadeSeconds = 0f);
        void PlaySound(string location, string layer, float volume = 1f, float pitch = 1f);
        void PlaySound(AudioClip clip, string layer, float volume = 1f, float pitch = 1f);
        void PlaySound(AudioSource audioSource, string location, string layer);

        void SetSoundListener(Transform listener);
        void PlaySoundAtPosition(string location, Vector3 worldPosition, AudioPlayOptions options);
        void PlaySoundAtPosition(AudioClip clip, Vector3 worldPosition, AudioPlayOptions options);
        void StopAllOneShots();
        int GetActiveOneShotCount();
        void SetMaxConcurrentSounds(int maxConcurrentSounds);

        void Stop(string layer);
        void Mute(bool isMute);
        void Mute(string layer, bool isMute);
        bool IsMute(string layer);
        void Volume(float volume);
        void Volume(string layer, float volume);
        float GetVolume(string layer);
        void SetMasterVolume(float volume);
        float GetMasterVolume();
    }
}
