# Rokid 环境、构建与设备验证

## 当前已验证基线

目标套装是 **Rokid AR Studio：Station Pro ＋ Max Pro**。原型已在 Station Pro、YodaOS 固件 `3.30.003-20250120-800201`、OpenXR Runtime **3.0.2** 上完成实际运行，用户确认兼容版本可以使用。该结论不自动覆盖其它眼镜、主机或固件组合。

工程固定 Unity **6000.6.0f1** 与官方 Rokid OpenXR SDK **3.0.3**，同时使用 AR Foundation 6.6.2、Unity OpenXR 1.18.0、XR Hands 1.9.0、XRI 3.6.0、Input System 1.20.0。SDK 从 [工程内原始归档](../ThirdParty/Rokid/com.rokid.openxr-3.0.3.tgz)恢复，依赖路径见 [manifest](../Packages/manifest.json)。

不要直接更新到 Rokid SDK 4.0.2：本机实测该版本初始化时强制查询当前 Runtime 不支持的 `xrOpenCameraPreview2`，随后原生崩溃。3.0.3 的托管 Runtime 代码与所需导出接口兼容，换用同代原生桥后恢复运行。版本选择基于该套设备的真实结果，不表示所有设备都应降级。

## 已提交的 XR 配置

配置代码集中在 [RokidProjectSetup](../Assets/_Game/Editor/XR/RokidProjectSetup.cs)。它没有注册一次性 Unity 菜单，也不会重建关卡。

- Android：IL2CPP、ARM64、最低 API 29、目标 API 34、GLES3、Portrait，关闭 optimized frame pacing。
- 只有一个 Android XR Loader：Unity OpenXR。
- 启用 Rokid OpenXR Support、Rokid Controller Profile、Rokid HandTracking Profile、Rokid Hand Tracking Aim、Rokid ARFoundation Support、Unity Hand Tracking Subsystem。
- 保留现有手动 XR 启动，由 [VRPointerInput.Bootstrap](../Assets/_Game/Scripts/VR/VRPointerInput.cs)负责；不要同时打开一套未经验证的自动初始化。
- 使用 `USE_ROKID_OPENXR`，不启用 PICO 原生 XR 模式及 PICO Interaction Pack。部分 PICO Editor 编译类型仍保留，不等于 PICO 运行功能开启。
- 保留通用 XRI Rig；现有 `NearFarInteractor` 的手部／控制器层级命名参与输入发现，不随意重命名。
- 手势动作的 ID／GUID 保留，将原 `MetaAimHand` 设备绑定转换为 `RokidAimHand`。
- 菜单与棋盘等待有效头部位置、旋转后再放置；主菜单按双眼实际投影交集缩放并固定在世界中，不持续跟随头部。

## PICO 兼容隔离必须保留

本工程仍嵌入 PICO 包，因为已有工具与部分编译类型依赖它们。当前运行路径通过以下措施与 PICO 原生环境隔离：

1. START 中移除 PICO 原生 Behaviour，清空 [PicoRuntimeHandGate](../Assets/_Game/Scripts/VR/PicoRuntimeHandGate.cs) 的旧引用；Rokid 构建不会再次启用它们。
2. 关闭 Spatial Adapter、PICO OpenXR Feature、PICO 控制器／透视功能，以及针对 PICO/Swan 原生桥的旧扩展生命周期补丁。
3. [PXR_Loader](../Packages/com.bytedance.pico.xr/Runtime/Scripts/PXR_Loader.cs) 的 `RuntimeLoadPicoPlugin` 入口带 `!USE_ROKID_OPENXR` 编译条件，防止它在启动前直接调用 PICO native。替换整个 SDK 时不能丢失此修改。
4. 构建回调排除当前启用的 PICO Android native／Java 插件，保留托管 DLL 的编译类型；不能把所有 PluginImporter 一概排除，否则会缺少托管类型。
5. 在生成的 Gradle 工程加入 Gson 2.10.1。Rokid Android 插件实际引用它，不能依赖被排除的旧 PICO jar 偶然提供该库。

日常新增 layout 不需要改这些平台配置。任何 SDK、XR Feature、启动入口或插件排除规则改动都应单独验证，不混入关卡场景提交。

## 从源码构建

先完成[首次拉取与工具链安装](Getting-Started.md)，并运行 `python3 Tools/Handoff/verify_checkout.py`。若只是制作 layout，先使用已提交的配置，不必重复运行 Configure。

需要重新应用配置时，在空闲的 Android Editor 中显式执行：

1. `CuteDefense.EditorXR.RokidProjectSetup.Configure`
2. 等待脚本重载。
3. `CuteDefense.EditorXR.RokidProjectSetup.Verify`
4. `CuteDefense.EditorXR.RokidProjectSetup.Build`

命令行可使用本地 Unity Editor，项目路径保持为当前目录：

