# Unity3DTemplate：Unity 2022.3 / URP 14

## 项目入口和版本依据

| 依据 | 路径 / 当前值 |
|---|---|
| Editor | `ProjectSettings/ProjectVersion.txt`：2022.3.62f3 |
| SRP 包 | `Packages/packages-lock.json`：URP / Core / Shader Graph 14.0.12 |
| Graphics / Quality 默认 Pipeline | `Assets/Settings/URP-3D.asset` |
| 默认 Renderer，index 0 | `Assets/Settings/URP-3D-Renderer.asset`，Universal Renderer |
| 项目自定义 Shader | `Assets/GameAssets/Art/Shared/Shaders/` |

当前默认 Pipeline 关闭 Depth Texture 和 Opaque Texture，材质不能假设深度或 `_CameraOpaqueTexture` 已有内容。默认 Renderer 没有 Renderer Feature；运行时 Quality 覆盖和相机选择仍可能改变输入，实际效果必须在目标相机核对。

本地权威 API 位于 `Library/PackageCache/com.unity.render-pipelines.universal@14.0.12/`；包解析后按实际目录查找。不要修改 PackageCache。优先读取 `ShaderLibrary/Core.hlsl`、`ShaderLibrary/Lighting.hlsl`、`Runtime/Passes/` 和 `Shaders/`，用当前版本代码核对签名。

## 现有 Shader 的使用边界

模板没有内置自定义 Shader。新增 Shader 放在 `Assets/GameAssets/Art/Shared/Shaders/`（YooAsset 的 Art 组未收集该目录，需要时先把目录加入 `Assets/Settings/AssetBundleCollectorSetting.asset`）。

以实际资源源码为准。修复效果时先重现问题和检查材质引用。更换 Shader 名称或属性名会影响 `Shader.Find`、材质序列化、`Shader.PropertyToID` 和动画，不要无意改动这些接口。

## 新 Shader 的最小结构

下面仅是 **Universal Renderer 下的普通 Mesh / Quad Unlit** 结构示意，不是 Sprite-Lit、UI 或完整生产模板。基于目标资源添加所需变体、雾、实例化和 XR 支持，再在 Editor 验证。

```shaderlab
Shader "Game/Effects/ExampleUnlit"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
            }
            ENDHLSL
        }
    }
}
```

透明效果要成套处理 Queue、RenderType、Blend、ZWrite 和必要的 Cull；直通 Alpha 与预乘 Alpha 对应不同混合方式。不要直接把 opaque 示例改成返回低 alpha 就认为已实现透明。

Sprite 需要保留 `_MainTex`、顶点颜色、SpriteAtlas、翻转和可能的外置 Alpha 支持。LightMode 根据实际 Renderer 选择：2D Renderer 的光照接入参考包内 `Shaders/2D/Sprite-Lit-Default.shader`，无光照接入参考 `Sprite-Unlit-Default.shader`；Universal Renderer 的 Pass 不能简单套用 `Universal2D`。UI 还需兼容实际 FairyGUI / uGUI 的裁剪、Stencil 和材质管理机制。

## GLSL → HLSL

| GLSL / ShaderToy | Unity HLSL 对应与注意点 |
|---|---|
| `vec2/3/4`、`mat3/4` | `float2/3/4`、`float3x3/float4x4`；低精度按目标平台评估 |
| `mix`、`fract` | `lerp`、`frac` |
| `mod(x,y)` | GLSL 语义为 `x-y*floor(x/y)`；负数时不等同 `fmod` |
| `atan(y,x)` | `atan2(y,x)` |
| `dFdx/dFdy` | `ddx/ddy`，用于片元阶段，注意分支中的导数 |
| `texture` / `textureLod` | 对应 `SAMPLE_TEXTURE2D` / `SAMPLE_TEXTURE2D_LOD` 和 sampler |
| `mat * vec` | 核对布局与构造顺序，再选 `mul(matrix, vector)`；不能全局字符串替换 |
| `iTime` | `_Time.y`，需要游戏暂停 / 自定义时间时由业务显式提供 |
| `iResolution` | 屏幕效果按目标 RT、动态分辨率和 XR 核对尺寸；普通材质使用自身 UV / texel size |
| `iChannel0..3` | 显式 Shader 属性及业务绑定的纹理 |
| `fragCoord` / `gl_FragCoord` | 插值 UV 或 `SV_POSITION`，按实际屏幕空间语义选择 |
| `mainImage(out vec4, vec2)` | Unity 顶点 / 片元入口、语义和返回 `SV_Target` |

`vec3(s)` 常表示分量广播；转换时用合适的标量运算或显式 `float3(s,s,s)`，核对 HLSL 构造器。对含负坐标、矩阵、噪声哈希和 SDF 的公式单独检查等价性。ShaderToy 中显式 gamma / tone mapping 不应未经检查再叠加 Unity 颜色空间和后处理转换。

## 屏幕效果和多阶段计算

优先复用当前 Volume / Renderer Feature。需要自定义 Pass 时按 URP 14 本地实现核对 `Create`、`AddRenderPasses`、`SetupRenderPasses`、`OnCameraSetup`、`Execute` 和资源释放；相机 Target 的获取时机及 RTHandle 生命周期必须与该版本一致。

URP 14 下评估 RTHandle / Blitter，读取颜色时避免同一纹理同时读写，用独立目标或 ping-pong；按效果声明深度 / 法线 / 颜色输入，检查相机堆叠、Scene View、分辨率变化和 XR。纹理、材质和 Feature 的创建 / 释放需配对。GLSL 示例中的 JavaScript framebuffer、`iFrame` 和持久 buffer 不会自动映射到 Unity。

## 验证的证据

- 导入后检查 Shader 编译消息，按实际使用的图形 API 和关键词验证；没有材质触发的变体不一定已编译。
- 用目标材质和对象观察效果，必要时用 Frame Debugger 核对 Pass、RenderQueue、Blend、Stencil 和纹理输入。
- 3D 效果覆盖多光源/主光阴影、法线与深度写入、相机透视/移动缩放、透明排序与实例化（SRP Batcher / GPU Instancing）；若涉及世界内 Sprite/Billboard 同时检查图集边缘；屏幕效果检查相机堆叠、动态尺寸和资源释放。
- 性能用目标设备 GPU 测量。关注过绘制、采样次数、循环、分支、纹理带宽、SRP Batcher 和变体数量，不把浏览器参考的采样预算当设备指标。

现有 Pipeline 的 Shader 属性查询不返回完整编译诊断；工作流 `verify --profile unity` 也不能代替视觉验收。文档修改、源码检查、Shader 导入编译和实际视觉验证需如实区分。
