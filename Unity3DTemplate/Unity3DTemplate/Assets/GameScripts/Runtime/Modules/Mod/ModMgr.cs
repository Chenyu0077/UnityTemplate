// using Cysharp.Threading.Tasks;
// using GameScripts.Core;
// using GameScripts.Modules.Archive;
// using GameScripts.Modules.Mod;
// using Newtonsoft.Json;
// using System;
// using System.Collections.Generic;
// using System.IO;
// using System.Linq;
// using System.Reflection;
// using UnityEngine;
// using ZEngine.Manager.Log;
// using ZEngine.Module.Archive;

// public class ModMgr : BehaviourSingleton<ModMgr>
// {
//     /// <summary>
//     /// 本地Mod的目录路径
//     /// 用户数据目录（persistentDataPath/Mods，即 Windows 下 AppData/LocalLow/<公司>/<产品>/Mods）：
//     /// 打包后可写、无需管理员权限、卸载重装不丢；与 MOD 日志目录 persistentDataPath/Mods/Logs 同根。
//     /// </summary>
//     public string localModsPath
//     {
//         get { return Path.Combine(Application.persistentDataPath, "Mods"); }
//     }

//     /// <summary>
//     /// 本地已安装MOD的路径列表（Steam 创意工坊下载到本地的路径）
//     /// 缓存首次查询结果，避免每次访问都触发 Steam 订阅查询副作用。
//     /// 调用 RefreshInstalledModsPath() 可主动刷新。
//     /// </summary>
//     private List<string> _installedModsPathCache;
//     public List<string> installedModsPath
//     {
//         get
//         {
//             if (_installedModsPathCache == null)
//                 _installedModsPathCache = SteamWorkshopMgr.Instance?.GetInstalledModFolders() ?? new List<string>();
//             return _installedModsPathCache;
//         }
//     }

//     /// <summary>
//     /// 刷新已安装 MOD 路径缓存（重新查询 Steam）
//     /// </summary>
//     public void RefreshInstalledModsPath()
//     {
//         _installedModsPathCache = SteamWorkshopMgr.Instance?.GetInstalledModFolders() ?? new List<string>();
//     }

//     /// <summary>
//     /// 在本地 Mods 目录创建一个 MOD 骨架（info.json + Config 三件套 + Assembly 空目录），
//     /// 用户在此基础上补充 DLL/资源后经"重载全部"加载；无 DLL 时按纯资源 MOD 加载（同样出现在列表）。
//     /// id 自动编号防撞（new_mod_1、new_mod_2…）。返回创建的 MOD 根目录路径，失败返回 null。
//     /// </summary>
//     public string CreateLocalMod()
//     {
//         try
//         {
//             string modsRoot = localModsPath;
//             Directory.CreateDirectory(modsRoot);

//             string id = null;
//             for (int i = 1; i <= 999; i++)
//             {
//                 string candidate = $"new_mod_{i}";
//                 if (!modContextDic.ContainsKey(candidate) && !Directory.Exists(Path.Combine(modsRoot, candidate)))
//                 {
//                     id = candidate;
//                     break;
//                 }
//             }
//             if (id == null)
//             {
//                 LogManager.Instance.Warning("[ModMgr] CreateLocalMod: 无法分配未占用的 MOD id（new_mod_1~999 均已存在）");
//                 return null;
//             }

//             string modPath = Path.Combine(modsRoot, id);
//             Directory.CreateDirectory(Path.Combine(modPath, "Config"));
//             Directory.CreateDirectory(Path.Combine(modPath, "Assembly"));

//             var info = new ModInfo { id = id, name = $"新建 MOD {id}", version = "0.1.0" };
//             File.WriteAllText(Path.Combine(modPath, "info.json"),
//                 JsonConvert.SerializeObject(info, Formatting.Indented));
//             File.WriteAllText(Path.Combine(modPath, "Config/language.json"), "[]");
//             File.WriteAllText(Path.Combine(modPath, "Config/field.json"), "[]");
//             File.WriteAllText(Path.Combine(modPath, "Config/assets.json"), "[]");

//             LogManager.Instance.Info($"[ModMgr] 已创建 MOD 骨架: {modPath}（放入 DLL 后点\"重载全部\"加载）");
//             return modPath;
//         }
//         catch (Exception ex)
//         {
//             LogManager.Instance.Error($"[ModMgr] CreateLocalMod failed: {ex}");
//             return null;
//         }
//     }

//     /// <summary>获取 MOD 根目录路径（本地与 Steam 来源均有缓存），无缓存返回 null</summary>
//     public string GetModRootPath(string modId)
//     {
//         return rootPathDic.TryGetValue(modId, out var path) ? path : null;
//     }

//     /// <summary>在系统资源管理器中打开指定目录（存在性校验，无效则打 Warning）</summary>
//     public void OpenFolder(string path)
//     {
//         if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
//         {
//             LogManager.Instance.Warning($"[ModMgr] OpenFolder: 目录不存在 [{path}]");
//             return;
//         }
//         Application.OpenURL("file:///" + path.Replace('\\', '/'));
//     }

//     // MOD的根目录路径，包括本地以及从Steam下载的（id, path）
//     private Dictionary<string, string> rootPathDic = new Dictionary<string, string>();
//     // MOD上下文信息
//     private Dictionary<string, ModContext> modContextDic = new Dictionary<string, ModContext>();
//     // 正确顺序的MOD ID列表（优先级由低到高，高优先级的MOD逻辑上会覆盖低优先级的MOD）
//     // 拓扑序：被依赖者(dep)排前（低优先级），依赖者(mod)排后（高优先级），由 BuildAssetCache 中后者覆盖前者实现
//     private List<string> sortIds = new List<string>();
//     // 资源缓存（key为资源路径，value为加载后的资源对象）
//     private Dictionary<string, UnityEngine.Object> _assetCache = new();
//     // 本地化文本缓存（key为LanguageItem的key，value为对应语言的文本）
//     private Dictionary<string, LanguageItem> _textCache = new();
//     // 字段修改缓存（key为FieldItem的className.fieldName，value为对应的PatchItem列表）
//     private Dictionary<string, List<PatchItem>> _fieldCache = new Dictionary<string, List<PatchItem>>();

