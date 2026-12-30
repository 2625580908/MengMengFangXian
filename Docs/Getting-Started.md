# 从克隆到接手开发

本仓库本身就是 Unity 工程根目录：`Assets/`、`Packages/`、`ProjectSettings/` 与本文件所在的 `Docs/` 同级。不要另建一个空 Unity 工程再导入这些文件，也不要把旧的外部制作目录作为工程根。

当前可复用原型是 `Assets/_Game/Scenes/PlayableLevels/Level_4.unity` 的森林水庭，从 `Assets/_Game/Scenes/START.unity` 菜单的第二章 2-2 进入。其战斗数据是 `Assets/_Game/Data/Level4OriginalBalance/` 的容易版。其它已启用章节场景是既有实现，不代表已经通过相同的关卡设计或 Rokid 体验验收。

## 1. 先建立共同上下文

新同伴和 Agent 按以下顺序阅读，再开始修改：

1. [仓库说明](../README.md)与[Agent 规则](../AGENTS.md)：当前目标、修改边界和交付约定。
2. [玩法流程](Gameplay.md)与[战斗关系参考](Combat-Reference.md)：塔、敌人、元素、组合、机关和经济的当前实现。
3. [关卡制作流程](Level-Authoring.md)：先交 layout，评审确认后再细化模型和敌人数量。
4. [Rokid 环境和验证](Rokid-Setup.md)：当前已验证版本、构建与硬件检查。

历史策划稿、旧验收报告和早期生成器不是新的实施授权。新 layout 先使用独立场景与独立数据，不覆盖森林水庭原型，也不为了让新地图更容易而修改共享战斗规则。

## 2. 拉取源码和大文件

用 Git 克隆团队提供的仓库地址。进入克隆后的工程根目录执行：

```bash
git lfs install
git lfs pull
git status --short
python3 Tools/Handoff/verify_checkout.py
```

Python 仅用于交接前检；运行 Unity 游戏本身不依赖 Python。Git LFS 必须安装并完成拉取，不能把百余字节的 LFS 指针当作 FBX、图片、音频或 SDK 归档。首次拉取时需要获得该私有仓库及其 LFS 内容的访问权限。

前检用于发现缺失文件或依赖问题，不等于 Unity 编译或设备测试已经通过。若前检失败，先按结果补齐文件；不要删除 `.meta`、重建 GUID、升级所有包或关闭验证规则来消除报错。

## 3. 安装固定工具链

| 项目 | 本原型版本／要求 |
| --- | --- |
| Unity Editor | **6000.6.0f1**，以 [ProjectVersion.txt](../ProjectSettings/ProjectVersion.txt) 为准 |
| Android 支持 | 通过 Unity Hub 安装该 Editor 对应的 Android Build Support、SDK/NDK Tools、OpenJDK |
| Rokid OpenXR | **3.0.3**，由仓库内 `ThirdParty/Rokid/com.rokid.openxr-3.0.3.tgz` 提供 |
| Unity OpenXR / XR Hands | 1.18.0 / 1.9.0 |
| XRI / Input System | 3.6.0 / 1.20.0 |
| AR Foundation | 6.6.2 |
| Android 构建 | IL2CPP、ARM64、最低 API 29、目标 API 34、GLES3 |

完成 Unity 的正常授权后，在 Unity Hub 中“添加已有工程”，选择仓库根目录。不要接受自动升级 Editor 或批量升级 SDK 的建议。Unity CLI、PICO CLI、MCP 工具都不是伙伴运行或制作 layout 的前置条件；Unity Hub 与 Editor 足以完成基本操作。

## 4. 恢复依赖并等待首次导入

以 Android 为目标打开工程，等待 Package Manager、资源导入与脚本编译结束。首次导入和 Android 原生构建会产生数 GB 至十余 GB 的可重建缓存；开始前检查磁盘空间，预留能覆盖导入与构建峰值的余量。

- `Packages/` 内的 PICO XR、SpatialAdapter、gltf 与 USD 是版本固定的嵌入包，必须保留完整内容和 `.meta`。
- Rokid 3.0.3 使用工程相对路径的本地归档；不要替换成“最新版本”。
- 其余 Unity 官方 registry 依赖仍需联网下载，或使用已经存在的包缓存。本仓库不能被理解为完全离线的 Unity 安装包。
- PICO MCP Extensions 已从默认依赖中移除。它只是可选 Editor 自动化能力，运行原型不需要同伴配置 GitHub SSH 或安装这套工具。

