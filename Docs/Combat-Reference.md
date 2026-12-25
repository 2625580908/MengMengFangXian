# 战斗规则与现行数值参考

核对日期：2026-12-05。适用对象为 [Gameplay.md](Gameplay.md) 中的森林水庭参赛原型及其共用战斗代码。本文区分“敌人原生属性”“命中附着状态”和“塔专属行为”；三者不是同一个字段。数值来源是当前 [Level4OriginalBalance](../Assets/_Game/Data/Level4OriginalBalance/Level.asset)，不是旧演示模板中的数值。

## 1. 真正生效的数据链

`Level_4.LevelContext → LevelDefinition → deployment/waves → TowerSelection/EnemySelection → ResolvedTower/ResolvedEnemy → 运行时组件`。

- [LevelContext.Initialize/ApplyScene](../Assets/_Game/Scripts/Runtime/LevelContext.cs#L32) 先校验，再解析波次、敌人和塔位；将关卡速度倍率应用到棋盘。
- [ResolvedTower.Apply](../Assets/_Game/Scripts/Runtime/ResolvedLevelConfig.cs#L74) 把每级伤害、攻击间隔等写给 TurretShoot/TurretThrowStone/TurretLazer；[TowerSlotBinding](../Assets/_Game/Scripts/Runtime/TowerSlotBinding.cs) 初始化、升级、退级均走此入口。
- [ResolvedEnemy.Prepare](../Assets/_Game/Scripts/Runtime/ResolvedLevelConfig.cs#L20) 绝对赋值生命、速度、护甲、属性、体型等；对象池随后重置生命/状态/路线。不能把重复出池实现成对旧速度或缩放反复乘倍率。
- [TowerVariant](../Assets/_Game/Scripts/Data/TowerVariant.cs) 可覆盖节点伤害、费用、非光束攻击间隔；EnemyVariant 的 `enabled=false` 表示继承基础值。变体的 basis 必须与所选基础定义一致。当前五塔无变体，厚血敌人仅覆盖 HP。

当前 [CombatRules](../Assets/_Game/Scripts/Data/CombatRules.cs) 只声明已支持的 `rulesVersion=tabletop-1` 与退款比例，并不是所有战斗公式的配置表。克制、16 秒附着、冻结/控制保护、传导上限与倍率主要写在本参考指向的 C# 中；另建或替换一个 Rules.asset 不会自动改变这些规则。升级分支也受 [GameDataValidation](../Assets/_Game/Scripts/Data/GameDataValidation.cs) 限制为有序线性节点。

## 2. 当前五个动物塔

以下伤害为每次基础命中，未乘克制、霜蚀、热裂、护甲或专属倍率。LU 是棋盘局部逻辑单位，不是直接的物理米。每塔 Lv2 花 100 金、Lv3 再花 150 金。

| 塔/槽位 | 属性与行为 | Lv1 / Lv2 / Lv3 | 攻击节奏 | 范围 |
|---|---|---|---|---|
| [鳄鱼](../Assets/_Game/Data/Level4OriginalBalance/Crocodile.asset) `slot.middle` | Water / Crocodile | 42 / 56 / 73.5 | 每 1.3125s 可发一弹 | 水平 3.5 LU，垂直 1.5 LU |
| [章鱼](../Assets/_Game/Data/Level4OriginalBalance/Octopus.asset) `slot.octopus` | Water / Octopus | 首爆 18 / 23.4 / 28.8；余爆为其 .5 倍 | 发射间隔 1.4s；飞行 .2s，落点后 .5s 余爆 | 寻敌 3.5/1.5 LU；落点爆炸半径 1.3 LU |
| [双企鹅](../Assets/_Game/Data/Level4OriginalBalance/Penguins.asset) `slot.penguins` | Ice / Penguin | 每跳 21.6 / 25.92 / 30.24 | 每 .14s 一跳，共 8 跳，休息 1.68s | 固定信标线段，完整带宽 .6 LU；见下述高度/楼层约束 |
| [小鸡](../Assets/_Game/Data/Level4OriginalBalance/Chicken.asset) `slot.chicken` | Fire / Chicken | 第一个目标 60 / 78 / 96 | 发射间隔 1.26s；滚速 6 LU/s | 沿固定朝向相连直线路面；范围由现有 BoxCollider 与发射口投影计算 |
| [电耳兔](../Assets/_Game/Data/Level4OriginalBalance/Rabbit.asset) `slot.exit` | Electric / ElectricRabbit | 21 / 28 / 36.75 | 每 .84s 可发一弹 | 水平 3 LU，垂直 1.5 LU |

### 2.1 单体水/电弹与选敌

[TurretShoot.GetEnemyQualified/GetEnemyTarget](../Assets/_Game/Scripts/Turret/TurretShoot.cs) 对有效存活目标检查碰撞层、遮挡和椭球：`(dx²+dz²)/range² + dy²/verticalRange² ≤ 1`；还先经水平 range 的 OverlapSphere 筛选。每 .2s 可刷新寻敌，冷却到期的元素塔会在发射前再刷新。

普通选敌优先最小 `remainingDistance`，相等再按运行实体 ID；电耳兔先在 HP 比例≤.5 的目标中执行该规则，没有半血目标才选其余目标。`remainingDistance` 是当前图上可用后继的剩余路线距离，不是塔到敌人的直线距离。

水/电弹跟踪发射时的目标与 SpawnVersion；目标死亡、被禁用或已复用出池，则弹回池，不转火其他目标。命中伤害使用发射时快照。电耳兔的 ×2 在**结算该次直接命中之前**检查 HP≤.5；本次先把满血打到半血，不追溯翻倍。

鳄鱼命中后尝试 `.25s` 眩晕；每座鳄鱼自身成功施控后 2s 才能再次施控。若敌人因已有控制/保护而拒绝，这次不消耗鳄鱼成功施控的 2s 时钟。控制细则见第 6 节。

### 2.2 章鱼的两段范围伤害

[Projectile.SetTarget/TickChapterShot](../Assets/_Game/Scripts/Turret/Projectile.cs) 在发射时锁定敌人脚下的棋盘局部落点与楼层，不追随敌人之后移动。`.2s` 后首爆 `D`，再过 `.5s` 同点余爆 `.5D`；每次都重新查询当时范围内的存活敌人，因此首爆/余爆可能命中不同集合。

它不是“一个敌人必吃 1.5D”。当前章鱼分支走 [Chapter1Combat.Explode](../Assets/_Game/Scripts/Runtime/Chapter1Combat.cs#L141)，对同楼层、同高度容差且半径内的所有目标提交等额基础伤害，不作距离衰减；不走旧 Projectile.Explode 的伤害衰减/目标数逻辑。每段命中都会附湿并各自参与组合。

### 2.3 双企鹅：按脉冲结算，不是两条视觉光束各算一次

[TurretLazer.TickChapterBeam](../Assets/_Game/Scripts/Turret/TurretLazer.cs#L139) 使用一个 [Chapter1BeamRound](../Assets/_Game/Scripts/Runtime/Chapter1Combat.cs#L151) 跟踪一对企鹅。当前 `Level4DemoProfile.Active` 时用两信标的完整线段；其他分支会限长至 4 LU。

- 目标脚下位置沿 XZ 投影必须在线段内，距轴横向≤`.3 LU`；`|目标脚下Y + .55 − 对应光束轴Y| ≤ .65 LU`，且 floorId 一致。
- 开始攻击的首跳在一个 pulseInterval 后发生。当前森林水庭为 `.14s×8=1.12s` 发射阶段，再休息 `1.68s`；稳定连续目标下约 `2.8s` 一轮。
- 每个敌人本轮连续被打中的第 1–4 跳为 `D`，第 5–8 跳为 `1.25D`。离开光束、消失或 SpawnVersion 改变会清掉该敌人的连续记录；结束一轮会重置。
- 若低帧率跨过多个应结算时刻，当前实现跳过缺失脉冲并重置连续记录，不补发所有漏掉的伤害。理论每轮总额 `4D+4×1.25D=9D` 不等于任何帧率下必达值。
- 企鹅每跳读取当前 `chapterDamage`，升级可影响后续跳。视觉上两只企鹅/两条眼光不翻倍计伤。

当前 Penguin 专属分支不读取 `attackSeconds=1.6`、`burnTriggerSeconds=.8` 作为发射循环控制，也不使用 BeamStage.burnDamage 产生本关伤害；实际是 8 跳与连续次数规则。易版只对 `level4.original.level` 从配置读 `.14/1.68`，其他 ID 仍使用 `.2/2.4`。把新关卡的 checkingInterval 改小，不能据此宣称其节奏也已改变。

### 2.4 小鸡滚蛋：穿透序号与火状态

[TurretThrowStone](../Assets/_Game/Scripts/Turret/TurretThrowStone.cs) 在发射动画前捕获伤害、速度、塔等级和初始目标楼层，经过 animationGap 后发出；等级用于该枚蛋施加的火状态级别。[RollingStone.TickChapterStone](../Assets/_Game/Scripts/Turret/RollingStone.cs) 用扫掠段结算，而非靠物理 OnTrigger 重复打伤害。

同一枚蛋按路程先后命中的第 `n` 个有效敌人（从 1 起）基础伤害：`D × [1 + .1×min(n−1,5)]`，即 `1、1.1、1.2、1.3、1.4、1.5、1.5...`。每个敌人/SpawnVersion 只命中一次；不是每 .1s 再伤一次，也没有“只能穿五个”的上限。当前专属分支不靠 legacy maxTargets 截断；数据中的目标数为最大整数。

[TabletopLocalBody.StraightRollPath](../Assets/_Game/Scripts/Tabletop/TabletopLocalBody.cs#L59) 只沿同一水平朝向的相连路面延续，可随同向坡面改变高度；遇转弯、断路、运动中/不通的机关路面就停止，不能跳到视觉上重叠的另一层。相连段端点容差 `.03 LU`，方向点积至少 `.999`；目标横向≤`.3 LU`（完整带宽 `.6`）、相对路面高度≤`.3 LU`。已发出的蛋保持它发射前捕获的伤害/等级，不被稍后的升级改写。

## 3. 当前实际生成的敌人

| 定义 | 原生属性 | 普通 / 厚血 HP | 基础 speed | 本关 `.65` 后的未受状态速度 | 规则 |
|---|---|---|---|---|---|
| [WindRunner](../Assets/_Game/Data/Level4OriginalBalance/WindRunner.asset) | Wind | 396 / 456 | 1.395 LU/s | .90675 LU/s | 不受湿润的 `.85` 移速倍率影响；仍可冻结/眩晕。 |
| [IceShell](../Assets/_Game/Data/Level4OriginalBalance/IceShell.asset) | Ice | 468 / 540 | .81 LU/s | .5265 LU/s | 没有火+冰两种附着共存时，所有 ReceiveCombatDamage 承伤再乘 `.7`。 |
| [WaterPack](../Assets/_Game/Data/Level4OriginalBalance/WaterPack.asset) | Water | 396 / 456 | .81 LU/s | .5265 LU/s | 受到伤害后仍活着且 HP≤50%，此生启用 `surging×1.2`；出池重置。 |

三者当前护甲比例均为 0、非 Boss、killGold=4、leakDamage=1、capacityUnits=1、floorId=0。风/冰身体半径 `.22 LU`，水为 `.17 LU`。厚血变体不再乘一次速度，只覆盖 HP。运行时 `armor` 用百分数表示，数据 `armorRatio` 用 0–1 比例，resolver 会乘 100。

一般敌人的实际走路速度：`基础 speed × LevelDefinition.enemySpeedScale × MovementSpeedMultiplier`，另受冻结/眩晕、所在机关运动、可用后继等停走条件影响。水兵半血且湿润时倍率为 `1.2×.85=1.02`；风兵湿润不减速，但状态本身仍会附着并可参与水冰/水电组合。

旧 `ISlowDown/EnemyPathFollower.Slow` 还存在独立半速时钟；在 Level4 的 legacy 行进分支里，它与状态移速取较小者，而非继续乘 `.5`。当前五塔正式元素攻击不靠这条旧减速入口实现湿润/冻结；不能用旧脚本的半速推断当前水状态倍率。

引擎也编码了原生 Fire 的灼烧减伤、原生 Electric/Boss 的半控时长；当前八波没有生成这两种属性或 Boss。`isBoss` 是独立字段，不是属性枚举的新成员。不要把代码可处理的属性，写成当前关卡已出现的敌人种类。

## 4. 属性克制与直接命中公式

属性枚举为 Neutral、Water、Fire、Ice、Wind、Electric；塔专属枚举是 None、Crocodile、Octopus、Penguin、ElectricRabbit、Chicken。原生属性来自 enemy.element，附着状态来自四个独立过期时间戳。

[Chapter1Combat.Affinity](../Assets/_Game/Scripts/Runtime/Chapter1Combat.cs#L53) 的克制环只有以下五条：

| 攻击属性 | 被克制的敌人原生属性 | 倍率 |
|---|---|---|
| 水 | 火 | 2 |
| 火 | 冰 | 2 |
| 冰 | 风 | 2 |
| 风 | 电 | 2 |
| 电 | 水 | 2 |

其他属性组合均为 1；没有反向克制自动 `.5`、同属性统一免疫或随机暴击。

正式路径 [Chapter1Combat.ResolveHits](../Assets/_Game/Scripts/Runtime/Chapter1Combat.cs#L102) 的顺序与公式：

1. 去重、过滤有效存活目标并排序；先给本批所有直接目标附上本次攻击的属性状态。
2. 对每个目标，计算兔子半血倍率 `R`：仅本次被标记为 rabbit 且命中前 HP比例≤.5 时为 2，否则 1。
3. 计算附着冰增伤 `F`：无冰=1；有冰无火=1.1；有冰且有火=1.3。`1.3` **替代** `1.1`，不相乘。
4. 输入伤害 `A = D × R × Affinity(攻击属性, 敌人原生属性) × F`。这里的 D 已含章鱼余爆、企鹅聚焦或鸡蛋穿透序号等攻击专属倍率。
5. [EnemyBase.ReceiveCombatDamage](../Assets/_Game/Scripts/Enemy/EnemyBase.cs#L108) 返回实际扣血：`min(当前HP, max(0,A) × (1−clamp(armor/100,0,1)) × I)`；原生 Ice 敌人且**不同时有火+冰附着**时 `I=.7`，其他为 1。
6. 正伤害后尝试水冰冻结刷新，必要时收集本次感电传导，再统一处理死亡与金币。

本次攻击先附着，因此冰弹首击可以当次获得 1.1；对已有冰的敌人施火，可以当次变为 1.3 并解除原生冰壳 `.7`；对已有火的敌人施冰也同样成立。火/水/冰/电不互相消耗对方状态，不能自行补出“水浇灭火”“蒸发伤害”等额外规则。

附着本身不以最终扣血大于 0 为前提：有效目标即使被护甲减到零伤害，也先得到对应状态；水冰冻结刷新和感电传导则明确要求本次实际伤害大于 0。

过量伤害被当前 HP 截断，返回的是实际扣血。某些后续效果（尤其传导）用这一实际值，而非未经截断的面板伤害。

对照算例（均假设零护甲、目标剩余 HP 足够、不额外叠加未列出的条件）：

- 第一枚 Lv1 鸡蛋首次命中原生冰壳、目标没有冰附着：`60×火克冰2×冰壳.7=84`；仅有原生冰属性不构成热裂。
- 同一场景目标同时有火+冰附着时：`60×2×热裂1.3=156`，冰壳 `.7` 不再生效；灼烧 Lv1 的每跳则是 `4×2=8`，不会再乘直接命中的 1.3。
- Lv1 兔子命中原生水兵：无半血条件时为 `21×2=42`，命中前已半血则为 `21×2×2=84`。水兵仍须实际获得湿润附着，才让其感电传导从 2 邻居变为 3 邻居；原生 Water 不自动等于湿润。

## 5. 附着、持续伤害与组合

来源：[EnemyBase.AttachElement/ResolveBurn](../Assets/_Game/Scripts/Enemy/EnemyBase.cs#L47)、[Chapter1Combat.ResolveHits](../Assets/_Game/Scripts/Runtime/Chapter1Combat.cs#L102)。

| 状态/组合 | 当前精确行为 |
|---|---|
| 水：湿润 | 每次水附着设 `wetUntil=now+16s`；非 Wind 原生敌人移速乘 `.85`。不按层数继续叠乘。 |
| 冰：霜蚀 | 每次冰附着设 `frostUntil=now+16s`；本身不额外减速；通过直接命中的 F 提供 1.1 或热裂 1.3。 |
| 电：感电 | 每次电附着设 `electricUntil=now+16s`；使受到直接正伤害的目标成为传导源，不是状态自身每秒电伤。 |
| 火：灼烧 | 每次火附着设 `fireUntil=now+16s`；级别取 1–3。仍活跃时保留旧/新级别中较高者，刷新时长但不重开第二条 DoT 时钟。过期后再次附火按本次等级重新建立。 |
| 水+冰：冻结 | 正式直接命中产生正伤害且两附着均活跃时，将冻结截止刷新至至少 `now+1.6s`；原生 Electric 或 Boss 为 `.8s`。详见控制规则。 |
| 火+冰：热裂 | 直接命中 F=1.3，替代普通霜蚀 1.1；原生 Ice 的 `.7` 承伤保护不再生效。没有另一次独立爆炸或额外固定伤害。 |
| 感电传导 | 每个带电、被直接正伤害命中的目标，向附近其他敌人传递其本次**实际扣血×.3**；默认最多 2 个，源同时湿润时最多 3 个。 |
| 风 | 没有对应的持续附着时间戳、通用扩散或 DOT。枚举支持风克制电，Wind 敌人免湿减速，不等于已经实现风塔/风扩散技能。 |

### 灼烧时钟

首次或过期后附火时 `nextBurnAt=now`，当帧统一结算阶段即可发生第一跳，之后每 1s 一跳；无刷新时通常是 t=0...15 共 16 跳，不是先等 1s 再给 16 次。

每跳输入：`B(level) × Affinity(Fire, 原生属性) × (原生Fire ? .25 : 1)`，其中 `B(1/2/3)=4/6/8`。然后同样经过 ReceiveCombatDamage 的护甲和原生冰壳条件。灼烧直接调用 ReceiveCombatDamage，**不经过 ResolveHits**，因此不另外乘霜蚀/热裂 F、不触发递归传导或水冰刷新；火+冰仍可使原生 Ice 的 `.7` 保护失效。

长帧以统一时钟补齐仍处于 authored 火持续期内的待结算跳；刷新火状态延长截止，不重置到“又立即额外跳一次”。多枚火蛋不会各自产生一条灼烧流。当前鸡蛋基础直伤增强不会把固定的 4/6/8 DoT 再乘 1.5；灼烧级别来自蛋捕获的塔等级。

### 传导范围与不递归保证

传导邻居来自同 floorId、脚下高度差≤`.65 LU`、水平半径≤`1 LU` 的存活敌人，排除源自己，按水平距离、实体 ID 排序取前 2/3 个。二次目标仍受其自身护甲和原生冰壳的 ReceiveCombatDamage 条件，但不再应用来源攻击的克制/半血/霜蚀倍率，也不附上来源元素。

一次 ResolveHits 先完成所有直接目标，再处理收集的弧；源即使被该直接命中打死，仍使用命中时保留的位置完成这批传导。二次伤害不再生成新的弧，避免递归连锁。多个直接目标各自可产生一批弧，同一邻居可能承受来自不同源的二次伤害。

## 6. 控制、保护与“免疫”的实际含义

[EnemyBase.TryControl/RefreshFreezeOnHit](../Assets/_Game/Scripts/Enemy/EnemyBase.cs#L65)：

- 普通施控（鳄鱼眩晕等）在目标死亡、已有普通控制、已有冻结，或 `now<protectionUntil` 时拒绝。
- 一次成功普通控制持续 `seconds×H`，`H=.5` 当目标为 Boss **或**原生 Electric，否则 1；两个条件同时成立也只减半一次。结束后保护 2 秒，即 `protectionUntil=控制截止+2`。
- 鳄鱼 `.25s` 因此对普通敌人为 `.25s`，对 Electric/Boss 为 `.125s`；塔自身 2s 成功施控冷却与敌人的保护期是两套约束。
- **水冰正伤害刷新冻结不调用普通 TryControl，也不被 protectionUntil 阻挡。** 它可在冻结中继续刷新，并把保护期延长到至少 `冻结截止+2s`。不要把它描述成“冻结一次后两秒内完全免冻”。
- 冻结达到截止或水/冰任一附着失效时清除。状态只有时间刷新，不扣除“元素能量”。
- Wind 原生只免湿润的移速 `.85`，并非免所有控制；原生 Fire 的 `.25` 只用于灼烧输入，不是对所有火直伤 `.25`；原生 Ice 的 `.7` 是承伤乘数，不是额外护甲值。

## 7. 楼层、时序与池复用约束

几何公共常量位于 [Chapter1Combat](../Assets/_Game/Scripts/Runtime/Chapter1Combat.cs#L34)：`LayerHeightTolerance=.65 LU`、`BeamBodyHeight=.55 LU`。AoE/传导使用脚下路径表面位置；普通弹寻敌使用敌人 transform 的椭球/遮挡检查。当前敌人 floorId 都是 0，跨物理高度的隔离仍依赖 Y 容差，不能以“同 floorId”认定上下层都能打。

[Chapter1CombatQueue](../Assets/_Game/Scripts/Runtime/Chapter1CombatQueue.cs) 收集塔命中，先按稳定 slotId 的序数字符串顺序，再按同槽来源实体 ID 结算；它不是按“水优先/冰优先”的固定元素表。每批 ResolveHits 内先附着再直伤、非递归传导；所有已提交攻击后，统一处理灼烧。EnemyPathFollower 在更后的执行顺序推进。测试应调用这些正式入口，不另写一套更宽松的公式假装预测就是运行结果。

对象池敌人每次出池重置生命、全部元素/控制时钟、半血加速标记并递增 SpawnVersion。水/电弹和蛋的去重都考虑复用身份，不能仅凭旧 GameObject 引用把重生当作旧目标。金币/死亡经 deathProcessed 防重复，漏怪单独扣命并回池。

## 8. 设计关系示例与实现边界

| 想验证的关系 | 在现有代码中的可验证后果 |
|---|---|
| 水塔接冰线 | 只要正命中时两状态共存，就可刷新冻结；把路线放在两种有效射界重叠/衔接处才有意义。 |
| 火路处理冰壳 | 火克冰 ×2；加上实际冰附着后进入热裂，可解除原生 Ice `.7`。只有敌人本身是 Ice，不等于它已带冰附着。 |
| 水电接力 | 湿润使源的传导目标上限由 2 到 3；带电目标必须再受到一次正式直接正伤害才产生传导，不是只看见电图标就自动持续放电。 |
| 前段削血接兔 | 命中前半血的选敌优先和 ×2 才生效；不能只按射程覆盖计算收益。 |
| 机关延长停留 | 章鱼可能吃两爆、企鹅更易连中后四跳、鸡蛋能命中更多排队目标；实际收益取决于现行导航分支、敌人是否真聚集与帧率。 |

当前没有通用多塔 buff 网络、任意元素消耗反应、链式递归闪电、自动风扩散、随机暴击或所有规划动物的独有行为。技能代码分支、资产存在、编辑器通过与真人设备验收是不同层次。

核心玩法、路线、经济与验收边界回到 [Gameplay.md](Gameplay.md)。涉及新关卡时，先确认 layout 与机关决策，再由主 Agent 决定数值/模型和所需能力接线；不能把本表当前容易版数值自动提升为所有新关卡的固定标准。