//     // 所有已加载 MOD 的 Assembly 目录，供 AssemblyResolve 依赖解析时探测
//     private readonly List<string> _modAssemblyDirs = new List<string>();
//     // AssemblyResolve 钩子只允许挂载一次（重复 InitializeMods 重载时不重复订阅）
//     private bool _resolveHookInstalled = false;
//     // 已禁用的 MOD id 集合（持久化到存档槽位 SystemArchive.ModData，启动时跳过激活）
//     private HashSet<string> _disabledIds = new HashSet<string>();



//     #region 生命周期
//     // 初始化是否完成。InitializeMods 是 async，完成前 Update 不得遍历 modContextDic，
//     // 否则会在加载阶段（字典正被增量写入）枚举字典抛 InvalidOperationException
//     private bool _initialized = false;

//     private async void Awake()
//     {
//         if (!Hotfix.Config.ClientConfig.Instance.EnableModSystem)
//         {
//             LogManager.Instance.Info("[ModMgr] MOD 系统已禁用（client_config.json enableModSystem=false），跳过初始化");
//             return;
//         }
//         try
//         {
//             await InitializeMods();
//         }
//         catch (Exception ex)
//         {
//             // async void 的异常无法被基类捕获，这里显式记录避免被吞
//             LogManager.Instance.Error($"[ModMgr] ModMgr.InitializeMods failed: {ex}");
//         }
//     }

//     private void Update()
//     {
//         // MOD 独立日志定期落盘（放在 _initialized 判断之前，初始化期间已产生的日志也能刷出）
//         ModLogService.TryFlush(3f);

//         if (!_initialized)
//             return;

//         foreach (var context in modContextDic.Values)
//         {
//             if (context.IsActive)
//             {
//                 context.InvokeOnUpdate();
//             }
//         }
//     }

//     protected override void OnDestroy()
//     {
//         // 反挂载依赖解析钩子，避免销毁后仍被 AppDomain 回调
//         if (_resolveHookInstalled)
//         {
//             AppDomain.CurrentDomain.AssemblyResolve -= OnModAssemblyResolve;
//             _resolveHookInstalled = false;
//         }

//         foreach (var context in modContextDic.Values)
//         {
//             if (context.IsActive)
//             {
//                 context.IsActive = false;
//             }
//         }

//         // 进程内销毁前把所有 MOD 独立日志落盘（Application.quitting 另有兜底）
//         ModLogService.FlushAll();

//         base.OnDestroy();
//     }
//     #endregion

//     /// <summary>
//     /// 初始化MOD
//     /// </summary>
//     public async UniTask InitializeMods()
//     {
//         // 初始化期间禁止 Update 遍历字典（避免枚举期间字典被 LoadMod 增量修改）
//         _initialized = false;

//         // 先停用所有已激活 MOD（触发 OnUnload），避免重载时旧 context 被直接 Clear 导致清理逻辑丢失
//         foreach (var context in modContextDic.Values)
//         {
//             if (context.IsActive)
//                 context.IsActive = false;
//         }

//         rootPathDic.Clear();
//         modContextDic.Clear();
//         sortIds.Clear();
//         _assetCache.Clear();
//         _textCache.Clear();
//         _fieldCache.Clear();
//         _modAssemblyDirs.Clear();
//         // 读取用户禁用的 MOD 集合（启动/重载时跳过激活）
//         _disabledIds = LoadDisabledIds();

//         // MOD 体系整体重载：清空所有 MOD 注册的 WS 消息处理器，防止陈旧 handler 泄漏
//         WebSocketMgr.Instance?.ClearAllModMessageHandlers();

//         // 挂载全局依赖解析钩子（仅一次）：MOD DLL 引用的第三方库在默认探测路径找不到时，
//         // 到各 MOD 的 Assembly 目录中按程序集名查找
//         if (!_resolveHookInstalled)
//         {
//             AppDomain.CurrentDomain.AssemblyResolve += OnModAssemblyResolve;
//             _resolveHookInstalled = true;
//         }
//         // 加载MOD
//         ScanMods(localModsPath);
//         foreach(var path in installedModsPath)
//             LoadMod(path);
//         // 优先级排序
//         Sort(modContextDic.Values.ToList());
//         // 尝试应用上次保存的顺序（仅当保存的 id 集合与当前完全一致时才覆盖，否则沿用拓扑序）
//         TryApplySavedOrder();
//         // 构建资源缓存（此时所有 context 仍为 IsActive=false，缓存构建本身不依赖激活状态之外的逻辑）
//         await BuildAssetCache();
//         // 排序与缓存就绪后统一激活所有 MOD（跳过用户禁用的），触发 OnLoad
//         ActivateAllMods();

//         // 初始化完成，允许 Update 驱动 OnUpdate
//         _initialized = true;
//     }

//     /// <summary>
//     /// 运行时增量加载单个本地 MOD 并激活（"创建 MOD"后即时出现在列表，无需"重载全部"整包重载）。
//     /// 不重排现有顺序：新 MOD 追加到 sortIds 末尾（列表底部=最高优先级，同名资源覆盖其他 MOD）。
//     /// </summary>
//     public void LoadAndActivateMod(string modPath)
//     {
//         if (string.IsNullOrEmpty(modPath) || !Directory.Exists(modPath))
//             return;

