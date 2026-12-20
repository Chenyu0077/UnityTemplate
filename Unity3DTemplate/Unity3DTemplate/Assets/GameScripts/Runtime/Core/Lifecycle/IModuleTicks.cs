namespace GameScripts.Core
{
    /// <summary>需要每帧更新的模块；注册表在初始化后缓存列表，帧内不再做类型判断。</summary>
    public interface IUpdateModule : IGameModule
    {
        void Update();
    }

    /// <summary>需要每帧末尾更新的模块。</summary>
    public interface ILateUpdateModule : IGameModule
    {
        void LateUpdate();
    }

    /// <summary>需要固定步长更新的模块。</summary>
    public interface IFixedUpdateModule : IGameModule
    {
        void FixedUpdate();
    }
}
