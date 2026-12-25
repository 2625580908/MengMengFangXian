# 第三方来源与本地补丁

本文件用于交接时识别依赖来源，不为整个项目授予统一开源许可。第三方SDK、模型、纹理、音频、字体、插件的原始声明继续各自保留；没有找到统一声明的内容不因此变为本项目自有开源资产。

| 内容 | 来源/版本 | 仓库内保存方式 |
| --- | --- | --- |
| Rokid Unity OpenXR | 官方registry `https://npm.rokid.com/`，3.0.3 | `ThirdParty/Rokid/com.rokid.openxr-3.0.3.tgz` 原始归档，经LFS保存。SHA-256见前检脚本；原包内声明保留。 |
| PICO XR | PICO Unity SDK，6.1.1 | `Packages/com.bytedance.pico.xr/` 完整嵌入包及原始LICENSE。 |
| PICO SpatialAdapter | PICO Unity SDK，6.1.0 | `Packages/com.bytedance.pico.spatialadapter/` 完整嵌入包及原始LICENSE。 |
| gltf exporter | `Pico-Developer/gltf-exporter` 的工程现存嵌入版本，1.142.0 | `Packages/com.plattar.unitygltf/`，保留包内原始来源与声明。 |
| Unity USD | `Packages/com.unity.formats.usd/` 现存版本 | 完整嵌入包及Apache-2.0声明保留，版本以该package.json为准。 |
| Unity组件 | Unity官方registry固定版本 | `Packages/manifest.json`与lock；依相应包声明使用。 |
| 美术/音频/字体/工具插件 | 原工程随附资源，包括Minimalist等 | 保留原文件、`.meta`与随附说明；新关卡优先引用，避免丢失来源。 |

## 必须保留的兼容处理

- `PXR_Loader.cs`中 `RuntimeLoadPicoPlugin` 的Android编译条件含 `!USE_ROKID_OPENXR`。这是一处项目本地修改，阻止Rokid设备在开场前调用PICO原生桥；不是官方SDK更新。
- 项目自己的Rokid构建器关闭PICO/SpatialAdapter运行模式，并在构建阶段排除PICO Android原生/Java负载；保留编译所需托管类型。
- 项目构建器为生成的Gradle工程补入Gson 2.10.1，不修改供应商AAR/托管二进制。
- Rokid官方3.0.3归档没有手工改写。4.0.2在当前3.0.2运行时中初始化会查询不支持的接口，不能用新版本覆盖已经验证的3.0.3。

原始仓库分支、协作仓库和私有交接资料保留各自来源；不要把这份清单理解为对第三方内容再许可或公开发布的声明。
