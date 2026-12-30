# 新关卡制作与交接

本手册面向接手本仓库的关卡制作同伴及其 Agent。当前可参考的 Rokid 原型为 **“参赛演示·森林水庭”**：[`Level_4.unity`](../Assets/_Game/Scenes/PlayableLevels/Level_4.unity)。新关卡首先交付 **layout**；用户确认布局后，再由主 Agent 基于该布局细化正式模型、敌人类型与数量、波次、金币和难度。布局制作不等于完成内容平衡。

先阅读根目录 [AGENTS.md](../AGENTS.md)、[玩法说明](Gameplay.md)、[战斗关系参考](Combat-Reference.md)。旧文档中的“塔不可升级”“必须清空桥面才能操作”“只许做某个旧首关”“SDK 尚未接入”是历史阶段记录，不能覆盖当前用户要求和现行原型。不要因为历史文件名带 `MVP`、`Original` 或 `Latest` 就自行认定其为当前制作合同。

## 1. 本轮工作边界

| 阶段 | 负责内容 | 交付与进入下一阶段的条件 |
| --- | --- | --- |
| Layout 制作 | 玩家观察与机关选择、路线拓扑、建筑体块、高差、机关接口、固定塔位及射界、出生与终点、操作可达性 | 独立关卡灰盒、三视图、路线和机关状态表、实际行走/操作证据、问题清单；用户确认布局 |
| 布局确认后深化 | 正式模型及材质、特效和声音、敌人配置与数量、波次和经济、难度 | 以已确认 layout 为基础，由主 Agent 统筹；变更布局需重新说明原因 |
| Rokid 验收 | 双目可读性、世界定位、手势/射线、机关与塔 UI、重开/返回、稳定性和性能 | 编辑器检查、Android 构建、设备实测分别留证；不可互相替代 |

Layout 阶段可以用现有模型和简单几何占位，借用已有敌人进行连通性探针。探针的数量、HP、速度和波次只用于验证，不应标成最终关卡设计，也不复制容易版数值后宣称完成平衡。

玩家主要通过机关改变路线与受攻击机会；动物塔由关卡固定驻地、自动攻击，当前原型允许花金币升级。不要自行加入自由放塔、搬塔、出售整座塔、爬墙、重力切换或视觉错觉连路等新玩法。

## 2. 保护原型，独立创建新内容

每个新关卡使用稳定且唯一的 `<LevelKey>`，例如 `ForestCourt02`。建议分支为 `level/<level-key>-layout`，并在任务描述中写清唯一文件所有者。多名 Agent 不同时写同一场景、部署资产或共享定义。

建议目录如下；它是新关卡的制作约定，不代表仓库已存在这些关卡：

```text
Assets/_Game/Levels/<LevelKey>/
  Scenes/<LevelKey>_Layout.unity
  Data/                    # 本关独立入口、部署及临时探针配置
  Art/                     # 本关新增灰盒、局部 prefab 或派生资产
  Editor/                  # 必要的显式构建/验证入口；不自动执行
Docs/Levels/<LevelKey>/
  Layout.md
  Images/
```

从原型借用共享材质、模型或 prefab 时保留引用；不要改源资源来适配自己的布局。需要独立变化的资源在本关目录创建副本。`Level_4.unity`、`Level4OriginalBalance` 数据、`START.unity`、XR 设置、SDK、共享塔/敌人定义、公共战斗代码和已有构建场景列表，均不属于单个 layout 任务的默认写入范围。

复制资产必须由 Unity 的 Duplicate/Save As 等资产机制生成新 `.meta` 和 GUID；保留已有资源与其 `.meta` 成对完整。不要将旧场景 `.meta` 复制给新场景，不要手工批量替换 GUID。移动既有资产会影响其他分支和引用，应另行说明与评审。

稳定数据 ID 与 GUID 不同：新关使用自己的 `LevelDefinition.id`、资产 ID 和波次 ID，例如 `forest02.level`、`forest02.wave.01`。部署中的 `slotId`、`instanceId`、`spawnPointId` 必须与本场景组件对应。不要为了通过旧工具校验而复用 `level4.original.level` 或把新场景也命名为 `Level_4`。

## 3. 先理解当前原型的真实组成

森林水庭当前不是一套可以任意改名即运行的通用关卡模板：

