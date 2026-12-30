# PICO 选关测试包

本流程在独立工程副本中构建 `com.traecode.cutedefense.pico`。主工程仍使用 Rokid 配置。

1. 用 Unity 6000.6.0f1 打开副本，切换到 Android。保留单一 OpenXR Loader，保留 `ENABLE_PICO_OPENXR_SDK`，仅从副本的 Android Scripting Define Symbols 中移除 `USE_ROKID_OPENXR`。确认副本的构建列表启用 `START`、`Chapter1_1` 至 `Chapter1_5`、`Chapter2_1` 至 `Chapter2_4` 和 `Level_4`。菜单只展示第一、第二章各四关，旧 `Chapter1_2` 和 `Chapter1_5` 随包保留供测试。等脚本重新编译后退出 Editor。
2. 设置 `CUTE_DEFENSE_PICO_APK` 为 APK 输出绝对路径。以 `-batchmode -nographics -quit -projectPath <副本路径> -buildTarget Android -executeMethod PicoMenuBuild.Run -logFile <日志路径>` 启动 Unity。
3. 检查 APK 名称为「萌萌防线」，普通启动图标为青蛙盾牌，并且 `icon.3d.list` 和 `icon.sdf.list` 各引用两张图，顺序一致。确认原生 ABI 为 ARM64，再指定已确认的 PICO 序列号使用 `adb -s <序列号> install -r <APK>` 覆盖安装。
4. 戴上头显并完成系统边界提示。首次使用手势时允许手部追踪。至少做两次冷启动，检查 `START`、选关卡画面、透视与实际手势点击。系统可能排队处理启动请求，因此要同时核对进程和 Unity 日志。日志中的 `Passthrough requested` 表示已经发出透视请求，透视画面仍需戴机确认。

PICO 构建入口启用已有的 `OpenXRExtensionLifetime`，让传给厂商 OpenXR 桥的扩展名称保持有效。省略它时，已在 PICO OS 6.3.0 观察到 `libPxrPlatform.so` 在 `EXTHandInteraction::PostBeginSession` 内崩溃。它与透视同时启用，无需修改嵌入 SDK。

PICO OS 6 空间启动器使用分层图标。构建时复用 `Branding` 的前景和背景，并用内置 PICO SDK 生成与图层对应的轮廓资源。图层与轮廓仅写入 PICO 构建产物，普通 Android 图标作为回退。