//         // LoadMod 不返回 id，用前后键差集找出新增的
//         var before = new HashSet<string>(modContextDic.Keys);
//         LoadMod(modPath, isLocal: true);
//         string newId = null;
//         foreach (var id in modContextDic.Keys)
//         {
//             if (!before.Contains(id))
//             {
//                 newId = id;
//                 break;
//             }
//         }
//         if (newId == null)
//             return; // 加载失败（LoadMod 内部已记日志）

//         if (!sortIds.Contains(newId))
//             sortIds.Add(newId);

//         // 与初始化惯例一致：新建即激活（不在禁用集合）；空骨架无资源，无需重建缓存
//         if (modContextDic.TryGetValue(newId, out var context) && context != null && !context.IsActive)
//             context.IsActive = true;

//         LogManager.Instance.Info($"[ModMgr] Mod [{newId}] created and loaded");
//     }

//     /// <summary>
//     /// 尝试将本地保存的 MOD 顺序应用到 sortIds。
//     /// 仅当保存列表的 id 集合与当前 sortIds 完全一致时才覆盖，避免缺失/新增 MOD 时错乱。
//     /// </summary>
//     private void TryApplySavedOrder()
//     {
//         var saved = LoadSavedModOrder();
//         if (saved == null || saved.Count == 0)
//             return;

//         // 集合必须完全一致（顺序无关），否则不应用
//         var currentSet = new HashSet<string>(sortIds);
//         var savedSet = new HashSet<string>(saved);
//         if (currentSet.Count != savedSet.Count || !currentSet.SetEquals(savedSet))
//         {
//             LogManager.Instance.Info("[ModMgr] Saved mod order does not match current mod set, keep topological order");
//             return;
//         }

//         sortIds = saved;
//         LogManager.Instance.Info("[ModMgr] Applied saved mod order");
//     }

//     /// <summary>
//     /// 激活所有已加载的 MOD（按 sortIds 顺序，确保依赖者先被依赖者激活）。
//     /// 跳过用户禁用的 MOD（_disabledIds）。
//     /// </summary>
//     public void ActivateAllMods()
//     {
//         foreach (var id in sortIds)
//         {
//             if (_disabledIds.Contains(id))
//                 continue;
//             if (modContextDic.TryGetValue(id, out var context) && context != null)
//                 context.IsActive = true;
//         }
//     }

//     /// <summary>
//     /// 获取指定 id 的 MOD 上下文（MOD 管理 UI 调用），不存在返回 null
//     /// </summary>
//     public ModContext GetModContext(string modId)
//     {
//         if (string.IsNullOrEmpty(modId))
//             return null;
//         return modContextDic.TryGetValue(modId, out var context) ? context : null;
//     }

//     /// <summary>
//     /// 运行时启用/禁用单个 MOD（MOD 管理 UI 调用）。
//     /// 切换激活状态（触发 OnLoad/OnUnload）后重建资源缓存（仅激活 MOD 参与），并持久化禁用列表。
//     /// </summary>
//     /// <returns>true=状态发生变化</returns>
//     public async UniTask<bool> ToggleMod(string modId, bool active)
//     {
//         var context = GetModContext(modId);
//         if (context == null || context.IsActive == active)
//             return false;

//         // 生命周期调用；OnLoad 失败时 IsActive 保持 false，UI 以实际状态为准
//         context.IsActive = active;

//         // 更新禁用集合并持久化
//         if (active) _disabledIds.Remove(modId);
//         else _disabledIds.Add(modId);
//         SaveDisabledIds();

//         // 重建缓存：仅激活的 MOD 参与覆盖（activeOnly=true）
//         await BuildAssetCache(activeOnly: true);
//         return true;
//     }

//     /// <summary>
//     /// 删除一个本地 MOD：卸载并移除注册（上下文/排序/禁用列表）后递归删除其目录。
//     /// 安全护栏：仅允许删除 localModsPath 之下的目录——Steam MOD 目录由 Steam 订阅管理，不走此删除。
//     /// 已 LoadFrom 的 DLL 仍驻留进程（无法卸载），重启后彻底消失；目录删除失败时注册已移除，重载可复原。
//     /// </summary>
//     /// <returns>true=删除成功</returns>
//     public bool DeleteMod(string modId)
//     {
//         if (string.IsNullOrEmpty(modId) || !modContextDic.TryGetValue(modId, out var context) || context == null)
//             return false;

//         rootPathDic.TryGetValue(modId, out string modPath);

//         // 只删本地 Mods 目录下的内容，防止意外递归删除其他路径
//         string localRoot = Path.GetFullPath(localModsPath);
//         if (string.IsNullOrEmpty(modPath) ||
//             !Path.GetFullPath(modPath).StartsWith(localRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
//         {
//             LogManager.Instance.Warning($"[ModMgr] DeleteMod refused: [{modId}] path not under local Mods dir ({modPath})");
//             return false;
//         }

//         // 1.卸载并移除注册（IsActive=false 触发 OnUnload/日志 writer 关闭/调试按钮清理）
//         if (context.IsActive)
//             context.IsActive = false;
//         modContextDic.Remove(modId);
//         rootPathDic.Remove(modId);
//         sortIds.Remove(modId);
//         if (_disabledIds.Remove(modId))
//             SaveDisabledIds();
//         // 持久化移除后的顺序：存档 ModOrder 里残留已删 id 会让 TryApplySavedOrder
//         // 的"集合完全一致"校验失败，下次启动整个自定义顺序被静默丢弃
//         SaveMods();

//         // 2.重建缓存，让该 MOD 的资源/文本/字段补丁立即失效（与 ToggleMod 同策略）
//         BuildAssetCache(activeOnly: true).Forget();

