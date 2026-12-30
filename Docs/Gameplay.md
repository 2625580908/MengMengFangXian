# 萌萌防线：当前原型玩法与关卡交接

核对日期：2026-12-05。本文以当前仓库源码与 `Level4OriginalBalance` 容易版数据为准；伤害、状态和敌人规则见 [Combat-Reference.md](Combat-Reference.md)，布局工程接入见 [Level-Authoring.md](Level-Authoring.md)。历史文档中的禁升级、占桥拒转、旧关数值及未实施策划，不能覆盖本文描述的现行森林水庭原型。

## 1. 先做什么

用户最新制作顺序是：**伙伴 Agent 先做新关卡 layout，确认后，由主 Agent 继续细化模型、敌人数量等。** 本轮布局交付不等于允许重配现行关卡、重做数值或直接扩建成完整章节。

布局需要说明：敌人从哪里来、通过哪些有向路段、机关每个稳定档位连接哪里、固定塔在哪些路段产生有效攻击、玩家何时必须切换、路线如何汇合到同一个防守目标。先用清晰的路径与体块占位表达，暂不决定最终波次、敌人数、HP、美术细节或难度数值。

沿用已确认的空间规则：同一地图使用共同 X/Z 正交轴系，平面转向为 90°；坡道/楼梯投影仍沿轴线，转弯由平台组织；MR 中必须是真实三维连通，不自动引入固定视角错觉连路。Level4 提供现有材质、建筑与立体搭建语言，**不要求新布局复用其道路拓扑**。机关造型/宽度与允许的长度变化须遵守[机关模型复用与尺寸规范](../机关模型复用与尺寸规范.md)。

交接时提交布局图、侧向高差、体块示意，以及机关 A/B 状态下的路径图；每段路标明攻击、预警、操作或连接用途。布局确认前不调用生产场景恢复器或数据生成器覆盖现有原型。

## 2. 当前实际可玩的入口

