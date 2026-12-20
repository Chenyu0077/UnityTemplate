<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## 音频 — AudioManager

**命名空间**：`ZEngine.Manager.Audio`  
**依赖**：`ResourceManager`、`LogManager`

### EAudioLayer 枚举

```csharp
EAudioLayer.Music    // 背景音乐（同时只播一个，切换时覆盖）
EAudioLayer.Ambient  // 环境音效
EAudioLayer.Voice    // 语音（同时只播一个）
EAudioLayer.Sound    // 音效（可多个同时播放，PlayOneShot）
```

### 播放方法

| 方法 | 说明 |
|------|------|
| `PlayMusic(string location, bool loop)` | 播放背景音乐 |
| `PlayMusic(AudioClip clip, bool loop)` | 直接用 AudioClip 播放背景音乐 |
| `PlayAmbient(string location, bool loop)` | 播放环境音效 |
| `PlayVoice(string location)` | 播放语音（静音时跳过） |
| `PlaySound(string location)` | 播放音效（全局，无距离衰减；静音时跳过） |
| `PlaySound(AudioSource audioSource, string location)` | 在指定 AudioSource 上播放音效（PlayOneShot，静音时跳过） |
| `PlaySoundAtPosition(string location, Vector3 worldPos, float minDistance = 5f, float maxDistance = 30f)` | 在世界坐标播放音效，音量按 XY 距离线性衰减（2D 适配） |
| `SetSoundListener(Transform listener)` | 注册距离衰减监听器（通常为主摄像机），传 `null` 退化为全音量 |
| `Stop(EAudioLayer layer)` | 停止指定层级的播放 |

### 音量与静音

| 方法 | 说明 |
|------|------|
| `Mute(bool isMute)` | 全部频道静音 |
| `Mute(EAudioLayer layer, bool isMute)` | 指定频道静音 |
| `IsMute(EAudioLayer layer)` | 查询指定频道是否静音 |
| `Volume(float volume)` | 设置全部频道音量（0~1，自动 Clamp） |
| `Volume(EAudioLayer layer, float volume)` | 设置指定频道音量 |
| `GetVolume(EAudioLayer layer)` | 获取指定频道当前音量 |

### 资源管理

| 方法 | 说明 |
|------|------|
| `Preload(string location, EAudioLayer layer)` | 预加载音频资源（同一资源被多人等待时会合并为一次加载） |
| `Release(EAudioLayer layer)` | 释放指定层级所有音频（Sound 层会同时停止全部位置音效） |
| `Release(EAudioLayer layer, string location)` | 释放指定层级的特定音频 |
| `ReleaseAll()` | 释放全部音频资源并销毁所有位置音效 |
| `GetAudioSource(EAudioLayer layer)` | 获取该层级的原始 AudioSource 组件 |

### 位置音效衰减规则

| 距离 | 音量 |
|------|------|
| ≤ `minDistance` | 全音量（Sound 层当前音量） |
| ≥ `maxDistance` | 0（静音） |
| 中间 | 线性插值 |

- 衰减基于 **XY 平面距离**（忽略 Z 轴），适配 2D 正交相机
- 未调用 `SetSoundListener` 时退化为全音量播放，不报错
- 位置音效播放完毕（或 clip 加载失败）由 OnUpdate 自动销毁

### 示例

```csharp
var audio = AudioManager.Instance;

audio.PlayMusic("BGM/MainTheme", loop: true);
audio.Volume(EAudioLayer.Music, 0.8f);
audio.PlaySound("SFX/ButtonClick");
audio.Mute(EAudioLayer.Sound, true);

// 位置音效（初始化时注册监听器）
audio.SetSoundListener(Camera.main.transform);

// NPC 脚步声：5 格内全音量，30 格外静音
audio.PlaySoundAtPosition("SFX/Footstep", npc.transform.position, minDistance: 5f, maxDistance: 30f);
```

---