//         // 3.递归删除目录
//         try
//         {
//             Directory.Delete(modPath, true);
//             LogManager.Instance.Info($"[ModMgr] Mod [{modId}] deleted: {modPath}");
//             return true;
//         }
//         catch (Exception ex)
//         {
//             LogManager.Instance.Error($"[ModMgr] Failed to delete mod folder {modPath}: {ex}");
//             return false;
//         }
//     }


//     #region 存档持久化（走 ArchiveManager 默认槽位的 SystemArchive.ModData）

//     /// <summary>
//     /// 取当前存档槽位（优先从 ArchiveManager 内存缓存取，未缓存时从文件加载）。
//     /// 内存探测走 TryGetSlot（静默），避免"slot不存在"误报刷 Error。
//     /// </summary>
//     private ArchiveSlot GetArchiveSlot()
//     {
//         try
//         {
//             var infos = ArchiveManager.Instance?.GetAllSlotInfos();
//             if (infos == null || infos.Count <= 0)
//                 return null;

//             var info = infos[infos.Count - 1];
//             var slot = ArchiveManager.Instance.GetSlot(info.ID) as ArchiveSlot;
//             if (slot == null)
//                 slot = ArchiveManager.Instance.LoadSync<ArchiveSlot>(info.GetFileName());
//             return slot;
//         }
//         catch (Exception ex)
//         {
//             LogManager.Instance.Error($"[ModMgr] GetArchiveSlot failed: {ex}");
//             return null;
//         }
//     }

//     // 取 MOD 存档数据（存档体系未就绪时返回 null，调用方需容忍）
//     private ModArchiveData GetModArchiveData()
//     {
//         var data = GetArchiveSlot()?.System?.ModData;
//         // 兜底：极旧存档反序列化路径未走到 OnAfterDeserialize 补默认值时不返回 null
//         return data;
//     }

//     // 禁用列表持久化（写入存档槽位 SystemArchive.ModData）
//     private void SaveDisabledIds()
//     {
//         var slot = GetArchiveSlot();
//         if (slot?.System == null)
//         {
//             LogManager.Instance.Warning("[ModMgr] SaveDisabledIds: archive slot not ready, disabled state not persisted");
//             return;
//         }

//         if (slot.System.ModData == null)
//             slot.System.ModData = new ModArchiveData();
//         slot.System.ModData.DisabledModIds = _disabledIds.ToList();
//         ArchiveManager.Instance.SaveSync(slot);
//     }

//     private HashSet<string> LoadDisabledIds()
//     {
//         var result = new HashSet<string>();
//         var data = GetModArchiveData();
//         if (data?.DisabledModIds != null)
//             foreach (var id in data.DisabledModIds) result.Add(id);
//         return result;
//     }


//     /// <summary>
//     /// 保存Mod的顺序到存档槽位（SystemArchive.ModData.ModOrder），以便下次加载时参考
//     /// </summary>
//     public void SaveMods()
//     {
//         if (sortIds == null || sortIds.Count == 0)
//             return;

//         var slot = GetArchiveSlot();
//         if (slot?.System == null)
//         {
//             LogManager.Instance.Warning("[ModMgr] SaveMods: archive slot not ready, mod order not persisted");
//             return;
//         }

//         if (slot.System.ModData == null)
//             slot.System.ModData = new ModArchiveData();
//         slot.System.ModData.ModOrder = sortIds.ToList();
//         ArchiveManager.Instance.SaveSync(slot);
//         LogManager.Instance.Info("[ModMgr] Mod order saved to archive");
//     }

//     /// <summary>
//     /// 从存档槽位加载上次保存的 Mod 顺序（若存在且仍与当前已加载的 mod 集合一致则应用）
//     /// </summary>
//     public List<string> LoadSavedModOrder()
//     {
//         var data = GetModArchiveData();
//         return data?.ModOrder;
//     }

//     #endregion


//     /// <summary>
//     /// 扫描MOD目录
//     /// </summary>
//     public void ScanMods(string modsRoot)
//     {
//         // 目录不存在时自动创建（用户数据目录可写），方便用户直接往里放 MOD
//         if (!Directory.Exists(modsRoot))
//         {
//             Directory.CreateDirectory(modsRoot);
//             return;
//         }

//         var dirs = Directory.GetDirectories(modsRoot);

//         foreach (var dir in dirs)
//         {
//             LoadMod(dir, isLocal: true);
//         }
//     }

//     /// <summary>
//     /// 读取 MOD 根目录下相对路径的 JSON 列表文件（Config 三件套）。
//     /// 缺失时按空列表处理并打 Info（不阻断 MOD 加载）；解析失败时 Warning 后同样降级为空，
//     /// 避免 JSON 手写错误导致整个 MOD 消失（此前异常会炸到外层 catch 直接跳过）。
//     /// </summary>
//     private List<T> LoadModConfigList<T>(string modPath, string relativePath)
//     {
//         string jsonPath = Path.Combine(modPath, relativePath);
//         if (!File.Exists(jsonPath))
//         {
//             LogManager.Instance.Info($"[ModMgr] {relativePath} not found, treating as empty: {modPath}");
//             return new List<T>();
//         }

//         try
//         {
//             return JsonConvert.DeserializeObject<List<T>>(File.ReadAllText(jsonPath)) ?? new List<T>();
//         }
//         catch (Exception ex)
//         {
//             LogManager.Instance.Warning($"[ModMgr] Failed to parse {jsonPath}: {ex}");
//             return new List<T>();
//         }
//     }

