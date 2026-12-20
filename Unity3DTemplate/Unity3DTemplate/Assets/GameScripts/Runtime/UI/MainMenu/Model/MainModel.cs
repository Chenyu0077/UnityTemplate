using System;
using ZEngine.Manager.UI;

namespace GameScripts.UI
{
    public enum MainPage { Home, NewGame, Quit }

    public sealed class MainModel : BaseModel
    {
        public const string DefaultStatus = "选择一段新的旅程。";
        public MainPage Page { get; set; }
        public bool CanContinue { get; set; }
        public bool IsBusy { get; set; }
        /// <summary>在当前世界内打开的菜单，继续操作应关闭面板而非重新读档。</summary>
        public bool IsInGame { get; set; }
        /// <summary>请求返回当前世界，由持有菜单的 WorldNode 处理关闭。</summary>
        public event Action ResumeRequested;
        public string Status { get; set; } = DefaultStatus;

        /// <summary>
        /// 进入游戏请求交给流程节点：新局先走剧本/创建世界，读档直接进 World。
        /// </summary>
        public event Action NewJourneyRequested;

        /// <summary>读取已有存档进入世界；没有存档时由节点退回新局。</summary>
        public event Action ContinueJourneyRequested;

        /// <summary>
        /// 派发已通过菜单确认的开始请求；加载期间忽略重复操作。
        /// </summary>
        public void RequestNewJourney()
        {
            if (!IsBusy) NewJourneyRequested?.Invoke();
        }

        /// <summary>按当前菜单上下文继续；游戏内恢复，启动页沿用进入旅程流程。</summary>
        public void RequestContinue()
        {
            if (IsBusy || !CanContinue) return;
            if (IsInGame) ResumeRequested?.Invoke();
            else ContinueJourneyRequested?.Invoke();
        }

        public override void Initialize() { }

        public override void OnRelease()
        {
            Page = MainPage.Home;
            CanContinue = IsBusy = IsInGame = false;
            Status = DefaultStatus;
            NewJourneyRequested = null;
            ContinueJourneyRequested = null;
            ResumeRequested = null;
        }
    }
}
