//------------------------------
// ZEngine
// 可由业务层注册的音频分类配置
//------------------------------

using System;
using UnityEngine;

namespace ZEngine.Manager.Audio
{
    /// <summary>
    /// 逻辑音频分类的运行时配置。
    /// 混音组与暴露参数必须预先存在于构建内的 AudioMixer；业务层只能选择路由，不能创建混音组。
    /// </summary>
    [Serializable]
    public struct AudioLayerSettings
    {
        [Range(0f, 1f)] public float Volume;
        public bool IsMuted;
        [Tooltip("可选：目标 AudioMixer 中已有的混音组名称。")]
        public string MixerGroupName;
        [Tooltip("可选：目标 AudioMixer 中已暴露的、用于控制该分类音量的参数名称。")]
        public string MixerVolumeParameter;

        public static AudioLayerSettings Default
        {
            get
            {
                return new AudioLayerSettings
                {
                    Volume = 1f,
                    IsMuted = false,
                    MixerGroupName = null,
                    MixerVolumeParameter = null,
                };
            }
        }
    }
}