//     /// <summary>
//     /// 加载指定目录下的 MOD（info.json + Config + Assembly）。
//     /// </summary>
//     /// <param name="modPath">MOD 根目录</param>
//     /// <param name="isLocal">是否为本地 Mods 目录来源（用于回填 ModInfo.local）</param>
//     public void LoadMod(string modPath, bool isLocal = false)
//     {
//         try
//         {
//             // 1.读取info.json
//             string jsonPath = Path.Combine(modPath, "info.json");

//             if (!File.Exists(jsonPath))
//             {
//                 LogManager.Instance.Warning($"[ModMgr] info.json not found: {modPath}");
//                 return;
//             }

//             string json = File.ReadAllText(jsonPath);
//             ModInfo info = JsonConvert.DeserializeObject<ModInfo>(json);
//             // info.json 为空/格式错时 DeserializeObject 返回 null，id 缺失会导致字典 null 键 NRE，
//             // 两者都清晰拒绝（这是 LoadMod 唯一的硬性要求），避免炸到外层 catch 报晦涩错误
//             if (info == null || string.IsNullOrEmpty(info.id))
//             {
//                 LogManager.Instance.Warning($"[ModMgr] info.json invalid (unparsable or missing id): {modPath}");
//                 return;
//             }
//             // 回填来源标记：本地扫描的为 local=true，Steam 安装的为 local=false
//             info.local = isLocal;

//             // 若同 id 的旧 context 已存在（重载场景），先将其停用以触发 OnUnload，再移除引用
//             if (!string.IsNullOrEmpty(info.id) && modContextDic.TryGetValue(info.id, out var oldContext))
//             {
//                 if (oldContext.IsActive)
//                     oldContext.IsActive = false;
//                 modContextDic.Remove(info.id);
//                 rootPathDic.Remove(info.id);
//             }

//             ModContext context = new()
//             {
//                 Info = info,
//                 IsActive = false,
//             };

//             // 2.获取预览图
//             string priviewPath = Path.Combine(modPath, "preview.png");
//             if (File.Exists(priviewPath))
//             {
//                 using (FileStream fileStream = File.OpenRead(priviewPath))
//                 {
//                     Texture2D texture2D = new Texture2D(256, 256);
//                     byte[] array = new byte[fileStream.Length];
//                     // FileStream.Read 不保证一次读满整个 buffer，循环读取直到读完或到达末尾
//                     int totalRead = 0;
//                     while (totalRead < array.Length)
//                     {
//                         int read = fileStream.Read(array, totalRead, array.Length - totalRead);
//                         if (read <= 0)
//                             break;
//                         totalRead += read;
//                     }

//                     if (totalRead == array.Length && ImageConversion.LoadImage(texture2D, array))
//                     {
//                         context.PreviewImage = texture2D;
//                     }
//                     else
//                     {
//                         // 加载失败时销毁空 texture，避免资源泄漏
//                         if (texture2D != null)
//                             UnityEngine.Object.Destroy(texture2D);
//                     }
//                 }
//             }

//             // 3.读取配置表（缺失/解析失败按空列表处理，不阻断加载：
//             // 纯图片 MOD 可只有 assets.json，纯代码 MOD 可完全没有 Config 目录）
//             context.LanguageItems = LoadModConfigList<LanguageItem>(modPath, "Config/language.json");
//             context.FieldItems = LoadModConfigList<FieldItem>(modPath, "Config/field.json");
//             context.AssetItems = LoadModConfigList<AssetItem>(modPath, "Config/assets.json");

//             // 4.加载MOD DLL（可选）：Assembly 目录缺失/无 DLL/入口类不可用时降级为纯资源 MOD，
//             // 仍注册进列表——资源替换/本地化/字段补丁照常生效，仅跳过代码生命周期
//             string assemblyPath = Path.Combine(modPath, "Assembly");
//             if (!TryLoadModCode(context, info, assemblyPath))
//             {
//                 LogManager.Instance.Info($"[ModMgr] Mod [{info.id}] loaded without code (asset/config only): {modPath}");
//             }

//             modContextDic[info.id] = context;
//             rootPathDic[info.id] = modPath;

//             // 注意：此处不立即激活。激活统一在 InitializeMods 的 Sort+BuildAssetCache 完成后进行，
//             // 确保 OnLoad 执行时排序与资源/文本/字段缓存已就绪（避免 OnLoad 提前访问空缓存）。
//         }
//         catch (Exception ex)
//         {
//             LogManager.Instance.Error($"[ModMgr] Failed to load mod from {modPath}: {ex}");
//         }

//     }

//     /// <summary>
//     /// 加载 Assembly 目录下的 DLL 并把入口类解析到 context。
//     /// 返回 false 表示无可用代码（目录缺失/无 DLL/全部加载失败/入口类不可用），
//     /// 调用方降级为纯资源 MOD 继续注册。注意：已成功 LoadFrom 的 DLL 会驻留进程（无法卸载）。
//     /// </summary>
//     private bool TryLoadModCode(ModContext context, ModInfo info, string assemblyPath)
//     {
//         if (!Directory.Exists(assemblyPath))
//         {
//             LogManager.Instance.Info($"[ModMgr] Assembly folder not found, mod [{info.id}] loads as asset/config only: {assemblyPath}");
//             return false;
//         }

//         // 先注册目录再加载：LoadFrom 触发依赖解析时 OnModAssemblyResolve 才能在本目录找到依赖 DLL
//         if (!_modAssemblyDirs.Contains(assemblyPath))
//             _modAssemblyDirs.Add(assemblyPath);

//         string[] files = Directory.GetFiles(assemblyPath);
//         string[] assemblyFiles = files.Where(f => f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).ToArray();
//         if (assemblyFiles.Length == 0)
//         {
//             LogManager.Instance.Info($"[ModMgr] No .dll in {assemblyPath}, mod [{info.id}] loads as asset/config only");
//             return false;
//         }

