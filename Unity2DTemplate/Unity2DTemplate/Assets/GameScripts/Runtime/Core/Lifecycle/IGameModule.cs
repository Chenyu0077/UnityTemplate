//------------------------------
// 模块契约：可注册、可 Reset、可 Dispose
//------------------------------

namespace GameScripts.Core
{
    /// <summary>
    /// 游戏模块统一契约。
    /// <para>模块在 <see cref="GameModules"/> 里显式登记，由 <see cref="GameModuleRegistry"/> 统一驱动：</para>
    /// <para>按 Priority 升序 Initialize，运行时按需 Reset（新局、读档、回大厅），退出时逆序 Dispose。</para>
    /// <para>实现类只覆写自己需要的部分，未覆写的方法视为无需处理；建议直接继承 <see cref="GameModule"/>。</para>
    /// </summary>
    public interface IGameModule
    {
        /// <summary>装配顺序：值小的先初始化、后重置与释放。基础设施用小值，表现与会话用大值。</summary>
        int Priority { get; }

        /// <summary>
        /// 装配：加载配置与资源、创建对象、订阅事件。整局只调用一次；
        /// 抛异常会回滚已经装配成功的模块，并把异常包成 <see cref="GameModuleException"/>。
        /// </summary>
        void Initialize();

        /// <summary>
        /// 重置：把模块恢复到“刚装配完、尚未进入任何一局”的状态。
        /// 只清本局运行时数据（缓存、进行中的会话、临时注册表），不动配置与已加载资源，也不退订事件。
        /// 必须可重复调用；单个模块失败不会中断其它模块的重置。
        /// </summary>
        void Reset();

        /// <summary>释放：退订事件、销毁对象、释放资源句柄。必须幂等，重复调用不产生副作用。</summary>
        void Dispose();
    }
}
