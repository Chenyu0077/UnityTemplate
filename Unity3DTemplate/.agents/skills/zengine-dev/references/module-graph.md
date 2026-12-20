<!-- 由 sync_zengine_skill.py 从 Docs/05-参考/ZEngine/zengine-api.md 生成，请勿手改 -->

## 模块依赖图

```
LogManager（无依赖，必须最先创建）
    ├── EventManager（依赖 LogManager）
    ├── TimerManager（依赖 LogManager）
    ├── HttpManager（依赖 LogManager）
    ├── MouseManager（依赖 LogManager）
    ├── ColliderManager（依赖 LogManager）
    ├── ArchiveManager（依赖 LogManager）
    ├── UIManager（FGUI，依赖 LogManager + ResourceManager）
    ├── ResourceManager（依赖 LogManager）
    │      ├── ObjectPoolManager（依赖 ResourceManager + LogManager）
    │      ├── AudioManager（依赖 ResourceManager + LogManager）
    │      ├── SceneManager（依赖 ResourceManager + LogManager）
    │      └── UUIManager（依赖 ObjectPoolManager + ResourceManager）
    └── LocalizationManager（依赖 LogManager + ResourceManager + EventManager）

NetworkManager（依赖 EventManager，内部用 EventManager.DelayMessage 派发网络事件）
```