//         // 注意：Assembly.LoadFrom 加载的 DLL 无法运行时卸载（.NET Framework/Mono 限制），
//         // 同名程序集重复 LoadFrom 会命中缓存返回旧版本（DLL 更新需重启进程生效）
//         var modAssemblies = new List<Assembly>();
//         foreach (var dll in assemblyFiles)
//         {
//             try
//             {
//                 modAssemblies.Add(Assembly.LoadFrom(dll));
//             }
//             catch (Exception ex)
//             {
//                 // 单个依赖 DLL 加载失败不阻断整个 MOD，主 DLL 缺它时会在解析阶段报错
//                 LogManager.Instance.Warning($"[ModMgr] Failed to load assembly {dll}: {ex}");
//             }
//         }
//         if (modAssemblies.Count == 0)
//         {
//             LogManager.Instance.Warning($"[ModMgr] All assemblies failed to load in {assemblyPath}, mod [{info.id}] loads as asset/config only");
//             return false;
//         }

//         // 定位入口类型：
//         // 1) info.json 指定了 entryClass → 在本 MOD 的所有程序集中按全限定名查找（兼容短类名）
//         // 2) 未指定或找不到 → 扫描所有程序集中实现 IModEntry 的类型，恰好一个时自动采用
//         Type type = null;
//         if (!string.IsNullOrEmpty(info.entryClass))
//         {
//             foreach (var asm in modAssemblies)
//             {
//                 type = asm.GetType(info.entryClass) ?? FindTypeByName(asm, info.entryClass);
//                 if (type != null)
//                     break;
//             }
//             if (type == null)
//             {
//                 LogManager.Instance.Warning($"[ModMgr] Entry class not found: {info.entryClass} in {assemblyPath}, trying IModEntry scan");
//             }
//         }

//         if (type == null)
//         {
//             var entryTypes = new List<Type>();
//             foreach (var asm in modAssemblies)
//             {
//                 Type[] types;
//                 try { types = asm.GetTypes(); }
//                 catch (ReflectionTypeLoadException rtle) { types = rtle.Types; } // 部分类型加载失败时仅取成功的
//                 catch { continue; }

//                 foreach (var t in types)
//                 {
//                     if (t != null && t.IsClass && !t.IsAbstract && typeof(IModEntry).IsAssignableFrom(t))
//                         entryTypes.Add(t);
//                 }
//             }

//             if (entryTypes.Count == 1)
//             {
//                 type = entryTypes[0];
//                 LogManager.Instance.Info($"[ModMgr] Mod [{info.id}] auto-detected entry class: {type.FullName}");
//             }
//             else
//             {
//                 if (entryTypes.Count > 1)
//                 {
//                     LogManager.Instance.Warning($"[ModMgr] Mod [{info.id}] found {entryTypes.Count} IModEntry implementations " +
//                         $"({string.Join(", ", entryTypes.Select(t => t.FullName))}), specify entryClass in info.json; code skipped");
//                 }
//                 else
//                 {
//                     LogManager.Instance.Warning($"[ModMgr] Mod [{info.id}] entry class not found and no IModEntry implementation in {assemblyPath} " +
//                         $"(assembly loaded but unusable, will stay resident); code skipped, loads as asset/config only");
//                 }
//                 return false;
//             }
//         }

//         // 入口类必须提供 public 无参构造，给作者明确的报错提示
//         try
//         {
//             context.ClassInstance = Activator.CreateInstance(type);
//         }
//         catch (MissingMethodException)
//         {
//             LogManager.Instance.Warning($"[ModMgr] Mod [{info.id}] entry class [{info.entryClass}] has no public parameterless constructor; code skipped");
//             return false;
//         }

//         // 优先使用 IModEntry 接口约定；未实现接口时回退到字符串反射（兼容旧 MOD）
//         if (typeof(IModEntry).IsAssignableFrom(type))
//         {
//             var entry = (IModEntry)context.ClassInstance;
//             context.IsModEntry = true;
//             context.ModEntry = entry;
//         }
//         else
//         {
//             context.OnLoadMethod = type.GetMethod("OnLoad");
//             context.OnUpdateMethod = type.GetMethod("OnUpdate");
//             context.OnUnloadMethod = type.GetMethod("OnUnload");
//             if (context.OnLoadMethod == null || context.OnUpdateMethod == null || context.OnUnloadMethod == null)
//             {
//                 LogManager.Instance.Warning($"[ModMgr] Mod [{info.id}] entry class [{info.entryClass}] does not implement IModEntry and is missing OnLoad/OnUpdate/OnUnload methods; lifecycle calls will be skipped");
//             }
//         }

//         return true;
//     }

//     /// <summary>
//     /// 获取当前所有MOD的上下文信息列表（排序后）
//     /// </summary>
//     /// <returns></returns>
//     public List<ModContext> GetAllModContexts()
//     {
//         if(sortIds == null ||sortIds.Count <= 0)
//             Sort(modContextDic.Values.ToList());

//         var list = new List<ModContext>();
//         foreach (var id in sortIds)
//         {
//             if(modContextDic.TryGetValue(id, out var context))
//                 list.Add(context);
//         }
//         return list;
//     }

//     /// <summary>
//     /// 重新排序MOD（上移或下移）
//     /// </summary>
//     /// <param name="modId">MOD的ID</param>
//     /// <param name="signal">信号，0表示上移，1表示下移</param>
//     public void ReSort(string modId, int signal)
//     {
//         if (string.IsNullOrEmpty(modId) || sortIds == null || sortIds.Count == 0)
//             return;

