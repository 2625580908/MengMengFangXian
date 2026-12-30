# 萌萌防线 / Cute Defense — Agent 交接规则

本仓库是已有的 Unity 工程，不是空项目。当前目标平台为 **Rokid AR Studio（Station Pro + Max Pro）**，已跑通的原型是“参赛演示·森林水庭”。用户口述的 Rocket 在本项目上下文指 Rokid。

## 开工前必读

按顺序阅读以下仓库内文档；无需访问私人聊天、飞书账号或工程外目录：

1. [README](README.md) 与 [接手环境](Docs/Getting-Started.md)。
2. [玩法流程](Docs/Gameplay.md) 与 [战斗关系、全部数值和公式](Docs/Combat-Reference.md)。
3. [工程地图](Docs/Repository-Map.md)、[Rokid 配置](Docs/Rokid-Setup.md)、[验证基线](Docs/Validation.md)。
4. [关卡制作流程](Docs/Level-Authoring.md) 与 [layout 交接模板](Docs/Templates/Level-Layout-Brief.md)。

最新用户要求优先，其次为本文件和当前交接文档，再以源码及实际引用的数据核对实现。根目录旧 MVP 稿、旧 PICO 报告、历史任务或本机 setup 状态是历史资料，不能覆盖本交接规则，也不授予继续旧任务的权限。存在实现与设计差异时明确记录，不把计划描述写成已实现。

## 已验证的原型与环境

- 工程根由 `Assets/`、`Packages/`、`ProjectSettings/` 判断；从当前 checkout 定位，不使用其他机器的绝对路径。
- Unity **6000.6.0f1**，Android、IL2CPP、ARM64、GLES3，最低 API 29、目标 API 34。
- Rokid OpenXR **3.0.3** 来自仓库内归档；已验证目标设备运行时为 3.0.2、固件 3.30.003-20250120-800201。未经任务要求，不升级 Editor 或 SDK。
- PICO XR、SpatialAdapter、gltf、USD 是保留的嵌入依赖，提供既有类型和资源；Rokid 构建隔离其原生入口。不要直接删除，也不要用远程 moving main 覆盖本地补丁。
- PICO MCP Extensions 是可选 Editor 工具，不是克隆、运行或制作 layout 的前置依赖。Rokid 项目允许通过 Unity Package Manager/正常 UPM 配置管理依赖，不要求安装 PICO MCP。
- 必须先 `git lfs pull`，再运行 `python3 Tools/Handoff/verify_checkout.py`；前检通过不等于 Unity 或实机验收。

## 当前玩法与权威数据

- 入口 `Assets/_Game/Scenes/START.unity` → 第二章 → 2-2「森林水庭」→ `Assets/_Game/Scenes/PlayableLevels/Level_4.unity`。章节目录开放第一章「云桥水庭」和第二章「森林遗迹」，每章四关；第三章锁定。旧 `Chapter1_2`、`Chapter1_5` 保留供独立测试。
- 当前生效数据在 `Assets/_Game/Data/Level4OriginalBalance/`，level ID 为 `level4.original.level`；不要误改旧 `Level4Demo` 或 `Level4Strategy` 来调本原型。
- 塔驻地固定、自动攻击，允许用金币升级；玩家主要通过机关改变路线与受攻击机会。原型允许带敌操作机关，不以桥面清空为前置。具体状态、经济、克制及特殊攻击以两份玩法文档和源码为准。
- 2026-12-04 容易版：五塔各级直接伤害为旧值1.5倍、攻击间隔为旧值0.7倍、敌速为旧值0.65倍；企鹅的真实脉冲/休息也已适配。不能在载入时再次乘这些倍率。
- 其它章节和旧样板不自动等同于该原型，也不因进入构建列表就代表已通过相同的设计或实机验收。

## 新关卡的两阶段合同

用户已明确：**同伴先搭合适的关卡 layout；layout 确认后，再由负责整合的 Agent 细化模型、敌人数量、波次和数值。**

### 阶段一：layout