```bash
mkdir -p Logs
"$CUTE_DEFENSE_UNITY_EDITOR" -batchmode -nographics -quit -projectPath . -buildTarget Android \
  -executeMethod CuteDefense.EditorXR.RokidProjectSetup.Configure -logFile Logs/rokid-configure.log

"$CUTE_DEFENSE_UNITY_EDITOR" -batchmode -nographics -quit -projectPath . -buildTarget Android \
  -executeMethod CuteDefense.EditorXR.RokidProjectSetup.Build -logFile Logs/rokid-build.log
```

也可以在 Unity 的 Android Build Profile 中使用当前场景列表构建；原生插件隔离回调对匹配 Rokid 配置的 Android 构建生效。显式 Build 方法会先执行 Verify，推荐用它记录交付证据。

默认输出均在仓库内的忽略目录：

| 路径 | 内容 |
| --- | --- |
| `Builds/Rokid/CuteDefense-Rokid-ARStudio.apk` | Android Development APK |
| `Builds/Rokid/configuration.json` | Feature、手势／启动配置、构建场景、原生排除项与校验问题 |
| `Builds/Rokid/android-build.json` | 实际 BuildReport 的结果、错误、警告、耗时与输出路径 |
| `Reports/Level4Easy/` | `RunEasyBalanceActive` 的真实 Editor Play 证据 |

当前场景顺序以 [EditorBuildSettings](../ProjectSettings/EditorBuildSettings.asset) 为准。`START` 和菜单链接的 `Chapter1_1`、`Level_4`、`Chapter1_3`、`Chapter1_4` 必须启用；旧 `Chapter1_2`、`Chapter1_5` 可单独开启测试。添加关卡前先按[关卡制作流程](Level-Authoring.md)评审。

## 安装到指定设备

ADB 来自 Android SDK platform-tools。保持 Station Pro 开机，按该固件支持的方式打开调试并在设备上允许当前电脑。若设置入口不同，以设备当前界面和官方说明为准，不把普通 Android 菜单路径当作所有 Rokid 固件的保证。

```bash
adb devices -l
adb -s <STATION_PRO_SERIAL> shell getprop ro.build.fingerprint
adb -s <STATION_PRO_SERIAL> shell dumpsys package com.rokid.openxr.runtime
adb -s <STATION_PRO_SERIAL> install --no-incremental -r Builds/Rokid/CuteDefense-Rokid-ARStudio.apk
adb -s <STATION_PRO_SERIAL> shell am start -W -n com.traecode.cutedefense/com.unity3d.player.UnityPlayerActivity
adb -s <STATION_PRO_SERIAL> shell pidof com.traecode.cutedefense
```

先看设备列表，确认目标型号，再填该 Station Pro 的序列号；不要在多设备环境执行无 `-s` 的安装。当前包名是 `com.traecode.cutedefense`，沿用应用名 `easy`。`-r` 用于保留数据的覆盖安装；若签名冲突，先检查包和签名，不自动卸载或清空用户数据。

“Install Success”和 `am start` 的“Status: ok”只证明安装与启动请求被接受。先前有测试包在收到成功状态后数秒崩溃，因此必须继续检查进程、前台 Activity、日志和眼镜内画面。

## 实机验收范围

正确连接并佩戴 Max Pro 后，核对下列实际结果：

- 冷启动后持续运行，XR 会话进入可见／聚焦状态。
- 日志出现 `[XR placement] Tracked head ready`，菜单完整落在双眼视口中；头部移动时内容的空间关系稳定。
- XR Hands 子系统实际运行，单／双手、捏合点按、UI 与机关操作、追踪丢失恢复正常。
- 进入森林水庭，预览、开波、升级、机关操作、结算、重开与回菜单可用。
- 检查文字大小、射线可读性、帧率与温度；不要只用编辑器截图替代眼镜体验。

`Waiting for tracked head position and rotation` 在眼镜未连接／未佩戴、追踪未就绪时是等待状态。先确认硬件和权限；不能为了跳过等待而固定一个假姿态，也不能将进程存活等同于追踪有效。日志中的 `handSubsystems=1` 指一个 XR Hands 子系统，并不表示只有一只手。

需要取日志时限定到本应用 PID；不要清空全设备日志或收集无关应用数据。截图、录像和构建证据保存在本地忽略目录，进入仓库或对外分享前先检查是否含个人或环境信息。

## 已知验证边界

森林水庭容易版在实际 Editor Play 中通过 8 波、67 敌、0 漏怪、20 剩余生命；用户确认兼容原型可在 Rokid 使用。自动操作策略的成功不代表任意新 layout 已平衡，也不代表每个新模型都满足显示与性能要求。伙伴完成 layout 后仍需按独立交付规范验证连通、射界、操作时机，再由后续阶段细化模型和敌人数值。

第三方 SDK 与素材保留各自的来源和许可声明。本仓库的协作权限不自动授予第三方资产的重新许可权；不要批量替换或删除这些声明。