| 原型入口 | 当前真实含义 | 新关卡应怎样使用 |
| --- | --- | --- |
| `Scenes/PlayableLevels/Level_4.unity` | `TabletopRoot`，17 条显式道路，5 个固定塔位，3 个机关，1 个出兵器 | 作为实现与空间语言参考；布局应重新设计，不机械复制路线 |
| [`Data/Level4OriginalBalance/Level.asset`](../Assets/_Game/Data/Level4OriginalBalance/Level.asset) | 当前森林水庭生效的数据入口；场景的 `LevelContext.definition` 引用它 | 新关创建独立入口与部署，保留原型数据 |
| [`Level4DemoProfile`](../Assets/_Game/Scripts/Level4Demo/Level4DemoProfile.cs) | `Awake` 仅在场景名为 `Level_4` 时启用演示规则 | 改名后的场景不会自动获得这套规则；由主 Agent 显式处理集成 |
| [`TabletopRouteGraph`](../Assets/_Game/Scripts/Tabletop/TabletopRouteGraph.cs) | 道路数组、连接及机关条件；森林水庭 `chapterOneRules=false`、`compactChoiceSample=false` | 不要混用章节 M1/M5 状态机与演示行为 |
| [`TabletopMechanism`](../Assets/_Game/Scripts/Tabletop/TabletopMechanism.cs) | `id=0` 下层平移、`id=1` 中层平移、`id=2` 上层旋转，类型为 Legacy | `id` 是图/事件中的实例整数，不等于设计文档的 M1/M2 型号 |
| `Deployment.asset` | `slot.exit` 电耳兔、`slot.middle` 鳄鱼、`slot.octopus` 章鱼、`slot.chicken` 小鸡、`slot.penguins` 双企鹅 | 新关可有不同塔位安排，但必须在独立部署与场景中成对绑定 |
| [`SpawnPointBinding`](../Assets/_Game/Scripts/Runtime/SpawnPointBinding.cs) | 原型 `spawn.entry → roadIndex=0` | 新出生点必须指向新图有效入口；多出生点通过波次分组 ID 接入 |

`LevelContext.ApplyScene` 会用 `LevelDefinition.enemySpeedScale` 覆盖 `TabletopLevel` 场景中旧的速度值；只改场景 Inspector 上旧字段可能不生效。机关动作时长/冷却也由部署引用的定义写回组件。

原型当前容易版是关卡专属校准：塔直接伤害 ×1.5、攻击间隔 ×0.7、敌速 ×0.65，保留 HP、8 波 67 敌与原布局。它可用作试玩参考，不是新关卡固定敌人数、路长或难度目标。

### 必须先处理的集成边界

- [`Level4DemoProfile`](../Assets/_Game/Scripts/Level4Demo/Level4DemoProfile.cs) 当前按场景名启用；[`Level4DemoMenuEntry`](../Assets/_Game/Scripts/Level4Demo/Level4DemoMenuEntry.cs) 按固定名称加载 `Level_4`。
- [`Chapter1Progress`](../Assets/_Game/Scripts/Chapter1/Chapter1Progress.cs) 使用 `Chapter1_` 命名与既有章节进度。新 layout 不应擅自占用这些关卡入口或解锁存档。
- [`TurretLazer.TickChapterBeam`](../Assets/_Game/Scripts/Turret/TurretLazer.cs) 的容易版节奏读取目前对 `level4.original.level` 特定生效。新 ID 的企鹅行为需要主 Agent核对，不能认为复制资产一定继承相同节奏。
- 新关接菜单、构建列表、演示 profile 和关卡专属行为，应作为独立集成任务审查；layout 作者先在交接单中列出，不自行改写所有关卡的运行规则。

## 4. 玩法先行，再做空间

每张 layout 先写清一个主要玩家问题：看见什么来敌、为什么要切换哪个机关、两种选择分别创造什么火力机会、何时需要决策。不能只有“更长的路”或“更多的拐角”。

为每段道路标明用途：攻击窗口、必要预警、机关接驳、分流/汇合或节奏间隔。删短某段不损失这些作用时优先压缩，避免少量有效塔位支撑大片无功能长路。固定塔位需要可读的覆盖区和明确盲区；高差、柱子与墙不能遮住玩家必须观察的机关、敌人或目标。

保持原型的模型、材质和立体建筑语言；每个新关的道路拓扑、建筑构型、塔位组合、机关选择及层间连接独立设计。“同一布局换塔”“原道路整体拉长”不足以证明新关的策略差异。

## 5. 坐标、道路与建筑硬约束

