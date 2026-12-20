<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## 输入系统 — InputManager

**命名空间**：`ZEngine.Module.Input`  
**类型**：类（成员均为静态）  
**底层**：Unity Input System

### InputManager 属性

| 属性 | 类型 | 说明 |
|------|------|------|
| `AllGamepads` / `AllKeyboards` / `AllMouses` / `AllPointers` | `List<Gamepad>` 等 | 已连接设备列表（首次访问时刷新） |
| `MousePosition` | `Vector2` | 当前鼠标位置（屏幕坐标） |
| `GetCurrentDeviceType()` | `InputDeviceType` | 当前输入设备类型（Keyboard/Gamepad/Pointer） |

```csharp
enum InputDeviceType { None, Gamepad, Keyboard, Mouse, Pointer }
```

### InputManager 方法

| 方法 | 说明 |
|------|------|
| `GetKeyDown(Key key)` / `GetKey(Key)` / `GetKeyUp(Key)` | 键盘按下/按住/抬起（遍历所有键盘） |
| `GetKeyDown(GamepadButton)` / `GetKey(GamepadButton)` / `GetKeyUp(GamepadButton)` | 手柄按键 |
| `GetKeyDown(MouseButton)` / `GetKey(MouseButton)` / `GetKeyUp(MouseButton)` | 鼠标按键 |
| `GetKeyDown/GetKey/GetKeyUp(key, keyboard)` 等 | 指定设备的重载 |
| `AnyKeyDown()` / `AnyKeyUp()` | 任意按键按下/抬起 |
| `AnyKeyDown(out ButtonControl, out InputDeviceType)` / `AnyKeyUp(out ...)` | 同时输出按下的控件与设备类型 |
| `GetStickValue(GamepadButton stick)` / `GetStickValue(GamepadButton, Gamepad)` | 获取摇杆值（`GamepadButton.LeftStick` / `RightStick`，含死区归一化） |
| `GamepadVibrate(float low, float high, float time)` | 手柄震动（0~1，指定时长后自动停止） |
| `GamepadVibrate(Gamepad, float low, float high, float time)` | 指定手柄震动 |
| `GamepadStopVibrate()` / `GamepadStopVibrate(Gamepad)` | 停止手柄震动 |
| `GetInputControl(Key)` / `GetInputControl(GamepadButton)` / `GetInputControl(MouseButton)` | 获取对应 InputControl |

### MouseButton 枚举

```csharp
MouseButton.None, LeftButton, MiddleButton, RightButton,
MouseButton.ForwardButton, BackButton, Scroll, ClickCount
```

### 示例

```csharp
if (InputManager.GetKeyDown(Key.Space)) Jump();
if (InputManager.GetKey(Key.W))        MoveForward();
if (InputManager.GetKeyDown(MouseButton.LeftButton)) Fire();

Vector2 stick = InputManager.GetStickValue(GamepadButton.LeftStick);

// 手柄震动 0.5 秒
InputManager.GamepadVibrate(0.5f, 0.8f, 0.5f);

// 任意键按下（含设备类型）
if (InputManager.AnyKeyDown(out var control, out var deviceType))
    Debug.Log($"{deviceType} 按下了 {control.name}");
```

### InputKeyControl（可配置按键，支持持久化）

用于键位设置界面。一个绑定可同时支持键盘 / 鼠标 / 手柄，修改后通过 `PlayerPrefs` 持久化，`Reset()` 还原默认。

```csharp
// 构造：默认键盘按键
var jump = new InputKeyControl("Jump", Key.Space);
// 或默认鼠标按键
var attack = new InputKeyControl("Attack", MouseButton.LeftButton);
// 或键盘 + 手柄
var move = new InputKeyControl("Move", Key.W, GamepadButton.LeftStick);

// 属性（赋值即保存到 PlayerPrefs）
jump.Key          = Key.Space;
jump.MouseButton  = MouseButton.LeftButton;
jump.GamepadButton = GamepadButton.A;
jump.EnableGamepad // 是否启用手柄绑定（只读）

// 判断
jump.GetKeyDown(); jump.GetKey(); jump.GetKeyUp();
// 按键显示名（用于设置界面，自动区分 Switch 手柄 A/B 键）
string display = jump.GetDisplayName(InputManager.GetCurrentDeviceType());
// 指定输入设备
jump.SetInputDevice(Gamepad.current);
jump.IsCanControl(InputDeviceType.Gamepad);
jump.Reset(); // 还原默认绑定
```

### GamepadExtensions

```csharp
// 根据按钮控件反查 GamepadButton
GamepadButton b = gamepad.GetGamepadButton(someButtonControl);
```

---

