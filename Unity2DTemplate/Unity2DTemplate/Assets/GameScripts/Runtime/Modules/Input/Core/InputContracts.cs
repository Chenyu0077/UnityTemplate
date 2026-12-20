using System;

namespace GameScripts.Modules.Input
{
    /// <summary>与设备无关的操作标识。枚举名必须与 Resources/GameInput.inputactions 中的 Action 同名，运行时按名称查找绑定。</summary>
    public enum InputActionId
    {
        Move, Look, LookRate, Zoom, Navigate,
        Sprint, Jump, Interact, UseItem, Slot1, Slot2, Slot3, Slot4, Orbit,
        OpenMenu, OpenInventory, OpenChat, Confirm, Cancel, PushToTalk,
        PreviousTarget, NextTarget,
        BuildToggle, BuildRotate, BuildRemove, BuildCancel,
        Dive, // 追加，保留既有按键编号和存档绑定。
        Crouch,
        BuildLevelUp,
        BuildLevelDown,
        // ---- 世界交互：只能追加在末尾，枚举值就是按键位号 ----
        Select,       // 左键：选中格子/实体
        TogglePause,  // 空格
        Speed1, Speed2, Speed3,
        PlaceWall,    // B：在选中格放墙蓝图
        PlaceFloor,   // F：在选中格放地板蓝图
        Save, Load,   // F5 / F9
        Architect, WorkPanel, Inspect, Bills, // F1~F4：殖民地面板（B/J/I/O 为第二绑定）
        // ---- M0 输入扩展：面板/覆盖层与战斗命令，只能追加在末尾 ----
        Tech,        // T：科技树（面板随 M6 实现）
        Team,        // G：团队（面板随 M6 实现）
        Inventory,   // P：库存汇总（面板随 M1 实现）
        WorldMap,    // M：世界地图（面板随 M5 实现）
        Log,         // N：通知历史
        PerfOverlay, // F12：开发期性能覆盖层
        Draft,       // R：征召/解除（M4 接入）
        AttackMove,  // A：攻击移动（M4 接入，A + 左键）
        Stop,        // S：停止（M4 接入）
        Hold,        // H：坚守（M4 接入）
        Stockpile,   // L：打开选中格的储存区设置
        MiddlePan    // 鼠标中键拖拽平移镜头
    }