依据 [地图结构规则](../MVP-MAP-STRUCTURE-RULES.md)，新关使用同一关卡局部坐标系：X/Z 为正交平面，Y 为竖向。整张棋盘可整体转向展示，不能每段道路另选轴系。

- 道路平面沿局部 X 或 Z，转向为 90°；分流、汇合、桥端和出生/终点同样检查。坡道可以升降，但平面投影仍沿单轴，转向放在水平平台上。
- 轴向检查针对敌人实际行走的中心线，不只看可见路面。不能用 NavMesh 斜切拐角或把道路几何与导航分别旋转来规避限制。
- 道路附着在台基、台顶、桥面、回廊等建筑表面，交代厚度、端头、岸口、支承或合理悬挑。高差需要侧视图证明，不以单张漂亮透视图代替结构说明。
- 三维连通必须真实成立，从不同视角看都能接上；不采用固定镜头才成立的视觉错觉、不跨空隙跳接、不引入反重力爬墙。
- 使用 `TabletopLevel.UnitScale` 区分局部长度与世界米；不要直接把原型 `TabletopRoot` 的显示缩放当作机关资产尺寸。已有整盘缩放交互不授权改变某个机关的宽度或截面。

### 显式路线图的制作要求

当前 [`TabletopRouteGraph.Road`](../Assets/_Game/Scripts/Tabletop/TabletopRouteGraph.cs) 的关键字段：

| 字段 | 作者必须说明的关系 |
| --- | --- |
| `points[]` / `Point.frame` / `Point.local` | 每个点在哪个稳定或移动坐标框架中；世界位置由 `frame.TransformPoint(local)` 得到 |
| `next[]` | 显式有向后继索引；视觉接近不会自动连接。原型传统分支会在当前可达的候选中选择剩余距离较短的路线 |
| `mechanism` | 这段路是否位于正在运动的机关上；动作期间该路不可用 |
| `condition` + `alternate`、`condition2` + `alternate2` | 哪些稳定机关状态才开放该道路，必须逐状态列出 |
| `lane` | 章节交通规则中的物理车道分组；不是可以随意绕过碰撞的装饰标签 |
| `portal`、`reverseMechanism`、`bypass`、`admissionMechanism` | 具有既有特殊语义，不能因看见字段就随意启用；layout 首轮默认不新增传送、反向或自动第三路 |

移动桥上的点应跟随机关的活动 frame，固定两岸及出口点应使用固定 frame。把固定岸点挂在旋转桥下，会让整岸一起转；把活动路点留在固定 frame，会造成桥已经转走、敌人还走旧路。

路线交付要检查：所有索引有效、每个出生点有出口、每个稳定态按设计可达终点、动作中不产生意外临时连通、不出现有向循环/回头重叠、入口排队与汇合有足够体积净空。原型有专门修正过的西侧平移入口，不能机械复活旧的“走过入口再掉头”路径。

新路线优先使用连续且非零的行走段，出生道路首段必须非零。原型内部存在零长度接驳标记，不应把这种实现细节当作通用道路搭建方式；若确需保留特殊标记，应解释其语义并单独测试。

## 6. 机关与原型尺寸

完整来源和冻结约束见 [机关模型复用与尺寸规范](../机关模型复用与尺寸规范.md)。其核心仍适用于 layout：每种机关保持自己绑定原型的形状、宽度、截面、端部和标记；固定建筑适应机关，不能靠横向拉伸或缩敌人掩盖接面问题。

| 事项 | 新 layout 的处理 |
| --- | --- |
| M1 原型宽度 | 规范中的板体宽 `.62 LU`、含铜边包络约 `.6448 LU` 只属于该绑定旋转原件，不是所有机关的统一尺寸 |
| M1 长度 | 规范中的导航跨度 `2.4–3.2 LU`、步长 `.2` 是设计候选；已实现的默认跨度为 `2.8 LU`。非默认实体变体未因此自动存在，先使用真实默认件 |
| 原件微坡/高度 | 保留原形状与约 `.067 LU` 表面高差；用固定平台或短坡接驳，不能把整板强行拉平 |
| 其它型号 | M2/M3/M4/M5/M8 的资产绑定与开放尺寸各自核对，未核的 L0/W0 不编数。规范并不代表这些型号都已在森林水庭实现 |
| 原型命名 | 森林水庭 `id=2` 的旋转机关，不等于 `ChapterOneMechanismKind.M1` 已启用。设计型号、实例整数与字符串 `instanceId` 必须分别记录 |

