# 萌萌防线 / Cute Defense · Rokid 原型

以固定动物塔自动攻击、玩家操作机关改变敌人路线的空间塔防游戏。当前已跑通 **Rokid AR Studio（Station Pro + Max Pro）**；本次交接以“参赛演示·森林水庭”为基线，供同伴和 Agent 在其基础上制作新关卡。

![当前原型棋盘](Docs/Images/Prototype-Board.png)

## 从这里开始

| 目标 | 阅读入口 |
| --- | --- |
| 新同伴 / 新 Agent 接手 | [AGENTS.md](AGENTS.md)、[从克隆到接手开发](Docs/Getting-Started.md) |
| 完整玩法、循环和机关路线 | [Gameplay](Docs/Gameplay.md) |
| 塔、敌人、元素、状态、克制、组合和现行数值 | [Combat Reference](Docs/Combat-Reference.md) |
| 找到代码、场景与数据依赖 | [工程地图](Docs/Repository-Map.md) |
| 配置 Rokid、构建与实机测试 | [Rokid 环境](Docs/Rokid-Setup.md)、[验证基线](Docs/Validation.md) |
| 制作更多关卡 | [关卡制作流程](Docs/Level-Authoring.md)、[Layout 模板](Docs/Templates/Level-Layout-Brief.md) |
| 第三方包与本地兼容补丁 | [第三方来源说明](THIRD_PARTY_NOTICES.md) |

## 获取与验证

本仓库本身就是 Unity 工程根，不需要再创建空工程。取得当前协作分支后执行：

当前 Rokid 交接版本位于原始仓库的 `rokid/level-authoring` 分支。克隆时明确指定该分支：

```bash
git clone --branch rokid/level-authoring https://github.com/minnnpannn9585/MengMengFangXian.git CuteDefense-Rokid
cd CuteDefense-Rokid
git lfs install --local
git lfs pull
python3 Tools/Handoff/verify_checkout.py
```

该仓库为私有仓库，同伴需要已有仓库访问权限；默认 `main` 保留原始版本。

然后用 Unity Hub 以 **Unity 6000.6.0f1 / Android** 打开仓库根，等待依赖恢复、导入与编译。必须安装对应 Android Build Support、SDK/NDK 和 OpenJDK，并完成 Unity 授权。PICO MCP、Unity CLI 都是可选开发工具；没有这些工具也能使用 Unity Editor。

固定运行栈：Rokid OpenXR **3.0.3**、Unity OpenXR 1.18.0、AR Foundation 6.6.2、XR Hands 1.9.0、XRI 3.6.0、Input System 1.20.0。Rokid归档及有本地补丁的嵌入包随Git LFS/源码提供，保留当前版本；Unity官方registry依赖仍需网络或缓存。

入口是 `Assets/_Game/Scenes/START.unity`：先选章节，再选关卡。第一章「云桥水庭」开放 [1-1 至 1-4](Docs/Levels/Chapter2/Layout.md)，第二章「森林遗迹」开放 2-1 至 2-4。其中 **2-2 森林水庭**加载 [`PlayableLevels/Level_4.unity`](Assets/_Game/Scenes/PlayableLevels/Level_4.unity)，实际数据在 `Assets/_Game/Data/Level4OriginalBalance/`。第三章仍锁定。旧 `Chapter1_2`、`Chapter1_5` 保留供独立测试。

## 当前原型与制作顺序

原型包含5座固定可升级动物塔、3个可带敌操作的机关、17段有向道路、8波67个敌人。玩家使用空间指针/手势操作UI和机关，也可整体移动、旋转、缩放棋盘。

2026-12-04容易版已提高伤害、加快攻击并降低敌速；实际Editor自动策略通过8波、0漏怪、20生命通关。用户已确认兼容版本可使用；新难度的人体体验与全部手势检查边界详见验证记录。

**同伴先做 layout，确认后再深化模型、敌人数量、波次与数值。** 每关使用独立场景、独立ID、独立数据；保留原型。新场景改名不会自动继承演示profile和菜单接入，必须先读关卡手册中的集成约束。

## 仓库内容与产物

- `Assets/`：运行源码、场景、数据、模型、材质、声音与保留的旧资源。
- `Packages/`、`ThirdParty/`：固定的必需依赖与原始声明；不要把SDK当缓存删除。
- `ProjectSettings/`：已验证的Android/XR配置。
- `Docs/`、`Tools/Handoff/`：接手资料、关卡模板和只读前检。
- `Builds/`、`Reports/`：本机生成且Git忽略的构建和校验结果。缓存、录屏、本机setup状态、凭据不属于交接源码。

原型、工具、素材和第三方SDK的权利归属各自保留；此交接不将整个仓库声明为某个统一开源许可。
