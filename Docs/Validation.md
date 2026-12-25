# 原型验证基线与复验范围

当前基线是2026-12-04的Rokid兼容容易版。机器可读摘要在[Baseline/validation.json](Baseline/validation.json)，没有设备序列号、账户凭据或本机文件路径。

## 已有证据

| 检查 | 结果与边界 |
| --- | --- |
| 数值解析 | 五塔全部三级、真实攻击间隔/企鹅休息、敌速倍率、8波67敌经ResolvedTower/ResolvedLevelConfig路径核对。 |
| Editor实际Play | 原型正常机关操作、原UI开波、使用已赚金币升级；8波、67击杀、0漏怪、20剩余生命、0运行错误。不是强制胜利，也不是人的体验难度结论。 |
| 原构建 | 0错误、84警告；警告数量受缓存/导入阶段影响，不宣称零警告。 |
| APK内容 | ARM64、Rokid三份原生库与官方3.0.3归档一致、无PICO原生库泄漏、Gson已打包、Rokid3D应用metadata与签名检查通过。 |
| 设备启动 | Station Pro / Max Pro，运行时3.0.2，固件3.30.003-20250120-800201；冷启动成功且持续前台。 |
| XR与菜单 | 实际日志有有效头姿态、1个运行中的XR Hands子系统；双目截图显示菜单完整落在视口内。 |
| 用户反馈 | 用户确认兼容探针可以使用，并继续实际反馈了森林水庭难度；容易版是在此之后产生的新一轮数值。 |

![已验证的Rokid菜单显示](Images/Rokid-Menu.png)

尚未完成的范围：容易版的完整人工难度反馈、逐项左右手/手势/所有机关操作矩阵、全部章节的Rokid通关、长期稳定性、后台恢复/拔插组合和性能温度基线。不能从“构建通过”“am start成功”或一张截图推导这些范围已完成。

## 本次交接怎样复验

1. 克隆并完成LFS拉取，运行 `python3 Tools/Handoff/verify_checkout.py`。
2. 使用固定Unity与Android目标恢复包和完成脚本编译；不升级验证过的包组合。
3. 明确执行 `CuteDefense.EditorXR.RokidProjectSetup.Verify`。它也执行菜单几何断言，输出在项目内 `Builds/Rokid/`。
4. 数据改动执行 `OriginalLevel4Data.VerifyEasyBalance`；需要原型玩法回归时执行 `OriginalLevel4Verification.RunEasyBalanceActive`，报告在 `Reports/Level4Easy/`。
5. 要测试设备才执行 `.Build`、定向安装到已确认的Rokid目标，检查进程持续存在、应用日志、实际画面和输入。

命令及GUI/工具选择见[Rokid环境](Rokid-Setup.md)。这些检查器不应自动随Unity打开而运行或修改场景。

## 新关卡的验证不复用原型结论

新layout必须交自己的路线/高度/塔位/机关接口资料和实际Play检查。原型曾经通关不证明新的路线都可达、机关切换安全、塔有正确射界，或新敌人数量已经平衡。按[关卡制作流程](Level-Authoring.md)分阶段交付，layout确认后才进入模型和波次数值深化。

嵌入旧SDK保留了若干非当前运行入口的prefab/材质和既有导入警告，包括PICO CompositionLayers文件夹meta的历史冲突标记。当前已验证运行路径隔离PICO原生插件；不要为消除无关警告擅自升级/重建整个SDK或删除GUID。若出现新的阻断性编译或运行错误，应单独定位并记录。