//         int index = sortIds.IndexOf(modId);
//         // modId 不存在时不操作，避免 sortIds[-1] 越界
//         if (index < 0)
//         {
//             LogManager.Instance.Warning($"[ModMgr] ReSort: modId not found in sortIds: {modId}");
//             return;
//         }

//         if (signal == 0) // 上移
//         {
//             if(index == 0)
//                 return;
//             var temp = sortIds[index - 1];
//             sortIds[index - 1] = sortIds[index];
//             sortIds[index] = temp;
//         }
//         else
//         {
//             if(index == sortIds.Count - 1)
//                 return;
//             var temp = sortIds[index + 1];
//             sortIds[index + 1] = sortIds[index];
//             sortIds[index] = temp;
//         }
//     }


//     /// <summary>
//     /// Mod按依赖关系进行拓扑排序。
//     /// 缺失依赖/循环依赖时不抛异常中断整个加载，而是降级：跳过无效依赖、把剩余未排序的按原序追加，
//     /// 保证即使依赖声明有问题，MOD 仍能尽量被加载激活。
//     /// </summary>
//     private List<string> Sort(List<ModContext> mods)
//     {
//         var modList = mods.ToList();

//         // id -> mod（防御重复 id：后者覆盖前者并告警，避免 ToDictionary 抛重复键异常）
//         var modMap = new Dictionary<string, ModContext>();
//         foreach (var mod in modList)
//         {
//             if (mod?.Info?.id == null)
//                 continue;
//             if (modMap.ContainsKey(mod.Info.id))
//             {
//                 LogManager.Instance.Warning($"[ModMgr] Duplicate mod id detected: {mod.Info.id}, later one overrides");
//             }
//             modMap[mod.Info.id] = mod;
//         }

//         // 入度
//         var indegree = new Dictionary<string, int>();

//         // 邻接表
//         var graph = new Dictionary<string, List<string>>();

//         foreach (var kv in modMap)
//         {
//             indegree[kv.Key] = 0;
//             graph[kv.Key] = new List<string>();
//         }

//         // 构建依赖图
//         foreach (var kv in modMap)
//         {
//             var mod = kv.Value;
//             if (mod.Info.dependencies == null)
//                 continue;
//             foreach (var dep in mod.Info.dependencies)
//             {
//                 if (!modMap.ContainsKey(dep))
//                 {
//                     // 缺失依赖：跳过该依赖关系而非中断，记录告警
//                     LogManager.Instance.Warning($"[ModMgr] Mod [{mod.Info.id}] missing dependency [{dep}], ignore this dependency");
//                     continue;
//                 }

//                 graph[dep].Add(mod.Info.id);
//                 indegree[mod.Info.id]++;
//             }
//         }

//         // 队列（入度为0）
//         var queue = new Queue<string>(
//             indegree.Where(x => x.Value == 0).Select(x => x.Key)
//         );

//         var result = new List<ModContext>();

//         while (queue.Count > 0)
//         {
//             var id = queue.Dequeue();
//             result.Add(modMap[id]);

//             foreach (var next in graph[id])
//             {
//                 indegree[next]--;

//                 if (indegree[next] == 0)
//                     queue.Enqueue(next);
//             }
//         }

//         // 检测循环依赖：把未能排序的（仍有入度）按原序追加，保证不丢 MOD
//         if (result.Count != modMap.Count)
//         {
//             LogManager.Instance.Warning("[ModMgr] Circular dependency detected in mods, appending remaining in original order");
//             var sortedSet = new HashSet<string>(result.Select(m => m.Info.id));
//             foreach (var kv in modMap)
//             {
//                 if (!sortedSet.Contains(kv.Key))
//                     result.Add(kv.Value);
//             }
//         }

//         sortIds = result.Select(m => m.Info.id).ToList();
//         return sortIds;
//     }

    
//     /// <summary>
//     /// 构建资源缓存（根据MOD的优先级顺序，加载MOD中的资源并覆盖同名资源，最终形成一个统一的资源访问接口）
//     /// </summary>
//     /// <param name="activeOnly">
//     /// true=仅已激活（IsActive）的 MOD 参与缓存构建（运行时启停后重建用）；
//     /// false=全部参与（初始化流程用：调用时所有 context 尚未激活，激活在其后统一进行）
//     /// </param>
//     public async UniTask BuildAssetCache(bool activeOnly = false)
//     {
//         _assetCache.Clear();
//         _textCache.Clear();
//         _fieldCache.Clear();
//         foreach (var id in sortIds)
//         {
//             // 缓存构建在激活之前进行，此时 context.IsActive 尚为 false，
//             // 因此只跳过 null（加载失败的），不依赖激活状态（初始化流程）；
//             // activeOnly=true 时（运行时启停重建）额外跳过未激活 MOD
//             if (!modContextDic.TryGetValue(id, out var context) || context == null)
//                 continue;
//             if (activeOnly && !context.IsActive)
//                 continue;

//             rootPathDic.TryGetValue(id, out var rootPath);
//             if (string.IsNullOrEmpty(rootPath))
//             {
//                 LogManager.Instance.Warning($"[ModMgr] BuildAssetCache: rootPath not found for mod [{id}], skip its assets");
//                 continue;
//             }
//             rootPath = Path.Combine(rootPath, "Assets");

//             foreach (var item in context.AssetItems)
//             {
//                 // 这里简单地将资源路径作为key
//                 var result = await ModExcuter.GetAsset<UnityEngine.Object>(rootPath, item);
//                 if (result != null)
//                     _assetCache[item.assetName] = result;
//             }

//             foreach (var item in context.LanguageItems)
//             {
//                 _textCache[item.key] = item;
//             }

//             foreach(var item in context.FieldItems)
//             {
//                 string key = $"{item.className}.{item.fieldName}";
//                 if (!_fieldCache.ContainsKey(key) || _fieldCache[key] == null)
//                     _fieldCache[key] = new List<PatchItem>();
//                 _fieldCache[key].AddRange(item.patchItems);
//             }
//         }