    // 每个按钮占一个二进制位，位序号等于对应 InputActionId 的枚举值，因此可用 1UL << (int)id 在两者之间换算。
    // Move、Look 等连续轴没有按下/松开状态，不放进按钮集合。
    [Flags]
    public enum InputButtons : ulong
    {
        None = 0,
        Sprint = 1UL << (int)InputActionId.Sprint, Jump = 1UL << (int)InputActionId.Jump,
        Interact = 1UL << (int)InputActionId.Interact, UseItem = 1UL << (int)InputActionId.UseItem,
        Slot1 = 1UL << (int)InputActionId.Slot1, Slot2 = 1UL << (int)InputActionId.Slot2,
        Slot3 = 1UL << (int)InputActionId.Slot3, Slot4 = 1UL << (int)InputActionId.Slot4,
        Orbit = 1UL << (int)InputActionId.Orbit, OpenMenu = 1UL << (int)InputActionId.OpenMenu,
        OpenInventory = 1UL << (int)InputActionId.OpenInventory, OpenChat = 1UL << (int)InputActionId.OpenChat,
        Confirm = 1UL << (int)InputActionId.Confirm, Cancel = 1UL << (int)InputActionId.Cancel,
        PushToTalk = 1UL << (int)InputActionId.PushToTalk,
        Dive = 1UL << (int)InputActionId.Dive,
        Crouch = 1UL << (int)InputActionId.Crouch,
        PreviousTarget = 1UL << (int)InputActionId.PreviousTarget, NextTarget = 1UL << (int)InputActionId.NextTarget,
        BuildToggle = 1UL << (int)InputActionId.BuildToggle, BuildRotate = 1UL << (int)InputActionId.BuildRotate,
        BuildRemove = 1UL << (int)InputActionId.BuildRemove, BuildCancel = 1UL << (int)InputActionId.BuildCancel,
        BuildLevelUp = 1UL << (int)InputActionId.BuildLevelUp, BuildLevelDown = 1UL << (int)InputActionId.BuildLevelDown,
        Select = 1UL << (int)InputActionId.Select, TogglePause = 1UL << (int)InputActionId.TogglePause,
        Speed1 = 1UL << (int)InputActionId.Speed1, Speed2 = 1UL << (int)InputActionId.Speed2,
        Speed3 = 1UL << (int)InputActionId.Speed3, PlaceWall = 1UL << (int)InputActionId.PlaceWall,
        PlaceFloor = 1UL << (int)InputActionId.PlaceFloor,
        Save = 1UL << (int)InputActionId.Save, Load = 1UL << (int)InputActionId.Load,
        Architect = 1UL << (int)InputActionId.Architect, WorkPanel = 1UL << (int)InputActionId.WorkPanel,
        Inspect = 1UL << (int)InputActionId.Inspect, Bills = 1UL << (int)InputActionId.Bills,
        Tech = 1UL << (int)InputActionId.Tech, Team = 1UL << (int)InputActionId.Team,
        Inventory = 1UL << (int)InputActionId.Inventory, WorldMap = 1UL << (int)InputActionId.WorldMap,
        Log = 1UL << (int)InputActionId.Log, PerfOverlay = 1UL << (int)InputActionId.PerfOverlay,
        Draft = 1UL << (int)InputActionId.Draft, AttackMove = 1UL << (int)InputActionId.AttackMove,
        Stop = 1UL << (int)InputActionId.Stop, Hold = 1UL << (int)InputActionId.Hold,
        Stockpile = 1UL << (int)InputActionId.Stockpile,
        MiddlePan = 1UL << (int)InputActionId.MiddlePan,
        Construction = BuildToggle | BuildRotate | BuildRemove | BuildCancel | BuildLevelUp | BuildLevelDown,
        Panels = Architect | WorkPanel | Inspect | Bills | Tech | Team | Inventory | WorldMap | Log | Stockpile,
        Commands = Draft | AttackMove | Stop | Hold,
        World = Select | TogglePause | Speed1 | Speed2 | Speed3 | PlaceWall | PlaceFloor | Save | Load
                | Panels | Commands | PerfOverlay | MiddlePan,
        Player = Sprint | Jump | Interact | UseItem | Slot1 | Slot2 | Slot3 | Slot4 | Dive | Crouch,
        Interface = OpenMenu | OpenInventory | OpenChat | Confirm | Cancel | PreviousTarget | NextTarget,
        All = Player | Interface | Orbit | PushToTalk | Construction | World
    }

    /// <summary>二维输入值（移动、视角等）。构造时把 NaN/Infinity 归零；Clamped 把长度限制在 1 以内。</summary>
    public readonly struct InputVector
    {
        public readonly float X, Y;
        public InputVector(float x, float y) { X = Finite(x) ? x : 0; Y = Finite(y) ? y : 0; }
        public InputVector Clamped()
        {
            double length = Math.Sqrt((double)X * X + (double)Y * Y);
            return length > 1 ? new InputVector((float)(X / length), (float)(Y / length)) : this;
        }
        public static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }

    /// <summary>采集层在某一帧产出的原始样本。同一个按钮的按下和松开可以同时出现在一个样本里（两次采样之间按下又松开）。</summary>
    internal struct InputSample
    {
        public InputVector Move, Look, LookRate, Navigate;
        public float Zoom;
        public InputButtons Held, Pressed, Released;
    }

    /// <summary>角色操作意图。输入层只表达“玩家想做什么”，是否真正生效（角色状态、冷却等）由玩法层判定。</summary>
    public readonly struct PlayerInput
    {
        public readonly InputVector Move;
        // Held：当前一直按住的按钮；Pressed/Released：本帧新按下/新松开的按钮；
        // Canceled：因界面占用、失焦或重置而中途被打断的按钮（例如蓄力被打断）。
        public readonly InputButtons Held, Pressed, Released, Canceled;
        public PlayerInput(InputVector move, InputButtons held, InputButtons pressed, InputButtons released, InputButtons canceled)
        { Move = move; Held = held; Pressed = pressed; Released = released; Canceled = canceled; }
        public bool SprintHeld => (Held & InputButtons.Sprint) != 0;
        public bool JumpPressed => (Pressed & InputButtons.Jump) != 0;
    }

