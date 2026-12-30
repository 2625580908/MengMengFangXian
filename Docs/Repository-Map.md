# 工程地图与阅读路径

## 当前入口与数据流

```mermaid
flowchart LR
    S[START 菜单] --> L[Level_4 森林水庭]
    L --> C[LevelContext]
    C --> D[LevelDefinition]
    D --> R[CombatRules]
    D --> W[WaveSchedule]
    D --> T[LevelDeployment]
    D --> P[LevelPresentation]
    T --> TD[各塔 TowerDefinition]
    T --> M[机关 MechanismDefinition]
    W --> E[EnemyDefinition / Variant]
    L --> G[TabletopRouteGraph / 道路与接口]
    G --> F[EnemyPathFollower]
    TD --> A[攻击脚本与 Chapter1Combat]
```

| 范围 | 位置 | 修改注意 |
| --- | --- | --- |
| 菜单与现有构建场景 | [START](../Assets/_Game/Scenes/START.unity)、[EditorBuildSettings](../ProjectSettings/EditorBuildSettings.asset) | 新场景进入构建列表与出现在菜单是两件事。 |
| 当前可玩关卡 | [PlayableLevels](../Assets/_Game/Scenes/PlayableLevels/) | 第一章菜单依次开放 `Chapter1_1`、`Level_4`、`Chapter1_3`、`Chapter1_4`；旧 `Chapter1_2`、`Chapter1_5` 保留供独立测试。 |
| 云桥水庭（菜单第一章） | [Levels/Chapter2](../Assets/_Game/Levels/Chapter2/) | 独立保存 `Chapter2_1` 至 `Chapter2_4`、各机关状态的导航和选关预览；[布局交接](Levels/Chapter2/Layout.md)。 |
| 已运行原型 | [Level_4](../Assets/_Game/Scenes/PlayableLevels/Level_4.unity) | 新关卡复制到独立目录；不要覆写这个场景或重建其GUID。 |
| 当前易版战斗数据 | [Level4OriginalBalance](../Assets/_Game/Data/Level4OriginalBalance) | 原型专用；layout阶段不得改它来给新关复用数值。 |
| 数据结构和选择 | [Data](../Assets/_Game/Scripts/Data)、[Runtime](../Assets/_Game/Scripts/Runtime) | 阅读LevelDefinition、LevelDeployment、WaveSchedule、ResolvedLevelConfig、ResolvedTower和LevelContext的真实绑定链。 |
| 敌人、状态与出怪 | [Enemy](../Assets/_Game/Scripts/Enemy)、[Pool](../Assets/_Game/Scripts/Pool)、[Chapter1Combat](../Assets/_Game/Scripts/Runtime/Chapter1Combat.cs) | HP/移动/状态、对象池与清波判定相互关联。 |
| 塔攻击 | [Turret](../Assets/_Game/Scripts/Turret) | 单体、范围抛射、滚蛋与光束节奏不同；配置字段是否被读取需要沿调用链确认。 |
| 道路、机关、棋盘与命中几何 | [Tabletop](../Assets/_Game/Scripts/Tabletop) | 路线是逻辑图与空间几何共同作用，不能只画看似接上的路。 |
| 原型专用玩法和UI | [Level4Demo](../Assets/_Game/Scripts/Level4Demo) | Level4DemoProfile存在场景名约束，新level ID也有节奏差异；详见关卡手册。 |
| 头部/手势到UI与机关 | [VRPointerInput](../Assets/_Game/Scripts/VR/VRPointerInput.cs)、[DemoWorldUI](../Assets/_Game/Scripts/Tabletop/DemoWorldUI.cs) | 等有效头姿态后放置；菜单按双眼公共可视范围适配，固定在世界中。 |
| 原型数据生成与校验 | [OriginalLevel4Data](../Assets/_Game/Editor/Level4OriginalBalance/OriginalLevel4Data.cs) | Build会重写该原型数据，不是新关卡模板。VerifyEasyBalance为现行基线检查。 |
| Editor真实玩法回归 | [OriginalLevel4Verification](../Assets/_Game/Editor/Level4OriginalBalance/OriginalLevel4Verification.cs) | 明确执行RunEasyBalanceActive；通过原UI操作与合法金币升级。 |
| Rokid配置、校验与构建 | [RokidProjectSetup](../Assets/_Game/Editor/XR/RokidProjectSetup.cs) | 使用固定包，输出到Builds/Rokid；不依赖本机父目录或MCP。 |
| 新layout约定 | `Assets/_Game/Levels/<LevelKey>/`、`Docs/Levels/<LevelKey>/` | 尚未创建新关卡；由各负责者按模板独占制作。 |

## 资源与历史内容

`Assets/_Game/Art`、`Audio`等保存原型可引用资源；`Assets/_Development`、旧Level4Demo/Strategy配置、旧章节生成器是保留的制作资料或先前版本。它们有价值，但不能仅凭名字里的“Demo/Original/最新”判断哪套被场景真正引用。先查GUID和LevelContext，再决定修改对象。

已有章节场景和旧模型继续保存是为了完整引用和历史复查，不表示应该在新layout阶段清理它们。`.meta`同样属于源码。新建独立资产应生成新GUID，复制模板后应保留已引用共享资源的GUID。

当前入口文档已覆盖接手必需信息；不需要任何旧机器上的`Game Assets`、`SetupEvidence`或私人聊天。历史生成器若读取这些目录，不是当前推荐流程。

## 从需求到文件

- 玩法/属性疑问：先读[战斗参考](Combat-Reference.md)，再查对应Runtime与塔/敌人脚本。
- 只搭新关：先填写[Layout模板](Templates/Level-Layout-Brief.md)，在独立目录修改空间结构；不先重调现有塔和敌人。
- layout确认后的配置：以独立LevelDefinition/Deployment/Waves接线，再做模型与敌人数量；不要复制原型ID绕过演示逻辑。
- 设备启动问题：先按[Rokid配置](Rokid-Setup.md)核包和原生桥，再读应用日志；不要通过改战斗源码或升级全部依赖碰运气。

完整制作阶段与验收边界见[关卡制作流程](Level-Authoring.md)。