新型机关没有可复用实现时，layout 先交运动包络与稳定端口示意，明确“需新增能力”，不要用现有组件勉强模拟后宣称完成。动作时长、冷却、容量、等待/释放和操作许可均需与选用运行分支一致。

### 操作许可要按真实分支验收

当前森林水庭启用 `Level4DemoProfile` 时，`Activate` 接受新的请求状态；即使桥上有敌人或机关正在运动，也可重新请求，并从当前位置开始新的平滑运动。`RemainingCooldown` 在该分支返回 0；终局、暂停等状态仍受限制。图在动作开始时标记不可用，结束时提交稳定状态。

章节专用 `chapterOneRules`／`compactChoiceSample` 分支仍有容量、占用、预留、冷却和入口等待等旧规则。旧 [RouteChecks 说明](../Tools/RouteChecks/README.md) 中 M1/M5 的状态常量、固定 bypass 和“占桥拒转”不能直接套到新 Rokid 关卡。新 layout 的目标遵循当前“机关可随时操作”的玩法意图；若现有选用分支做不到，应交给主 Agent 处理能力差距，不增造第三条自动路线或擅改公共状态机。

## 7. 塔位、楼层与射界

塔位固定驻地，不通过移动塔补救坏布局。每个 `TowerSlotBinding.slotId` 必须在本关 `LevelDeployment.towers` 中恰好出现一次，并有匹配攻击类型的行为组件。近战/抛射塔的水平与垂直范围、企鹅光束的固定起止、滚蛋的直线轨迹都要分别叠图。

- 看见塔与敌人距离近，不等于能够命中；检查楼层、离路面高度、射界、实际光束宽度、遮挡与弹道。
- 同时给出路面中心与体积净空，避免敌人拐角穿墙、坡脚互穿、汇合重叠、桥尾尚未离开便撞向下一批。
- 多层叠置时区分几何高度与逻辑 `floorId`：后者参与命中/交通筛选，并不自动从 Y 坐标推导；当前 `Road` 没有独立的 `floorId` 字段。先标明本关哪些是同一逻辑层的高低平台、哪些确需跨逻辑层，再核对敌人与塔的实际配置。不能仅为让塔命中而随意改 ID；需要途中切换逻辑层时先列能力缺口。
- 第一版只提出火力机会与塔种作用，不先微调所有伤害/射程去证明布局。先检查几何覆盖，再以少量探针敌人验证真实攻击。

## 8. 最小可运行的数据连接

需要连通性 Play 探针时，先建立本关独立配置；不要改森林水庭正在使用的数据。以下是实际序列：

```text
场景 TabletopRoot
  ├─ TabletopLevel → Graph、poolRoot
  ├─ LevelContext.definition → 本关 LevelDefinition
  ├─ TowerSlotBinding.slotId ↔ deployment.towers[].slotId
  ├─ MechanismBinding.instanceId ↔ deployment.mechanisms[].instanceId
  └─ SpawnPointBinding.spawnPointId / roadIndex ↔ waves.groups[].spawnPointId

LevelDefinition
  ├─ rules
  ├─ deployment
  ├─ waves
  ├─ presentation
  └─ startMoney / startLives / enemySpeedScale
```

[`GameDataValidation.Validate(level, context)`](../Assets/_Game/Scripts/Data/GameDataValidation.cs) 可作为本关显式验证入口的底层检查：它校验 ID、缺失引用、塔行为匹配、出兵点索引与部署绑定。当前场景只支持一个 `RoundSpawner`；多个出兵口通过分组 `spawnPointId` 接入，不能复制多个出兵器绕过。

配置要求波次非空；纯 layout 不接战斗时，不用伪造最终波次。要跑探针时可以给独立临时 `WaveSchedule` 一个小型有效分组，并明确标成“连通性探针”。每组的 `startAtSeconds` 为轮内时间、`gapSeconds` 为间隔，组按开始时间排序；这不是完成了敌人数量和难度设计。

固定塔允许升级，但当前数据验证仅支持有序线性升级链；不要画出分支升级菜单后认为运行层已支持。新关无需在 layout 阶段另造升级系统。

日常调参打开 Unity 的 **萌萌防线 → 数据 → 关卡配置编辑器**。下拉列表读取启用构建的 `PlayableLevels` 场景所绑定的配置；制作中的其他关卡可从 `LevelContext` 或 `LevelDefinition` 的 Inspector 打开同一个窗口。

