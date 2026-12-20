//------------------------------
// ZEngine
// 生存建造音频播放参数
//------------------------------

using System;
using UnityEngine;

namespace ZEngine.Manager.Audio
{
    /// <summary>
    /// 一次性或位置音效的播放参数。逻辑层名称由业务层注册。
    /// 位置音效默认按 XY 平面衰减，适合俯视/等距视角。
    /// </summary>
    [Serializable]
    public struct AudioPlayOptions
    {
        [Tooltip("必须是已通过 IAudioManager.RegisterLayer 注册的逻辑层名称。")]
        public string Layer;
        [Range(0f, 1f)] public float Volume;
        [Range(-3f, 3f)] public float Pitch;
        [Range(0f, 1f)] public float RandomPitch;
        [Min(0f)] public float MinDistance;
        [Min(0f)] public float MaxDistance;
        [Range(0, 100)] public int Priority;
        public bool Loop;
        [Tooltip("是否启用二维左右声像。启用后按声源相对监听器的 XY 方向设置 AudioSource.panStereo；不使用 Unity 3D Spatial Audio。")]
        public bool EnableSpatial2D;

        public static AudioPlayOptions Default2D
        {
            get
            {
                return new AudioPlayOptions
                {
                    Layer = null,
                    Volume = 1f,
                    Pitch = 1f,
                    RandomPitch = 0f,
                    MinDistance = 0f,
                    MaxDistance = 0f,
                    Priority = 50,
                    Loop = false,
                    EnableSpatial2D = false,
                };
            }
        }

        public static AudioPlayOptions DefaultWorld
        {
            get
            {
                return new AudioPlayOptions
                {
                    Layer = null,
                    Volume = 1f,
                    Pitch = 1f,
                    RandomPitch = 0.06f,
                    MinDistance = 4f,
                    MaxDistance = 28f,
                    Priority = 50,
                    Loop = false,
                    EnableSpatial2D = false,
                };
            }
        }
    }
}