//         LogManager.Instance.Info("[ModMgr] assetCount:" + _assetCache.Count);
//         LogManager.Instance.Info("[ModMgr] textCount:" + _textCache.Count);
//         LogManager.Instance.Info("[ModMgr] fieldCount:" + _fieldCache.Count);

//         // 字段补丁不在此自动应用——静态字段依赖游戏配置系统初始化完成，
//         // Awake 阶段配置可能尚未就绪导致 originValue 为 null 而静默失效。
//         // 由外部配置系统初始化完成后主动调用 ApplyFieldPatches() / ApplyFieldPatchesTo(instance)。
//     }

//     /// <summary>
//     /// 将 _fieldCache 中聚合的字段补丁应用到对应的静态字段上。
//     /// key 形如 "Namespace.ClassName.FieldName"，按优先级顺序累积（高优先级 MOD 的补丁追加在后，最后执行）。
//     /// </summary>
//     public void ApplyFieldPatches()
//     {
//         foreach (var kv in _fieldCache)
//         {
//             if (kv.Value == null || kv.Value.Count == 0)
//                 continue;

//             // key = className.fieldName，拆出 className（可能含点）与末段 fieldName
//             int dot = kv.Key.LastIndexOf('.');
//             if (dot <= 0)
//             {
//                 LogManager.Instance.Warning($"[ModMgr] Invalid fieldCache key: {kv.Key}");
//                 continue;
//             }
//             string className = kv.Key.Substring(0, dot);
//             string fieldName = kv.Key.Substring(dot + 1);

//             var fieldItem = new FieldItem
//             {
//                 className = className,
//                 fieldName = fieldName,
//                 patchItems = kv.Value
//             };

//             ModExcuter.ModifyStaticField(fieldItem);
//         }
//     }

//     /// <summary>
//     /// 将匹配目标实例类型的字段补丁应用到该实例上（供外部配置系统调用）。
//     /// 遍历 _fieldCache 中 className 与 target 类型全名匹配的条目。
//     /// </summary>
//     public void ApplyFieldPatchesTo(object target)
//     {
//         if (target == null)
//             return;

//         var targetType = target.GetType();
//         var fullName = targetType.FullName;
//         var shortName = targetType.Name;

//         foreach (var kv in _fieldCache)
//         {
//             int dot = kv.Key.LastIndexOf('.');
//             if (dot <= 0)
//                 continue;
//             string className = kv.Key.Substring(0, dot);
//             string fieldName = kv.Key.Substring(dot + 1);

//             // 兼容 className 写全限定名或短类名两种情况
//             if (className != fullName && className != shortName)
//                 continue;

//             var fieldItem = new FieldItem
//             {
//                 className = className,
//                 fieldName = fieldName,
//                 patchItems = kv.Value
//             };
//             ModExcuter.ModifyField(target, fieldItem);
//         }
//     }

//     /// <summary>
//     /// 获取资源对象
//     /// 注意：Texture2D/AudioClip 每次返回 Clone 副本（设计取舍——调用方需要可独立修改/销毁的实例，
//     /// 避免多个使用者共享同一底层资源互相影响）。频繁调用会有 Clone 开销，如需复用由调用方自行缓存副本。
//     /// </summary>
//     /// <param name="assetName"></param>
//     /// <returns></returns>
//     public UnityEngine.Object GetAsset(string assetName)
//     {
//         if (_assetCache.TryGetValue(assetName, out var asset))
//         {
//             if(asset is Texture2D texture)
//                 return CommonUtils.CloneTexture2D(texture);
//             else if(asset is AudioClip clip)
//                 return CommonUtils.CloneAudioClip(clip);
//         }
//         return null;
//     }

    

//     #region 私有

//        /// <summary>
//     /// MOD 依赖解析：MOD DLL 引用的程序集在游戏默认探测路径找不到时，
//     /// 到各 MOD 的 Assembly 目录中按程序集名（不含版本/公钥）查找同名 DLL 加载。
//     /// 返回 null 表示仍由运行时按默认规则处理（可能最终抛 FileNotFoundException）。
//     /// </summary>
//     private Assembly OnModAssemblyResolve(object sender, ResolveEventArgs args)
//     {
//         // args.Name 形如 "Foo, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null"，取简单名
//         string simpleName;
//         try { simpleName = new AssemblyName(args.Name).Name; }
//         catch { simpleName = args.Name.Split(',')[0]; }

//         foreach (var dir in _modAssemblyDirs)
//         {
//             try
//             {
//                 string candidate = Path.Combine(dir, simpleName + ".dll");
//                 if (File.Exists(candidate))
//                 {
//                     LogManager.Instance.Info($"[ModMgr] AssemblyResolve: loading [{simpleName}] from {candidate}");
//                     return Assembly.LoadFrom(candidate);
//                 }
//             }
//             catch (Exception ex)
//             {
//                 LogManager.Instance.Warning($"[ModMgr] AssemblyResolve: failed to load [{simpleName}] from {dir}: {ex}");
//             }
//         }
//         return null;
//     }

//     /// <summary>
//     /// 在指定程序集中按短类名查找类型（GetType 只认全限定名，这里兼容只写了 "ClassName" 的情况）
//     /// </summary>
//     private Type FindTypeByName(Assembly asm, string className)
//     {
//         Type[] types;
//         try { types = asm.GetTypes(); }
//         catch (ReflectionTypeLoadException rtle) { types = rtle.Types; }
//         catch { return null; }

//         return types.FirstOrDefault(t => t != null && t.Name == className);
//     }


//     #endregion
// }