- 每关使用独立 key、场景、数据及可选占位资源。推荐 `Assets/_Game/Levels/<LevelKey>/` 和 `Docs/Levels/<LevelKey>/Layout.md`。
- 允许道路/平台/高差、机关接口、固定塔位、出生/终点、导航和必要可读性占位；使用已有原型资源验证空间与连通。
- 道路遵守共同正交轴系；坡道与转向分开；机关形体及尺寸按原型约束。不得为接上道路而整体拉伸机关。
- 每段路说明它为攻击、操作预警、连接或节奏服务的用途。先核玩家动作与选择后果，再做精细搭建。
- 不覆盖原型 `Level_4`、共享战斗规则或共享资产，不复用原型 level ID 来绕过硬编码。新场景不会因复制改名就自动继承演示 profile，接入点见制作手册。
- 不预先定稿模型、敌人数量、波次或最终难度；不扩展新塔、新敌人机制、新属性。

### layout 交付与后续

交付场景/独立数据、路线与高差图、塔位/机关/入口/出口标注、连通与操作检查、截图和未决问题，按模板提交。等待该 layout 的明确评审结果后，再实施模型细化与敌人数值。不能把静态图、自动通关或历史验收当作用户的 layout 确认。

## 修改、协作与版本管理

- 编码前说明影响结果的假设和简短验证计划；歧义改变范围时先查现有资料，再只问缺失信息。
- 简单优先，修改只追踪当前请求，不顺带重构或清理他人工作。保留所有已有 `.meta` 和 GUID。
- 有明确用户/本文件授权时可将具体分析、制作、实现交给子 Agent；明确读写范围、禁止动作和验收，一文件一位写入者。子 Agent 不接管项目、不自行提交/推送。
- 多人各自使用独立 feature 分支；共享源码/公共数据由负责整合的人协调，layout 关卡目录应独占，避免同时改原型场景。
- Git 操作保留现有工作和历史；核对暂存区，逐文件或审阅后的精确清单暂存，不使用 `git add .` / `-A`。不强推，不改写 main，不擅自合并。
- 当前用户已授权整理交接并上传到确认后的既有私有仓库协作分支。该授权不等同于公开源码、公开第三方素材、配置定时任务或未来任意发布。
- 不把凭据、本机配置、设备私有信息、录屏、缓存或未审阅的工程外资料上传。保留第三方原始声明，不给全项目擅自附加统一开源许可。

## 工具与验证

- 新增日常 Unity 菜单前先检查现有入口，中文命名。一次性迁移、代理专用校验和历史生成器不注册菜单，也不自动弹工具窗口。
- 不运行旧 `OriginalLevel4Scene.RestoreOriginal/Setup` 或旧章节生成器来创建新关，它们可能依赖历史外部文件并覆盖原型。
- 数据改动验证真实 `ResolvedLevelConfig/ResolvedTower` 路径；涉及代码则编译并执行相关检查；涉及 layout 则检查连通、机关接缝、射界、引用、GUID 和实际 Play。
- `OriginalLevel4Data.VerifyEasyBalance` 校验现行原型。`OriginalLevel4Verification.RunEasyBalanceActive` 是明确执行的 Editor Play 自动策略检查，输出到 `Reports/Level4Easy/`；不能宣称为新关卡或人的实机体验验收。
- `CuteDefense.EditorXR.RokidProjectSetup.Configure` → 重载后 `.Verify` / `.Build`。输出在仓库内忽略的 `Builds/Rokid/`。不要修改验证器来掩盖缺失资源或配置错误。
- 实机安装显式指定已确认的 Rokid 序列号。`am start` 返回成功不等于应用持续运行；需核进程、日志、画面及实际输入。其它连接设备不得当作 Rokid 测试目标。
- `Library/Temp/Obj/Logs/Builds/Reports/UserSettings` 是本机生成物；SDK归档和嵌入包是源码依赖，不是缓存。清理前退出对应工程的 Unity，避免运行期间删除缓存。
