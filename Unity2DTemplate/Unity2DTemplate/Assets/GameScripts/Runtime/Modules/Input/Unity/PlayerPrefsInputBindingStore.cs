using System;
using UnityEngine;

namespace GameScripts.Modules.Input
{
    /// <summary>
    /// 按键覆盖的默认存储：写入 <see cref="PlayerPrefs"/>，跨存档共享。
    /// <para>模板不包含存档系统；接入业务存档后，把这里替换成写入存档配置槽的实现即可，
    /// <see cref="IInputBindingStore"/> 的契约不需要改。</para>
    /// </summary>
    public sealed class PlayerPrefsInputBindingStore : IInputBindingStore
    {
        private const string Key = "GameInput.Bindings.v1";

        public string Load()
        {
            try
            {
                return PlayerPrefs.GetString(Key, string.Empty);
            }
            catch (Exception error)
            {
                throw new InvalidOperationException("读取按键配置失败：" + error.Message, error);
            }
        }

        public void Save(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            PlayerPrefs.SetString(Key, json);
            PlayerPrefs.Save();
        }
    }
}