PICO 包在此仍提供既有工程的编译类型与资源。Rokid 配置会关闭它们的原生运行入口和 Android 插件，不能直接删包来“清理 PICO”，也不要重新从 moving `main` 拉包覆盖嵌入版本。

## 5. 验证现有原型，再创建分支内容

先打开 START，确认控制台没有阻断性编译错误；用已有编辑器输入检查菜单与关卡入口。编辑器测试不验证眼镜的头部追踪或手势。

以下是可显式调用的检查入口，定义见[原型数据检查](../Assets/_Game/Editor/Level4OriginalBalance/OriginalLevel4Data.cs)与[Rokid 工具](../Assets/_Game/Editor/XR/RokidProjectSetup.cs)：

| 入口 | 用途与结果 |
| --- | --- |
| `OriginalLevel4Data.VerifyEasyBalance` | 校验森林水庭的真实解析数值、五塔升级档、8 波／67 敌；不生成资产 |
| `DemoWorldUI.VerifyStereoMenuGeometry` | 用已采集镜片投影检查菜单适配几何 |
| `CuteDefense.EditorXR.RokidProjectSetup.Configure` | 显式应用 Rokid 配置；可能触发脚本重载，且会保存 START 的 XR 设置 |
| `CuteDefense.EditorXR.RokidProjectSetup.Verify` | 检查 Android、XR Feature、手势绑定、原生排除配置；输出 `Builds/Rokid/configuration.json` |
| `OriginalLevel4Verification.RunEasyBalanceActive` | 实际 Editor Play，走真实 UI、机关和自赚金币升级流程；输出 `Reports/Level4Easy/` |

不要把 `OriginalLevel4Data.Build`、旧关卡生成器或旧 comparison 工具作为“首次打开修复按钮”。它们会重写已有内容。新关卡应按[关卡制作流程](Level-Authoring.md)在自己的范围内制作。

## 6. 可选命令行验证

以下命令在工程根目录运行。`CUTE_DEFENSE_UNITY_EDITOR` 由每位开发者设置为自己安装的 Unity 可执行文件；它不是仓库内脚本或团队共享的机器路径。Windows 可在 PowerShell 用 `& $UnityEditor` 调用对应的 Editor 可执行文件，并传递相同参数。

```bash
mkdir -p Logs
"$CUTE_DEFENSE_UNITY_EDITOR" -batchmode -nographics -quit -projectPath . -buildTarget Android \
  -executeMethod OriginalLevel4Data.VerifyEasyBalance -logFile Logs/check-data.log

"$CUTE_DEFENSE_UNITY_EDITOR" -batchmode -nographics -quit -projectPath . -buildTarget Android \
  -executeMethod CuteDefense.EditorXR.RokidProjectSetup.Verify -logFile Logs/check-rokid.log
```

真实 Play 检查会自行控制 Play Mode 与 Editor 退出，因此不传 `-quit`；需要可用的编辑器图形环境，不使用 `-nographics`：

```bash
"$CUTE_DEFENSE_UNITY_EDITOR" -batchmode -projectPath . -buildTarget Android \
  -executeMethod OriginalLevel4Verification.RunEasyBalanceActive -logFile Logs/check-play.log
```

这些命令不依赖额外安装 Unity CLI。若已有 Unity CLI，可使用 `unity run . --` 转发相同 Editor 参数。不要在同一工程已被另一个 Editor 打开时再运行第二个批处理进程。

## 7. 输出、缓存与交付

`Library/`、`Temp/`、`Logs/`、`Builds/`、`Reports/` 和 `UserSettings/` 是本机生成目录，按 Git 忽略规则处理。需要清理时先退出该工程的 Unity 与构建进程；清理 Library 后会重新下载／导入缓存，不能因此删除 `Packages/` 或 SDK 原始归档。

提交新 layout 时附上场景路径、独立数据路径、正俯视／侧视／轴测截图、路线与机关说明及所执行检查，使用[交接模板](Templates/Level-Layout-Brief.md)。模型细化、敌人数量与最终难度在 layout 确认后继续，不在白盒阶段宣称已经完成。
