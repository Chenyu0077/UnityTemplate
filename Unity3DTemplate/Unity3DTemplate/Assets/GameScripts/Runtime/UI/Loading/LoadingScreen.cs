using System;
using Cysharp.Threading.Tasks;
using GameScripts.Core;
using UnityEngine;
using ZEngine.Manager.UI;

namespace GameScripts.UI
{
    /// <summary>
    /// 场景切换过场的统一入口：打开面板、上报进度并在装配完成后关闭。
    /// 过场包未发布或加载失败时降级为无过场，场景切换流程继续执行。
    /// </summary>
    public static class LoadingScreen
    {
        private static LoadingModel model;
        private static bool unavailable;

        /// <summary>过场是否正在显示。</summary>
        public static bool IsShown => model != null;

        /// <summary>
        /// 打开过场并显示初始阶段；已经打开时只更新文案。
        /// 返回 false 表示过场不可用，调用方无需因此中断加载。
        /// </summary>
        public static async UniTask<bool> ShowAsync(string stage, string tip = null)
        {
            if (unavailable) return false;
            if (model != null) { model.Report(0f, stage, tip); return true; }

            try
            {
                var view = await UIManager.Instance.OpenViewAsync<LoadingView>();
                if (view == null || view.GetView() == null)
                {
                    MarkUnavailable("过场面板资源缺失，本次场景切换不显示过场。");
                    CloseViewQuietly();
                    return false;
                }

                model = view.Data as LoadingModel;
                model?.Report(0f, stage, tip);
                return model != null;
            }
            catch (Exception error)
            {
                GameLog.Exception(error);
                MarkUnavailable("过场面板打开失败，本次场景切换不显示过场。");
                model = null;
                CloseViewQuietly();
                return false;
            }
        }

        /// <summary>上报 0～1 的进度，可同时替换阶段标题与提示；过场未显示时忽略。</summary>
        public static void Report(float progress, string stage = null, string tip = null)
        {
            model?.Report(progress, stage, tip);
        }

        /// <summary>把场景加载回调的 0～100 百分比映射到指定进度区间并上报。</summary>
        public static void ReportScenePercent(int percent, float from, float to, string stage)
        {
            float ratio = Mathf.Clamp01(percent / 100f);
            Report(Mathf.Lerp(from, to, ratio), stage);
        }

        /// <summary>关闭过场；面板缺失或关闭失败只记录，不影响后续流程。</summary>
        public static void Close()
        {
            if (model == null) return;
            model = null;
            CloseViewQuietly();
        }

        private static void MarkUnavailable(string reason)
        {
            unavailable = true;
            GameLog.Warning(reason);
        }

        private static void CloseViewQuietly()
        {
            try
            {
                var view = UIManager.Instance.GetView<LoadingView>();
                if (view != null) UIManager.Instance.CloseView(view.ID);
            }
            catch (Exception error)
            {
                GameLog.Exception(error);
            }
        }
    }
}
