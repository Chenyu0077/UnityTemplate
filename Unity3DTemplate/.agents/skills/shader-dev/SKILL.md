---
name: shader-dev
description: 为 Unity3DTemplate 的 Unity 2022.3、URP 14 工程编写、排查和优化 ShaderLab/HLSL、Shader Graph、3D 特效及后处理。覆盖描边、受击、溶解、雾、水面、噪声、SDF 和采样；保留 GLSL 数学参考，用户明确要求时也支持独立 WebGL 效果。
license: MIT
metadata:
  version: "1.1"
  category: graphics
---

# Shader 开发（Unity3DTemplate）

## 工程基线

- Unity `2022.3.62f3`，URP / Core / Shader Graph `14.0.12`。以 `ProjectVersion.txt`、包锁和实际 Renderer 为准。
- 当前管线是 3D：Graphics 与 Quality 都指向 `Assets/Settings/URP-3D.asset`，默认 Renderer 为 `Assets/Settings/URP-3D-Renderer.asset`（Universal Renderer，无 Renderer Feature）；Depth 与 Opaque 均关闭，做全屏效果前先确认输入是否可用。
- 模板里没有自定义 Shader 或 Shader Graph 资产（`Assets/GameAssets/Art/Shared/Shaders/` 为空）；新效果从 URP 14 的 Universal Renderer Lit / Unlit / 后处理模板开始，并保留 FairyGUI 与相机 stack 的渲染顺序。
- 维护既有 Shader 时保留材质属性名、透明混合、Stencil、阴影/深度写入和渲染队列语义；迁移到 URP HLSL 或 Shader Graph 的范围由需求决定。

先读[项目集成与 URP 14 规则](reference/unity-urp.md)。默认交付 Unity Shader / 材质或 Shader Graph 变更，沿用目标资源的组织方式。

## 工作流程

1. 找到目标 Shader、材质、渲染组件和业务设置属性的代码，读取 `.meta` 引用及相关场景。确认效果需要 MeshRenderer、SkinnedMeshRenderer、粒子、Sprite/UI 还是全屏后处理。
2. 核对实际 Pipeline / Renderer / 相机；明确世界、对象、UV 或屏幕空间。已有 Shader 优先小范围修改，新 Shader 使用与 Renderer 匹配的 URP 14 Pass。
3. 根据下表加载相关数学参考。`techniques/` 和同名 `reference/` 原始代码多为 ShaderToy GLSL；移植公式时按 [GLSL → HLSL](reference/unity-urp.md#glsl--hlsl) 转换并补齐 Unity 输入，不能直接复制 `mainImage`、`iTime` 或 `iChannel0`。
4. 编辑源码和必要材质配置，保留 `.meta` GUID。材质参数由现有驱动方式设置；涉及多 Renderer 时评估共享材质、实例和 MaterialPropertyBlock 的影响。
5. Unity 导入后检查 Shader 编译消息和对应材质效果。观察光照/阴影、深度与透明排序、相机移动和目标图形 API；仅 C# 编译成功不能证明 Shader 或视觉通过。
6. 报告修改资源、属性或关键词兼容性、实际验证与剩余限制。未连接 Editor 时可完成源码检查，明确列出未完成的编译或视觉验证。

## 按效果选择参考

| 需求 | 参考 |
|---|---|
| 区域雾、溶解、受击变化 | [噪声](techniques/procedural-noise.md)、[域扭曲](techniques/domain-warping.md)、[调色](techniques/color-palette.md) |
| Sprite 描边、遮罩、渐变边缘 | [纹理采样](techniques/texture-sampling.md)、[2D SDF](techniques/sdf-2d.md)、[抗锯齿](techniques/anti-aliasing.md) |
| 水面和流动 UV | [水面](techniques/water-ocean.md)、[极坐标 UV](techniques/polar-uv-manipulation.md) |
| 光照、阴影、AO | [光照](techniques/lighting-model.md)、[阴影](techniques/shadow-techniques.md)、[AO](techniques/ambient-occlusion.md) |
| 全屏效果、多阶段计算 | [后处理](techniques/post-processing.md)、[多 Pass](techniques/multipass-buffer.md)；Unity 接入读项目参考 |
| 程序化图案、Voronoi | [2D 图案](techniques/procedural-2d-pattern.md)、[Voronoi](techniques/voronoi-cellular-noise.md) |
| SDF 建模、体积和光线步进 | [3D SDF](techniques/sdf-3d.md)、[光线步进](techniques/ray-marching.md)、[体积](techniques/volumetric-rendering.md) |
| 其他技术和组合 | [完整技术索引](reference/technique-index.md)，按需要打开对应文件 |

## 工程约束

- URP Shader 使用 `HLSLPROGRAM`、URP `Core.hlsl`、明确的 Pass / LightMode。材质常量放 `UnityPerMaterial`，纹理和采样器独立声明；多 Pass 保持常量布局一致。
- 坐标变换使用 URP helper；深度使用当前平台的线性化 / 重建函数。先确认深度、Opaque Texture 和后处理输入真实可用。
- SpriteAtlas 中邻域采样可能越过子图边界；不能仅用整个纹理的 `saturate(uv)` 解决。沿用当前 Sprite 的 UV、颜色、翻转和透明度语义。
- 本工程使用 URP 14；RendererFeature 接入参考本地包的 `ScriptableRenderPass`、RTHandle 和 Blitter 实现。Unity 6 的 `RecordRenderGraph` 示例不适用于当前版本。
- Shader Graph 修改沿用项目现有 Graph / Sub Graph 和目标；不凭空手拼其他版本的序列化文件。Custom Function 使用对应精度和当前版本端口约定。
- 用测量决定采样数、循环上限和精度，关注透明重叠、变体和移动端带宽。GLSL 参考的固定循环预算不是工程性能验收标准。

## 验证入口

Editor 查询、导入和测试沿用 `.opencode/skills/unity-cli/SKILL.md` 中的本工程工作流：

```powershell
python .opencode/scripts/workflow.py doctor
python .opencode/scripts/workflow.py unity list
python .opencode/scripts/workflow.py verify --profile unity
```

实时发现 `list_shaders`、`get_shader_properties`、材质和 Console 查询的实际参数。Shader 属性查询只验证声明；`verify --profile unity` 执行 C# 编译和默认冒烟测试，不能替代 Shader 编译消息、材质显示和 Frame Debugger。读懂具体命令后再执行导入或材质写入，遵循现有授权流程。

仅当用户要求浏览器 / ShaderToy / 独立 HTML 时使用 WebGL 输出；此时可以采用原 GLSL 参考并单独验证 WebGL2。普通工程特效使用当前 Unity 资源路径和渲染接口。