- **关卡设置**：开局金币、生命和全关敌速倍率。
- **怪物与波次**：清波金币、怪物种类、每组数量、出生点、起始时间和间隔。点「创建本关怪物副本」后，可调生命、速度、护甲、击杀金币等；本关引用原来同一配置的编队会一起改用副本。
- **防御宠物**：按固定塔位显示各级伤害和生效的升级费。点「创建本关塔位副本」后，可调属性、射程、攻速及各攻击类型支持的数值。副本保留创建时已生效的变体数值；新副本集中在 `Assets/_Game/Data/Levels/Playable/`。
- **全局升级金币**：开启后，所有使用 `LevelContext` 的关卡采用统一的升 2、3 级价格（允许免费）。默认关闭，关闭后恢复各塔的原价。修改后重新进入关卡；已有升级的退款仍按实际支付额。

窗口直接保存实际使用的配置资产。「校验本关」检查数据结构；Play 还会校验出生点、塔位和场景组件是否匹配。

## 9. 不要直接运行历史重建器

以下工具是定位实现的参考，不是新关安全的“一键生成关卡”入口：

- [`OriginalLevel4Scene`](../Assets/_Game/Editor/Level4OriginalBalance/OriginalLevel4Scene.cs) 会写回 `Level_4.unity`，且 `Validate/RestoreOriginal` 依赖工程外的冻结证据；不要在新克隆或新关任务中直接调用。
- [`Level4StrategySetup`](../Assets/_Game/Editor/Level4Strategy/Level4StrategySetup.cs) 固定写 `Level_4.unity`，从历史布局 JSON 读取数据。
- [`Chapter1CompactSampleBuilder`](../Assets/_Game/Editor/Chapter1/Chapter1CompactSampleBuilder.cs) 固定写 `Chapter1_1.unity`，并带有旧首关特定规则。
- `OriginalLevel4Data.Build` 重新生成森林水庭数据，包含专属容易版值。它不是给新关设置数值的通用命令。

若需要重复生成自己的灰盒，建立本关目录内独立的显式入口，写前断言输出路径。一次性迁移、生成和检查不注册日常 `MenuItem`，不自动打开窗口，不在编辑器加载时改场景。不要为了完成一个关卡重构所有生成器。

## 10. Layout 交付与验收

使用 [Layout 交接模板](Templates/Level-Layout-Brief.md)，提交同一版本的以下材料：

1. **正俯视图**：局部 X/Z、完整路线与方向、道路编号、塔位、机关端口、出生/终点、各分支用途。
2. **侧视高差图**：平台标高、坡梯、上下层净空、桥端对接高度；不能用隐藏深度表达假连通。
3. **体块轴测图及引擎截图**：建筑表面关系、空洞、支承与留白，机关操作和敌人信息可读。
4. **状态与连通表**：每个机关稳定态开放哪些道路；动作中哪些道路关闭；占桥时、暂停时、入口排队时操作会怎样。
5. **射界叠图**：各固定塔的有效火力、盲区、楼层与遮挡；标玩家决策到敌人离开射界的实际操作窗口。
6. **验证记录**：导入/编译、数据验证、敌人逐路行走、机关往返、汇合/拐角/队列/重开、缺失引用及保护文件差异；记录真实执行与尚未执行的范围。

布局是否合适由用户确认；“能编译”“敌人能走到终点”“脚本模拟获胜”都不能替代布局评审。Rokid 画面与手势是否合适也必须在设备中观察。

确认后把冻结的 layout、已知缺口和不变约束交给主 Agent，由其细化正式模型、敌人数量与组合、波次/金币/速度和难度；这些新决定再回写本关数据与交接文档。未经布局变更确认，不在美术阶段悄悄挪塔、拉桥、加旁路或改道路高差。

## 11. 给执行 Agent 的任务合同

每个 layout 任务至少包含：目标关卡/主要玩家决策、参考提交版本、允许读写目录、受保护原型与共享数据、输出场景与稳定 ID、可复用机关及尺寸、是否允许连通探针、验证入口、交付截图/文档、尚需主 Agent 接入的能力。没有写入授权的 SDK、菜单和公共规则不随 layout 一起改动。

交付时报告“已制作／已实际验证／仅设计或待接入／需用户决定”，并列出逐文件改动。保留已有工作，只提交本关及其直接依赖的具体文件；素材按仓库 Git LFS 规则处理。合并与发布由明确的协作授权和审阅结果决定。
