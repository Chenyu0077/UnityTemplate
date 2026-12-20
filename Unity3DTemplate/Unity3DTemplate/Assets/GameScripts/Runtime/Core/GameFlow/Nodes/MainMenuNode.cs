using System;
using Cysharp.Threading.Tasks;
using GameScripts.UI;
using ZEngine.Manager.UI;

namespace GameScripts.Core
{
    /// <summary>主菜单阶段：打开主菜单面板，确认开始后进入示例场景。</summary>
    public sealed class MainMenuNode : GameFlowNode
    {
        private MainMenuView menuView;
        private MainModel menuModel;
        private int entryVersion;

        public override void OnEnter()
        {
            int version = ++entryVersion;
            // 模板没有存档系统；接业务时把 CanContinue 换成真实存档查询。
            menuModel = new MainModel { CanContinue = false };
            menuModel.NewJourneyRequested += StartJourney;
            menuModel.ContinueJourneyRequested += ContinueJourney;
            OpenMenuAsync(version, menuModel).Forget();
        }

        private async UniTask OpenMenuAsync(int version, MainModel model)
        {
            var view = await UIManager.Instance.OpenViewAsync<MainMenuView>(model);
            if (version != entryVersion) { UIManager.Instance.CloseView(view.ID); return; }
            menuView = view;
        }

        private void StartJourney()
        {
            if (menuModel == null || menuModel.IsBusy) return;
            if (!GameFlow.Instance.ChangeNode<DemoNode>())
            {
                menuModel.Status = "无法进入示例场景。";
                menuView?.Refresh(menuModel);
            }
        }

        private void ContinueJourney()
        {
            if (menuModel == null || menuModel.IsBusy) return;
            menuModel.Status = "模板没有存档：请先接入存档模块，或在 StartJourney 中替换为读档逻辑。";
            menuView?.Refresh(menuModel);
        }

        public override void OnExit()
        {
            entryVersion++;
            if (menuModel != null)
            {
                menuModel.NewJourneyRequested -= StartJourney;
                menuModel.ContinueJourneyRequested -= ContinueJourney;
            }
            menuModel = null;
            if (menuView != null) UIManager.Instance.CloseView(menuView.ID);
            menuView = null;
        }
    }
}
