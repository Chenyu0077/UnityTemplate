using ZEngine.AI.FSM;

namespace GameScripts.Core
{
    /// <summary>游戏流程节点；节点只管理当前阶段的行为和资源。</summary>
    public abstract class GameFlowNode : IFsmNode
    {
        public string Name => GetType().Name;
        public FiniteStateMachine SubFsm => null;
        public virtual void OnEnter() { }
        public virtual void OnUpdate() { }
        public virtual void OnFixedUpdate() { }
        public virtual void OnExit() { }
        public virtual void OnHandleMessage(object message) { }
    }
}
