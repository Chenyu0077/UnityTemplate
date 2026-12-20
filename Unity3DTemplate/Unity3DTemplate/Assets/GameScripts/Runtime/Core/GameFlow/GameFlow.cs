using System;
using System.Collections.Generic;
using ZEngine.AI.FSM;

namespace GameScripts.Core
{
    /// <summary>通过 ZEngine FSM 管理游戏阶段，与模块装配及会话重置分开。</summary>
    public sealed class GameFlow : Singleton<GameFlow>
    {
        private readonly FiniteStateMachine fsm = new FiniteStateMachine();
        private readonly HashSet<Type> nodeTypes = new HashSet<Type>();
        private bool transitioning;
        public bool IsRunning { get; private set; }
        public string CurrentNodeName => fsm.CurrentNodeName;

        public GameFlow()
        {
            var graph = new FsmGraph(null);
            graph.AddTransition(nameof(InitNode), new List<string> { nameof(MainMenuNode) });
            graph.AddTransition(nameof(MainMenuNode), new List<string> { nameof(DemoNode) });
            graph.AddTransition(nameof(DemoNode), new List<string> { nameof(MainMenuNode) });
            fsm.Graph = graph;
            AddNode(new InitNode());
            AddNode(new MainMenuNode());
            AddNode(new DemoNode());
        }

        private void AddNode(GameFlowNode node)
        {
            nodeTypes.Add(node.GetType());
            fsm.AddNode(node);
        }

        public void Start()
        {
            if (IsRunning || transitioning) throw new InvalidOperationException("游戏流程已经启动或正在转换。");
            transitioning = true;
            try
            {
                fsm.Run(nameof(InitNode));
                fsm.Transition(nameof(MainMenuNode));
                IsRunning = true;
            }
            catch
            {
                fsm.Stop();
                throw;
            }
            finally { transitioning = false; }
        }

        /// <summary>未启动、重复切换、未登记或不允许的转换返回 false。</summary>
        public bool ChangeNode<T>() where T : GameFlowNode
        {
            if (!IsRunning || transitioning || !nodeTypes.Contains(typeof(T))) return false;
            string name = typeof(T).Name;
            if (CurrentNodeName == name || !fsm.Graph.CanTransition(CurrentNodeName, name)) return false;

            // ZEngine 的进入/退出回调不支持嵌套转换，避免回调覆盖外层转换结果。
            transitioning = true;
            try
            {
                fsm.Transition(name);
                return true;
            }
            catch
            {
                IsRunning = false;
                fsm.Stop();
                throw;
            }
            finally { transitioning = false; }
        }

        public void Update()
        {
            if (IsRunning) fsm.Update();
        }

        public void FixedUpdate()
        {
            if (IsRunning) fsm.FixedUpdate();
        }

        public void Stop()
        {
            if (transitioning) throw new InvalidOperationException("节点转换期间不能停止流程。");
            IsRunning = false;
            transitioning = true;
            try { fsm.Stop(); }
            finally { transitioning = false; }
        }
    }
}
