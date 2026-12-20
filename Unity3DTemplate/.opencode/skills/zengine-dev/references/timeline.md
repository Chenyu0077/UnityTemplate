<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## 简易时间轴 — Timeline

**命名空间**：无（全局命名空间）  
**说明**：轻量顺序播放器，适合过场演出、技能展示等简单场景（不是 Unity 官方 Timeline 的封装）。

### 数据类

```csharp
// 资产（ScriptableObject）
public class TimelineAsset : ScriptableObject
{
    public List<TimelineTrack> tracks;
    public float duration = 10f;
}

// 轨道
public class TimelineTrack
{
    public string name = "Track";
    public List<TimelineClip> clips;
    public TrackType trackType;
}
enum TrackType { Animator, Sound, Effect, Transform }

// 片段
public class TimelineClip
{
    public string displayName = "Clip";
    public float startTime = 0f;
    public float duration = 1f;
    public Color color = Color.cyan;
    public UnityEvent onPlay;   // 播放到该片段时触发
}
```

### TimelinePlayer（MonoBehaviour）

| 成员 | 说明 |
|------|------|
| `timeline` | 引用的 TimelineAsset |
| `playhead` / `isPlaying` / `duration` | 播放头 / 是否播放中 / 总时长 |
| `Play()` | 从头播放 |
| `Stop()` | 停止 |

```csharp
// 挂到场景对象上，在 Inspector 指定 timeline 资产
public class MyCutscene : MonoBehaviour
{
    public TimelinePlayer player;
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space))
            player.Play();
    }
}
```

---