| 项目 | 当前事实与来源 |
|---|---|
| 菜单 | [START.unity](../Assets/_Game/Scenes/START.unity) 先显示章节目录，再进入关卡页。第一章「云桥水庭」依次打开 [`Chapter2_1` 至 `Chapter2_4`](Levels/Chapter2/Layout.md)；第二章「森林遗迹」依次打开 `Chapter1_1`、森林水庭 `Level_4`、`Chapter1_3`、`Chapter1_4`。第三章锁定。 |
| 萌萌图鉴 | 章节目录右上角进入[玩法介绍](Images/FieldGuide-Intro.png)。「守庭萌萌」收录五种防御动物，以森林水庭为技能参照；「来敌档案」收录前两章出场的十五种敌人及变体。从[目录](Images/FieldGuide-Index.png)打开卡片可查看[攻击与搭配](Images/FieldGuide-Penguins.png)或[出没关卡与应对方法](Images/FieldGuide-Boss.png)，返回时保留所在页。 |
| 参赛原型 | [Level_4.unity](../Assets/_Game/Scenes/PlayableLevels/Level_4.unity)，五个固定动物塔、三个二态机关、17 条有向路段。 |
| 实际配置 | 场景 `LevelContext.definition` → [Level4OriginalBalance/Level.asset](../Assets/_Game/Data/Level4OriginalBalance/Level.asset)，ID 为 `level4.original.level`。不是旧 `Level4Demo` 或 `Level4Strategy` 配置。 |
| 资产关系 | Level → Rules、Waves、Deployment、Presentation；Deployment → 五个塔定义及 Slide/Rotor 定义。见 [LevelContext.Initialize/ApplyScene](../Assets/_Game/Scripts/Runtime/LevelContext.cs#L32)。 |
| 第一章 | 1-1 至 1-4 使用同款战斗 HUD。点击防御动物打开升级面板，确认后扣金币；1-1 保留原机关教学与开波条件。1-4 结算后没有下一关；旧 `Chapter1_2`、`Chapter1_5` 保留供独立测试。 |
| 1-3、1-4 平移梯 | 梯上或接驳道有敌人时也可点击换向。梯上的敌人随梯移动，到位后继续走，中途不跨接缝。出口旁的鳄鱼可选中、升级，并攻击射程内的来敌。 |

[章节目录](Images/CuteDefense-Chapters.png) · [第一章选关页](Images/CuteDefense-Level-Select.png)。在 `START` 场景的 `Chapter1 Menu → Chapter Select Menu` 组件配置章节和关卡；新章节保持 `Unlocked` 关闭即可显示锁定。目录超过三章会自动分页，已开放章节超过四关也可分页。第一章菜单预览图存放在 `Assets/_Game/Art/Branding/LevelPreviews/`；棋盘改版后，用 `-executeMethod LevelSelectPreviewCapture.CaptureAll`（保留图形设备）更新预览。

玩家主要通过机关改变敌人的路线与火力暴露时间。动物塔驻地固定，自动选敌和攻击；可以升级/准备期退一级，不能自由建塔、移动塔位或更换塔种。自由移动、旋转、缩放的是整张空间棋盘。

## 3. 一局的完整循环

状态由 [StatusManager](../Assets/_Game/Scripts/EventSystem/StatusManager.cs) 统一管理，`Preparing → Combat → Preparing ... → Won/Lost`；暂停只改变 `Time.timeScale`，不是单独的 LevelPhase。

1. 进入关卡后初始化生命、金币、全部 Lv1 塔、机关与出怪器；先进入准备期。
2. 查看下一波预览、调整机关，选择是否升级。准备期没有倒计时，可以按自己的节奏操作。
3. 满足开波条件即可手动点击开波。必须还有下一波、场上无敌人、出怪器已就绪、游戏未暂停，并满足当前关卡可能存在的教学条件。
4. 一波可含多个按本波时间启动的敌人分组；同组依 `gapSeconds` 逐个生成。玩家战中继续操作机关、升级固定塔。
5. **所有出怪组已发完且场上敌人清空**才算清波。未出完或仍有敌人等待在断路口时，不会提前结算。
6. 非末波结算一次该波 `clearGold` 后立即回到准备期，等待玩家主动开波；最后一波清空直接胜利。生命降至 0 则失败并停止出兵。
7. 森林水庭结算时，“再玩一次”会重开本关，恢复初始生命、金币、Lv1 和波次；从菜单可重新选择其他关卡。

漏怪也会离开场上敌人列表，因此有剩余生命时漏怪不阻止清波/最终胜利；胜利条件不是必须全杀或满血。生命归零的失败判断先于清波胜利判断。

开波入口 `StatusManager.TrySpawnARound` 与 UI 共用开波条件，暂停或结算时不可开波。

## 4. 金币、生命与升级

现行数据见 [Level.asset](../Assets/_Game/Data/Level4OriginalBalance/Level.asset)、[Waves.asset](../Assets/_Game/Data/Level4OriginalBalance/Waves.asset) 和 [Deployment.asset](../Assets/_Game/Data/Level4OriginalBalance/Deployment.asset)。

| 项目 | 当前值/行为 |
|---|---|
| 开局 | 80 金、20 生命。 |
| 击杀 | 当前六种普通/厚血敌人均给 4 金；死亡只结算一次。 |
| 漏怪 | 当前每个敌人扣 1 生命，漏怪不给击杀金币。 |
| 清波 | 第 1–7 波各 20 金，第 8 波为 0；末波直接胜利，不走非末波奖励分支。 |
| 升级 | Lv1 → Lv2 花 100 金；Lv2 → Lv3 再花 150 金。五塔均为三档线性升级，不是分支科技树。 |
| 可升级期 | 准备期、战斗期；必须存活、未满级、金币足够。准备期不要求先开波。 |
| 可退款期 | 准备期且场上无敌人、未失败。战中暂停也不能转为退款期。 |
| 退款 | 退一级，退还该塔上次实际支付的升级费用：Lv3 退 150、Lv2 退 100。不是卖掉/拆除塔，不能把初始塔退款变现。 |

全部 67 敌人被击杀时，本局理论可用总收入为 `80 + 67×4 + 7×20 = 488` 金；不是开局可用 488。退款后可重新分配已花的金币，不会凭空增加总收入。

真实入口是 [TowerSlotBinding.TryUpgrade/TryDowngrade](../Assets/_Game/Scripts/Runtime/TowerSlotBinding.cs)；当前执行按已支付费用栈全额退还。虽然 `CombatRules.refundRatio` 存在且当前为 1，不能推断修改该字段就已经支持任意退款比例。数据允许声明 `initialNodeId`，但当前 `TowerSlotBinding.Initialize` 实际从 Lv1 初始化；新布局不要假设填写其他节点就能预置高级塔。

## 5. 当前五塔如何分工

精确数值与公式在 [战斗参考](Combat-Reference.md#2-当前五个动物塔)。布局阶段需要保留其操作价值，而非预先替新关卡定死数量。

| 动物塔 | 作用 | 对布局的要求 |
|---|---|---|
| 鳄鱼 · 水 | 追踪单体水弹、附湿，成功时短眩晕。 | 需要可持续观察单个前排的射界；不是全图控制。 |
| 章鱼 · 水 | 锁定落点，首爆后 0.5 秒同点余爆。 | 同一小片路面停留/聚集能吃满两次；敌人离开落点可躲掉余爆。 |
| 双企鹅 · 冰 | 固定双信标间的线状群攻，每轮 8 跳；同敌连续后四跳聚焦。 | 道路要真实穿过光束带并满足高度条件；移动平台能改变敌人在带内的时间。 |
| 小鸡 · 火 | 沿固定水平朝向滚蛋、跟随相连路面高度，贯穿越多敌人伤害越高并附灼烧。 | 需要连通的直线/同向坡道；不能隔空跳到下层或自动转弯追敌。 |
| 电耳兔 · 电 | 优先攻击半血目标；命中前已≤50%时该次直伤翻倍，附感电。 | 前段削血后衔接电区更有价值；不能把一次从满血打到半血的同次伤害也算翻倍。 |

塔升级应用于同一正式配置快照，UI 费用与运行时共用 [ResolvedTower](../Assets/_Game/Scripts/Runtime/ResolvedLevelConfig.cs#L36)。已飞出的水/电弹保持发射时伤害；小鸡在发射动画前锁定该枚蛋的数值；企鹅后续脉冲读取当时塔值，不重写已结算的伤害。

## 6. 现行三个机关与路网

当前场景 `TabletopRouteGraph.chapterOneRules=false`、`compactChoiceSample=false`，同时启用 [Level4DemoProfile](../Assets/_Game/Scripts/Level4Demo/Level4DemoProfile.cs)。这是森林水庭实际的自由切换分支，**不采用旧 ChapterOneMechanismState 的占用/容量拒转规则**。

| 运行时 id | 部署 ID | 动作 | 与路线的关系 |
|---|---|---|---|
| 0 | `mech.lower_slide` | 下层平移，A/B 二态 | 选 Slide0 A/B 及对应出口连接。 |
| 1 | `mech.middle_slide` | 中层平移，A/B 二态 | 将西侧来敌接入不同中层组合段。 |
| 2 | `mech.upper_rotor` | 上层旋转，A/B 二态 | 上层西路/东路选择；现有测试以 A/false 为西侧冰线，B/true 为东侧火线。 |

动作时间均 `.65s`，专属定义的冷却为 0。实际 [TabletopMechanism.Activate/MoveDemo](../Assets/_Game/Scripts/Tabletop/TabletopMechanism.cs#L128) 行为是：准备期/战中均可点；暂停、失败/胜利后拒绝。无桥面清空前置，无 M1/M5 容量闸门。动作中再次点击会翻转**请求档位**、停止旧协程，从当前姿态向新目标重做一次动作，而不是排队追加完整动作。

`graph.Begin(id)` 将机关标为运动中，`graph.Complete(id, alternate)` 在动作结束时发布稳定状态。[EnemyPathFollower.AdvanceLegacy](../Assets/_Game/Scripts/Tabletop/EnemyPathFollower.cs) 中：敌人当前路段若属于正在运动的机关，则停止沿路前进；模型位置仍由路点所属 frame 采样，可能随桥移动。上游走到末端没有可用下一段时原地等待，不能凭空跨空隙或自动换到不存在的第三路。

### 路段的精确连接

以下 A/B 分别表示机关 `Alternate=false/true`。表中“条件”是该路段作为后继可用时要求的稳定状态，仍须检查其自身 `mechanism` 是否在运动。路网直接存放在 [Level_4.unity 的 TabletopRouteGraph](../Assets/_Game/Scenes/PlayableLevels/Level_4.unity#L11574)。

| 索引 / 名称 | 条件 / 所属机关 | `next` |
|---|---|---|
| 0 Spawn rotor | 属于 M2 | 1、2 |
| 1 West upper | M2=A | 3、10 |
| 2 East upper | M2=B | 7、14 |
| 3 Approach slide1 A | M1=A | 4 |
| 4 Slide1 A | M1=A；属于 M1 | 5、6、12、13 |
| 5 Middle AA | M1=A，M0=A | 8 |
| 6 Middle AB | M1=A，M0=B | 15 |
| 7 East to slide0 A | M0=A | 8 |
| 8 Slide0 A | M0=A；属于 M0 | 9、16 |
| 9 Exit A | M0=A | 终点 |
| 10 Approach slide1 B | M1=B | 11 |
| 11 Slide1 B | M1=B；属于 M1 | 5、6、12、13 |
| 12 Middle BA | M1=B，M0=A | 8 |
| 13 Middle BB | M1=B，M0=B | 15 |
| 14 East to slide0 B | M0=B | 15 |
| 15 Slide0 B | M0=B；属于 M0 | 9、16 |
| 16 Exit B | M0=B | 终点 |

所有现行段的 `portal=false`、`bypass=-1`、`reverseMechanism=-1`。不要把 `next` 列表顺序当作唯一选路算法：[TabletopRouteGraph.Available/DistanceToEnd/Next](../Assets/_Game/Scripts/Tabletop/TabletopRouteGraph.cs#L303) 在满足条件的后继中选可达终点的最短剩余长度；相等时保留先遇到的段。模型在视觉上接近，不会自动建立拓扑边。路点 `frame + local` 决定真实世界位置，模型与路网必须一起验证。

森林水庭出怪间隔是最短等待时间。到点后，出生点还要等前一只怪物的可见模型离开新怪的生成范围；出生点所在转桥运动时也暂缓出怪。此检查只负责刚生成时的间距；怪物进入路线后仍使用原有独立行走规则。

### 另一个已存在的机制分支：M1 / M5

以下是 [ChapterOneMechanismState](../Assets/_Game/Scripts/Tabletop/ChapterOneMechanismState.cs) 的真实代码能力，**并未用于上述森林水庭三机关**。只有开启 `chapterOneRules`、正确配置 `chapterOneKind` 与图上预约/旁路/桥面关系后才成立；单独创建一个 Slide/Rotor 数据资产不会自动接入它们。

| 机制 | 已实现的分支规则 |
|---|---|
| M1 转桥 | 默认容量 6 单位；存在桥面占用或入口预约时拒转。成功转动 `.6s`，结束后冷却 4s；运动/冷却时也拒绝新入桥。M1 支持固定入口预留，进入桥面时由预留转占用，尾部离桥后释放。 |
| M5 暂存/放行 | 默认容量 4 单位；首个进入者启动 2s 截止，截止自动开始放行，也可在有敌人时提前点击放行。按进入顺序 FIFO，首个最早在进入 `.1s` 后离开，后续至少间隔 `.1s`；全部实际离开后冷却 8s。释放中拒绝新的入场。 |
| 紧凑 1-1 样板 | `compactChoiceSample` 可以指定较小 sampleCapacity/初始 M1 档位；不可进入时在入口等待并重读玩家当前选择，不自动走旧固定旁路。现行 1-1 开放塔升级；历史样板默认仍可限制升级。 |
| 历史通用 ChapterOne 路线 | 需要显式设计可用固定旁路；不满足容量/控制条件时可能选择该旁路。不是引擎凭空生成第三条路。拥有身体间距/汇流预约，与当前 Level4 独立行走分支不同。 |

现行 1-3、1-4 的机关不设操作后冷却倒计时。转桥完成且无占用或预留时可再次切换；1-3 暂存闸可空闸试动，有敌人时点击提前放行，仍保留自动放行和队列规则。1-1 继续保留转桥教学与冷却。

1-3、1-4 保留中层和下层两段可平移轨道。点击轨道切换档位并播放音效；接缝随档位对齐。运动时轨道上的敌人随轨道移动，后续敌人在接缝前等候；敌人正在经过会改变长度的固定接驳段时，关联轨道暂缓切换。

这些历史分支不能作为未经确认的新关卡规则。用户已允许现行原型带敌操作机关；若新布局想使用暂存、容量或拒转，应先明确它服务什么玩家决策，再由主 Agent 确认规则与接线，不能因某个类已存在就自动加入需求。

## 7. 当前八波：参考样例，不是新关卡配额

来源：[Waves.asset](../Assets/_Game/Data/Level4OriginalBalance/Waves.asset)，生成来源 [OriginalLevel4Data.Build](../Assets/_Game/Editor/Level4OriginalBalance/OriginalLevel4Data.cs)。时间为本波开始后的游戏秒；同组依相邻间隔生成。

| 波次 | 分组（敌人 × 数量，开始秒，相邻间隔秒） | 合计 / 清波金 |
|---|---|---|
| 1 | 风×5，0，1.4 | 5 / 20 |
| 2 | 冰×6，0，.65 | 6 / 20 |
| 3 | 水×8，0，.2 | 8 / 20 |
| 4 | 风×3，0，1；冰×4，12，.65；风×3，25，1 | 10 / 20 |
| 5 | 厚冰×4，0，1.5；厚风×2，12，1.4 | 6 / 20 |
| 6 | 厚水×10，0，.12 | 10 / 20 |
| 7 | 厚风×3，0，1；厚水×3，12，.2；厚冰×3，24，.65 | 9 / 20 |
| 8 | 厚风×3，0，1；厚冰×4，14，.65；厚风×3，29，1；厚水×3，41，.2 | 13 / 0 |

每种厚血变体沿用原模型、速度、属性及规则，仅覆盖 HP。设计意图是先观察单属性，再在分批来敌前切上层冰/火路线；不是要求所有未来关卡继续使用八波或三个敌种。

## 8. 空间交互与新关卡应保留的条件

输入由 [VRPointerInput](../Assets/_Game/Scripts/VR/VRPointerInput.cs)、[TabletopPointer](../Assets/_Game/Scripts/Tabletop/TabletopPointer.cs) 和 XRI 提供。当前 Rokid 用空间定位与手势射线/捏合操作 UI、动物塔及机关，`WorldClicked` 发布世界命中；[SwitchPathTrigger](../Assets/_Game/Scripts/Environment/SwitchPathTrigger.cs) 按 ID 发送机关事件。UI 点击由 XRI 处理，同一捏合不应再重复发布世界点击。

棋盘操作由 [TabletopManipulation](../Assets/_Game/Scripts/Tabletop/TabletopManipulation.cs) 处理：捏住把手的一只手可整体移动，第二只手加入后支持水平旋转与缩放；两手水平间距至少 `.1m` 才能稳定定义旋转方向。尺寸比例限制为原始棋盘的 `.5–1`；初次放置通常取 `.75`。放手后固定在 Unity 世界中，不持续追随头部。

Rokid 首次场景放置会等头部位置与旋转有效，并再等一帧让相机更新；主菜单根据实际双眼投影交集适配，保持各边 10% 余量。**这不是自动检测桌面，也不是跨次启动持久空间锚点。** 新关卡仍需要验证真实视野、字大小、可达射线与按钮遮挡，不能只看编辑器截图。

路程、射程、碰撞/高度容差多数以 LU 表示；[TabletopLevel](../Assets/_Game/Scripts/Tabletop/TabletopLevel.cs) 用根节点缩放把 LU 转换为米。不能把 `range=3.5` 直接解释为眼镜中的 3.5 米，也不能靠随意缩放机关原件绕过模型尺寸规范。

## 9. 可复用能力与边界

| 状态 | 能力/限制 |
|---|---|
| 当前森林水庭已接入 | 五塔自动攻击、线性升级/退级、三机关随时切换、八波经济与胜负、预览/暂停/重开、元素与组合结算、棋盘移动旋转缩放。 |
| 代码存在但不是本关机制 | `ChapterOneMechanismState` 的 M1 空桥/预留拒转、.6s 转动后 4s 冷却、M5 容量/截止/分批放行；CompactSampleLesson 的教学与禁升级。不能把这些规则套回 Level4。 |
| 只在其他配置/原型里出现 | Chapter1 的 PlayerPrefs 通关记录、首领容量、其他属性敌人。这些不等于森林水庭本轮实际生成了首领或全部敌人。 |
| 不能声明已完成 | 完整十塔/新增动物能力、通用风附着与风扩散、任意科技分支、自由建塔/换塔、自动桌面识别/持久锚点、所有关卡完成最新美术/设备验收。 |

**新关卡先 layout 的技术原因也在这里：当前仍有场景/ID 耦合。** `Level4DemoProfile`、`Level4DemoUI` 只认场景名 `Level_4`。企鹅 `.14/1.68` 易版节奏仅对 `level4.original.level` 读取配置，其他 ID 仍使用 `.2/2.4` 默认。`Chapter1Progress` 按 `Chapter1_1...5` 管理第一章已有记录和战斗内跳转；章节目录的开放状态来自 START 的菜单组件。把场景复制改名、或只换 LevelDefinition ID，并不能保证原型整套行为自动迁移。布局确认后，主 Agent 应明确选择要复用的行为，再处理这些接线。

## 10. 验证事实与复验入口

当前已固定 Rokid 官方 SDK 3.0.3；此前 4.0.2 在旧 Station Pro Runtime 上有启动原生崩溃。用户曾确认兼容探针可以使用，并反馈旧森林水庭难以防守，因此产生现行容易版。

容易版 Editor 验证通过真实 UI 开波、操作机关、用已赚金币升级，记录为 **8 波、67 击杀、0 漏怪、20 生命、0 运行错误**。它证明该策略在编辑器可通关，不是实机全通关。最终容易版完整 APK 构建为 0 错误、84 警告；已在 Station Pro 安装冷启动、保持前台，日志确认头追就绪与一个运行中的 XRHandSubsystem，双目截图显示完整菜单。没有逐项真人手势机关操作的独立验收记录，也没有用户对容易版难度的最终反馈，不能概括为全交互或所有设备通过。

复验入口均显式调用，不要为交接另建日常菜单项：

- [OriginalLevel4Data.VerifyEasyBalance](../Assets/_Game/Editor/Level4OriginalBalance/OriginalLevel4Data.cs)：正式 resolver 路径的五塔/三档数值、速度倍率及波次数量断言。
- [OriginalLevel4Verification.RunEasyBalanceActive](../Assets/_Game/Editor/Level4OriginalBalance/OriginalLevel4Verification.cs)：真实 Editor Play/原 UI、自赚金币升级策略；它不篡改 HP、不强制胜利。报告目录由入口单独隔离，不覆盖历史验收。
- [GameDataValidation.Validate](../Assets/_Game/Scripts/Data/GameDataValidation.cs)：数据结构、引用、稳定 ID、线性升级、出生点和部署等基础检查；静态通过不能替代空间路线/物理表现/手势体验验证。

下一轮布局交接至少标明：哪些是已确认布局，哪些是候选；每个机关状态能否从出生走到防守终点；各条路的有效火力/操作窗口；哪些场景名/ID 接线还待主 Agent 实施。不要用旧模板已可编译或已有模型，替代新布局确认。