    /// <summary>镜头输入。Look 是鼠标本帧移动的像素增量；LookRate 是摇杆的归一化速率，
    /// 使用方需乘以镜头角速度和帧时长换算成实际旋转量。
    /// Pan 是移动轴（WASD/左摇杆），供上帝视角自由平移使用；它与角色读取互不影响，不会被镜头消费。</summary>
    public readonly struct CameraInput
    {
        public readonly InputVector Look, LookRate, Pan;
        public readonly float Zoom;
        public readonly bool OrbitHeld;
        public CameraInput(InputVector look, InputVector lookRate, InputVector pan, float zoom, bool orbitHeld)
        { Look = look; LookRate = lookRate; Pan = pan; Zoom = zoom; OrbitHeld = orbitHeld; }
    }

    /// <summary>某个界面或演出状态申请的输入限制。多个上下文可以同时存在，允许的操作取所有上下文的交集（只会越叠越少）。</summary>
    public enum InputContext { Menu, TextEntry, Reading, Inventory, Rebinding, Cinematic }
    
    /// <summary>本地控制模式。没有界面上下文占用时，由它决定玩家可以使用哪些操作。</summary>
    public enum InputMode { Gameplay, Spectating, Disabled }

    internal static class InputActions
    {
        /// <summary>取操作对应的按钮位；连续轴（Move、Look 等）返回 None。
        /// 新增按钮操作必须追加在 <see cref="InputActionId.Hold"/> 之前并更新这里的上界。</summary>
        public static InputButtons Button(InputActionId action) => action >= InputActionId.Sprint && action <= InputActionId.MiddlePan
            ? (InputButtons)(1UL << (int)action) : InputButtons.None;
        /// <summary>游玩模式下允许的操作（世界交互与镜头同一套屏蔽规则）。</summary>
        public const InputButtons Gameplay = InputButtons.Player | InputButtons.Orbit | InputButtons.OpenMenu
            | InputButtons.OpenInventory | InputButtons.OpenChat | InputButtons.PushToTalk | InputButtons.Construction
            | InputButtons.World;
        /// <summary>观战模式下允许的操作：没有角色操作，保留镜头和界面入口。</summary>
        public const InputButtons Spectating = InputButtons.Orbit | InputButtons.MiddlePan | InputButtons.OpenMenu
            | InputButtons.OpenChat | InputButtons.PushToTalk | InputButtons.PreviousTarget | InputButtons.NextTarget;
        /// <summary>有界面上下文占用输入时允许的操作；F12 调试覆盖层在暂停/菜单里也能开关。</summary>
        public const InputButtons Modal = InputButtons.Cancel | InputButtons.Confirm | InputButtons.PushToTalk
            | InputButtons.PerfOverlay;
        /// <summary>判断两个操作是否可能同时生效。改键冲突只在可能同时生效的操作之间检查——
        /// 跳跃只在游玩时生效、确认只在界面中生效，共用一个键不会冲突。</summary>
        public static bool CanRunTogether(InputActionId a, InputActionId b)
        {
            ulong pair = (1UL << (int)a) | (1UL << (int)b);
            ulong camera = (1UL << (int)InputActionId.Look) | (1UL << (int)InputActionId.LookRate) | (1UL << (int)InputActionId.Zoom);
            ulong gameplay = (ulong)Gameplay | camera | (1UL << (int)InputActionId.Move);
            ulong spectator = (ulong)Spectating | camera;
            ulong modal = (ulong)Modal | (1UL << (int)InputActionId.Navigate);
            return (gameplay & pair) == pair || (spectator & pair) == pair || (modal & pair) == pair;
        }
    }
}
