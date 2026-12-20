namespace GameScripts.Core
{
    /// <summary>
    /// 模块基类：只覆写需要的能力，其余生命周期视为空操作。
    /// 需要逐帧驱动的模块另外实现 <see cref="IUpdateModule"/> / <see cref="ILateUpdateModule"/> / <see cref="IFixedUpdateModule"/>。
    /// </summary>
    public abstract class GameModule : IGameModule
    {
        /// <inheritdoc />
        public virtual int Priority => 0;

        /// <inheritdoc />
        public virtual void Initialize() { }

        /// <inheritdoc />
        public virtual void Reset() { }

        /// <inheritdoc />
        public virtual void Dispose() { }

        /// <summary>日志里显示的模块名，默认用类型名。</summary>
        public override string ToString() => GetType().Name;
    }
}
