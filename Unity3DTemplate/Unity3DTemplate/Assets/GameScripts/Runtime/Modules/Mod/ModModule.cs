using GameScripts.Core;

namespace GameScripts.Modules.Mod
{
    /// <summary>
    /// MOD 模块：管理 MOD 子系统静态运行时状态的生命周期。
    /// MOD 的运行时状态目前只存在于两处静态设施中——<see cref="ModLogService"/>（每个 MOD 的
    /// writer、内存环形缓冲、归属上下文）与 <see cref="ModDebugApi"/>（调试按钮表）。
    /// 这两个静态容器跨存档重开不会被自动清空，因此必须在 Reset 与 Dispose 时显式清理，
    /// 否则上一局的日志缓冲与调试回调会残留到下一局。
    /// </summary>
    /// <remarks>
    /// 刻意留空的 Initialize：
    /// - 日志目录由 <c>ModFileLogger.EnsureWriter</c> 在首次写入时惰性创建，无需提前建目录；
    /// - 崩溃残留的日志文件是排障证据，不做清理。
    /// <see cref="PatchRuleService"/> 没有静态可变缓存（规则表在实例构造时一次性注册，实例由
    /// <c>ModExcuter</c> 静态持有且之后只读），故不在本模块清理范围内。
    /// </remarks>
    public sealed class ModModule : GameModule
    {
        /// <summary>MOD 基础设施：晚于内容目录（-950）、早于玩法模块装配。</summary>
        public override int Priority => -800;

        /// <summary>清掉 MOD 子系统的运行时状态（调试按钮 + 日志 writer/缓冲/归属上下文）。</summary>
        public override void Reset() => ResetModRuntimeState();

        /// <summary>
        /// 释放：等价于 Reset —— ResetModRuntimeState 内部已落盘并关闭全部日志 writer，
        /// 因此重复调用安全（幂等），也满足"没有待落盘数据、句柄已关闭"的要求。
        /// </summary>
        public override void Dispose() => ResetModRuntimeState();

        private static void ResetModRuntimeState()
        {
            // 先清按钮表（调试台据此刷新），再关日志 writer：两步互不依赖，顺序只是让 UI 更早恢复一致
            ModDebugApi.ClearAllButtons();
            ModLogService.ResetRuntimeState();
        }
    }
}
