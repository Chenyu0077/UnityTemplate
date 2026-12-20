using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameScripts.Core
{
    /// <summary>
    /// 示例场景阶段：以叠加方式加载 <c>Assets/GameAssets/Scenes/Demo.unity</c>。
    /// <para>Boot 场景常驻（相机、EventSystem、GameLauncher），示例场景只放内容，
    /// 这样返回主菜单时卸载场景即可，不需要重启整个游戏。</para>
    /// </summary>
    public sealed class DemoNode : GameFlowNode
    {
        public const string SceneName = "Demo";
        private const string ScenePath = "Assets/GameAssets/Scenes/Demo.unity";

        private AsyncOperation _load;
        private bool _loaded;

        public override void OnEnter()
        {
            LoadAsync().Forget();
        }

        private async UniTaskVoid LoadAsync()
        {
            if (SceneManager.GetSceneByName(SceneName).isLoaded) { _loaded = true; return; }

            _load = SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
            if (_load == null)
            {
                GameLog.Error("[DemoNode] 场景未加入 Build Settings：" + ScenePath);
                return;
            }

            await _load.ToUniTask();
            _loaded = _load.isDone;
            GameLog.Info("[DemoNode] 示例场景已加载。");
        }

        public override void OnExit()
        {
            Scene scene = SceneManager.GetSceneByName(SceneName);
            if (_loaded && scene.isLoaded)
                SceneManager.UnloadSceneAsync(scene);
            _loaded = false;
            _load = null;
        }
    }
}
