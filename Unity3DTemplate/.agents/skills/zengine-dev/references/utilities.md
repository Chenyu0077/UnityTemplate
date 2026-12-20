<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## 工具类

### EnumExtension（`ZEngine.Extension`）

```csharp
EAudioLayer[] layers = EnumExtension.GetValues<EAudioLayer>(); // 返回 List<EAudioLayer>
```

### ListExtension（`ZEngine.Extension`）

```csharp
list.Filter(predicate);          // 过滤 → 新 List
list.Map(selector);              // 映射 → 新 List
list.FlatMap(selector);          // 扁平映射
list.Reduce(func);               // 归约（空集合抛异常）
list.Reduce(seed, func);         // 带初值归约
list.ForEach(action);            // 遍历（含带 index 重载）
list.IsEmpty(); list.IsNotEmpty();
list.GetOrDefault(index); list.GetOr(index, defaultValue);
list.Slice(start, end);          // 切片
list.Sorted(); list.Sorted(comparison); list.Sorted(keySelector);
list.ReverseList(); list.DistinctList(); list.DistinctBy(keySelector);
list.MinBy(keySelector); list.MaxBy(keySelector);
list.RemoveWhere(predicate);     // 原地移除，返回是否移除
list.IndexOf(predicate); list.LastIndexOf(predicate);
list.AddRangeItems(params T[]); list.ShallowCopy(); list.ToArraySafe();
list.JoinStr(separator);         // 拼接字符串
```

### Vector3Extension（`ZEngine.Extension`）

```csharp
Vector3 v = new Vector3(1, 2, 3);
Vector2 xy = v.V3ToXY(); // (1, 2)
Vector2 xz = v.V3ToXZ(); // (1, 3)
Vector2 yz = v.V3ToYZ(); // (2, 3)
```

### ColorEx（`ZEngine.StructEx`）

```csharp
ColorEx c = new ColorEx(1f, 0.5f, 0f, 1f);
Color col = c.ConvertToColor();
ColorEx back = ColorEx.ConvertToColorEx(col);
```

### MathUtility / RandomUtility / HashUtility / FileUtility / PathUtility / GizmosUtility / AssemblyUtility（`ZEngine.Utility`）

```csharp
// 数学：点到线段的最短距离
float d = MathUtility.CalcDistanceFromPointToSegment(start, end, point);

// 随机
RandomUtility.SetSeed(42);
int r1 = RandomUtility.GetRandom(0, 100);   // [0, 100)
double r2 = RandomUtility.GetRandomDouble();

// 哈希（SHA1 / MD5 / CRC32，各有 String/File/Stream/Bytes 重载）
string sha = HashUtility.StringSHA1("some_key");
string md5 = HashUtility.FileMD5(filePath);
string crc = HashUtility.BytesCRC32(bytes);
uint c32 = CRC32Algorithm.Compute(bytes);

// 文件
string text = FileUtility.ReadFile(path);
FileUtility.CreateFile(path, text);
FileUtility.CreateDirectory(dir);
long size = FileUtility.GetFileSize(path);
string[] names = FileUtility.GetFilesName(dir, "*_fui.bytes");

// 路径
string p = PathUtility.GetRegularPath("a\\b\\c"); // a/b/c
string remote = PathUtility.GetRemotePath(path);  // file:/// 前缀
PathUtility.RemoveEmptyDirectory(dir);

// Gizmos（Scene 绘制）
GizmosUtility.DrawRect(center, size);
GizmosUtility.DrawCircle(center, radius, segments);
GizmosUtility.DrawSector(center, radius, angle, startAngle);
GizmosUtility.DrawPolygon(center, points);

// 程序集反射（MOD/扩展扫描常用）
List<Type> types = AssemblyUtility.GetTypes(AssemblyUtility.ZEngineAssemblyName);
List<Type> views = AssemblyUtility.GetAssignableTypes(asm, typeof(UBaseView));
List<Type> mods  = AssemblyUtility.GetAttributeTypes(asm, typeof(MyModAttribute));
Type t = AssemblyUtility.GetType("Namespace.ClassName");
```

### GameAssetPaths（`ZEngine.Config`）

集中定义资源路径常量，供 `locationRoot` 参数使用：

```csharp
GameAssetPaths.AssetRoot   // "Assets/GameAssets/"
GameAssetPaths.FGUIPath    // "FGUI/"
GameAssetPaths.Config_UI   // "Configs/UI/UIConfig.json"（FGUI 包依赖表）
GameAssetPaths.Hotfix      // "HotfixDlls/"

ResourceManager.Instance.InitializeAsync(out var pkg,
    locationRoot: GameAssetPaths.AssetRoot);
```

### ZEngineLog（`ZEngine.Core`）

框架内部日志与回调注册：

```csharp
ZEngineLog.Log("info");  ZEngineLog.Warning("warn");
ZEngineLog.Error("err"); ZEngineLog.Exception(ex.ToString());
// 追加回调 / 替换回调 / 移除
ZEngineLog.RegisterCallback((level, msg) => MySink(level, msg));
ZEngineLog.SetCallback(...);
ZEngineLog.RemoveCallback();
// ELogLevel 枚举：Log / Warning / Error / Exception
```

---

