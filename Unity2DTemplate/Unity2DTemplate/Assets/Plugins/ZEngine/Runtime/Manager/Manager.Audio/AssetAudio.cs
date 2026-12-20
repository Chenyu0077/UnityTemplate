//------------------------------
// ZEngine
// 作者: Chenyu
//------------------------------

using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using YooAsset;
using ZEngine.Manager.Resource;

namespace ZEngine.Manager.Audio
{
    /// <summary>
    /// 一个可共享的音频剪辑异步加载单元。
    /// 资源归属由 <see cref="AudioManager"/> 维护；此类只负责加载、等待者通知及资源句柄生命周期。
    /// </summary>
    public sealed class AssetAudio
    {
        private enum LoadState
        {
            Idle,
            Loading,
            Loaded,
            Failed,
            Released,
        }

        private AssetHandle _handle;
        private readonly List<Action<AudioClip>> _callbacks = new List<Action<AudioClip>>();
        private LoadState _state;
        private string _lastError;

        public string Location { get; }
        public AudioClip Clip { get; private set; }
        public bool IsLoaded => _state == LoadState.Loaded && Clip != null;
        public bool IsLoading => _state == LoadState.Loading;
        public bool IsReleased => _state == LoadState.Released;
        public string LastError => _lastError;

        public AssetAudio(string location)
        {
            if (string.IsNullOrWhiteSpace(location))
                throw new ArgumentException("音频资源路径不能为空", nameof(location));

            Location = location;
            _state = LoadState.Idle;
        }

        /// <summary>
        /// 加载资源。并发调用只发起一次 YooAsset 请求，全部等待者都会收到相同结果。
        /// 失败后再次调用会重试；资源已释放时会立即回调空值。
        /// </summary>
        public async UniTask Load(Action<AudioClip> callback)
        {
            if (_state == LoadState.Released)
            {
                InvokeCallback(callback, null);
                return;
            }

            if (IsLoaded)
            {
                InvokeCallback(callback, Clip);
                return;
            }

            if (callback != null)
                _callbacks.Add(callback);

            if (_state == LoadState.Loading)
                return;

            _state = LoadState.Loading;
            _lastError = null;

            AssetHandle loadedHandle = null;
            AudioClip loadedClip = null;
            Exception exception = null;
            try
            {
                loadedHandle = await ResourceManager.Instance.LoadAssetAsync<AudioClip>(Location);
                if (loadedHandle == null)
                    throw new InvalidOperationException($"音频资源加载未返回句柄：{Location}");
                if (loadedHandle.Status != EOperationStatus.Succeed)
                    throw new InvalidOperationException($"音频资源加载失败：{Location}。{loadedHandle.LastError}");

                loadedClip = loadedHandle.AssetObject as AudioClip;
                if (loadedClip == null)
                    throw new InvalidOperationException($"资源不是 AudioClip 或资源为空：{Location}");
            }
            catch (Exception ex)
            {
                exception = ex;
            }

            // UnLoad 可能发生在异步等待期间。此时新拿到的资源句柄不得泄漏，也不能唤醒已取消的播放请求。
            if (_state == LoadState.Released)
            {
                loadedHandle?.Release();
                return;
            }

            if (exception != null)
            {
                loadedHandle?.Release();
                _state = LoadState.Failed;
                _lastError = exception.Message;
                InvokeCallbacks(null);
                throw exception;
            }

            _handle = loadedHandle;
            Clip = loadedClip;
            _state = LoadState.Loaded;
            InvokeCallbacks(Clip);
        }

        /// <summary>
        /// 释放资源句柄。若加载尚未完成，Load 的后续续体会自行释放新返回的资源句柄。
        /// </summary>
        public void UnLoad()
        {
            if (_state == LoadState.Released)
                return;

            _state = LoadState.Released;
            Clip = null;
            _lastError = null;
            _callbacks.Clear();
            _handle?.Release();
            _handle = null;
        }

        private void InvokeCallbacks(AudioClip clip)
        {
            if (_callbacks.Count == 0)
                return;

            Action<AudioClip>[] callbacks = _callbacks.ToArray();
            _callbacks.Clear();
            for (int i = 0; i < callbacks.Length; i++)
                InvokeCallback(callbacks[i], clip);
        }

        private static void InvokeCallback(Action<AudioClip> callback, AudioClip clip)
        {
            if (callback == null)
                return;

            try
            {
                callback.Invoke(clip);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }
    }
}
