# 1-1 可玩样板独立验收（08-V）

主Agent串行执行 Unity 6000.6.0f1 原生batch，保持图形设备，不加-nographics或-quit：

    Unity -batchmode -projectPath '<实际工程根>' -executeMethod Chapter1CompactSampleChecks.Run -logFile '<verification>/unity.log'

完成自行Exit(code)。仅Chapter1_1，不构建/保存场景，不注册菜单。真实Button UnityEvent检查不等于XR手柄/手势验收。

验收门槛：原Level4旋转原件mesh/铜边/原Y与端件、固定.62板宽；两正交分支后汇唯一目标且无第三路；固定塔根入口拒升级/退款；initialB→亲手A、占桥/预留/尾清拒转、同档连续接纳、动作/恢复/满桥在W等且无预留、源门满候发；第三段有限A组尾清后≥8秒，下一组按时间和源门容量继续，绝不无限等正确B；真实三段教学、自然战斗胜负、重开复位。普通兵碰撞/铜边净空/队形/命中单列实测，名义.01单侧余量不等于通过。禁止改HP/战斗参数/攻击开关/搬敌/绕gate。

连续原始PNG按游戏时间10fps，timeScale=1；每样本JSONL记录frameCount/time/敌位置HP/road/波次/M1/源门。只录一次正确教学通关，失败和重开可短检查。临时相机不保存。原速编码使用ffmpeg输入10fps；若加快输出，必须披露倍速并保留原始帧与时序。证据输出为 ../SetupEvidence/chapter1-playable-sample-20261027/verification/<run>/。

代码交付≠编译；Edit≠Play/扫掠/碰撞；截图需实际查看；未出现状态为not_observed，保留失败报告，不能继承旧全章pass。退出恢复进度PlayerPrefs和Time/画质设置。以生成报告实际结果为准。

首版交付时状态（历史）：08-V源码首版已与S/R接口静态对照（原件六移动件、固定gear/2.18轴、10道路、容量3、A北/B东、有限8秒窗）。该首版交付时尚未编译/Play；后续实际Build/Play已由主Agent执行，最新结论以主Agent在SetupEvidence/chapter1-playable-sample-20261027/main/保存的最终review为准，勿将本历史说明当当前运行状态。Run先读Level4六件原mesh基线，再打开新Chapter1_1进入Play；正确策略期望配置实际出生16敌。录制采用captureDeltaTime=.02、timeScale=1，游戏时间10fps采样；墙钟运行速度可以不同。碰撞/支持若失败，保留report与前序帧，不放宽标准制造pass。

原速合成（主Agent在run/correct-play目录执行；若需短片用另一个输出注明倍速）：

    ffmpeg -framerate 10 -i frames/%06d.png -c:v libx264 -pix_fmt yuv420p correct-play-1x.mp4

关键输出：report.json、events.jsonl、correct-play/frames.jsonl、capture-settings.json、frames/*.png、screenshots/*.png、negative-samples.jsonl。report.json中scope明示证据边界。检查不保存场景；场景与Level4原文件SHA退出复核。
