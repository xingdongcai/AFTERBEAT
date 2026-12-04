# 武侠模式拍点无关性验收

用户指出的公开版本确有拍点加成：旧 `FreeRhythmCombatController.ResolveAttackContact` 把 `plan.OnBeat` 用于伤害、硬直、击退和打断。本次没有把这套节奏规则改掉；它仍服务于旧节奏场景。

公开代码依据：<https://github.com/ESTHERWONGONG/AFTERBEAT/blob/da5be56fb91551439be413bed969e410fd1c6695/Assets/MidnightMusicRoom/Scripts/Runtime/FreeRhythmCombatController.cs#L624>。

## 武侠实际执行路径

`WuxiaBossDuel.Update → AdvanceCombat → TickPlayer / TickBoss → WuxiaCombatRules`。

- 武侠场景没有实例化 `FreeRhythmCombatController`，也没有启动节拍驱动器。
- 新 `WuxiaCombatRules` 只包含生命、胜负与固定伤害。没有 `OnBeat`、音频时间、BPM、完美拍或连拍参数。
- 轻斩伤害 1，第三段轻斩 2，重斩 3；轻斩动作 0.43 秒，重斩 0.83 秒；命中发生在动作约 48% 处。
- 玩家被普通招命中掉 2 血，被重招命中掉 4 血；受击硬直固定 0.22 秒，当前攻击被取消。
- Boss 普通受击播放 0.22 秒视觉反馈，不取消其前摇；这不是机械硬直。成功弹反使恢复窗口固定为 2.05 秒。
- Boss 横斩、突进、重斩前摇分别为 0.65 / 0.82 / 1.16 秒，恢复分别为 0.93 / 0.93 / 1.55 秒。
- 仍复用旧基座的纯空间工具 `AddBody / Teleport / ContainsEnemySector`。这些方法不读取时钟或拍点。
- 游戏内部以秒计时，最大子步为 1/120 秒；没有修改实际 BGM 的 BPM 或速度。

## 自动回归证据

[GameplayValidation.txt](GameplayValidation.txt) 为本轮 **PASS 93**。其中拍点对照在同一正常 `AdvanceCombat` 路径重放输入，建立一个与游戏完全分离的临时 `BeatClock`，只给测试动作标记参考拍相位。当前 JSON 的四组、每组 32 个指标已逐项比较，完全一致；真实接触相位并不相同。

| 参考 BPM | 起始相位 | 结果 |
| --- | --- | --- |
| 60 | 0.02 | 32 项伤害与时序指标一致 |
| 60 | 0.50 | 32 项伤害与时序指标一致 |
| 137 | 0.30 | 32 项伤害与时序指标一致 |
| 240 | 0.75 | 32 项伤害与时序指标一致 |

原始数值及每次实际接触相位见 [BeatIndependence.json](BeatIndependence.json)。指标包含轻重伤害、首次接触和总动作时长、Boss 视觉受击剩余时长、三招前摇/恢复的实际耗时、玩家硬直结束时刻，以及玩家攻击被取消的结果。有限子步下轻斩接触测得约 0.2083 秒、重斩约 0.4000 秒，各组完全相同。完整户外四战在 `2026-12-04T09:00:01.2851920Z` 另有 PASS 67，角色从原入口经真实桥缝、楼梯击败四敌并走到出口；它与上述固定战斗对照的范围分开。[完整路线真实输入报告](LegacyLevel/FullRunValidation.json)

## 灰盒录屏

录制使用独立启动参数，关闭 BGM、保留真实音效，暂时隐藏正式 UI 与环境装饰。测试字幕中的参考拍只供对照；它不传入战斗规则。各片段只在开始时布场，反击阶段须通过实际移动进入攻击距离，不能靠瞬移命中。

本次 [CombatReview.json](CombatReview/CombatReview.json) 记录 **11 个样本、无失败**，视频时长 **31.2221 秒**，BGM 音量为 0、音效音量为 1，48 kHz 双声道采样，音频峰值约 0.3231。它不是旧单庭院完整试玩视频，而是明确分段布场的战斗规则录制。

| 录制样本 | 实际观察 |
| --- | --- |
| 4 个 Light 拍相位 | 伤害均为 1；视觉受击反馈均约 .22 秒；实际参考接触相位约 0.063/0.263/0.530/0.804 |
| 4 个 Heavy 拍相位 | 伤害均为 3；视觉受击反馈均约 .22 秒；实际参考接触相位约 0.063/0.291/0.533/0.796 |
| Normal_Guard_Counter | 实际普通格挡提示“格”、玩家伤害 0、恢复期轻击反击伤害 1 |
| Dodge_Thrust_Counter | 玩家伤害 0，实际走回约 0.5026 米，恢复期反击伤害 1 |
| Dodge_BossSlam_Counter | 玩家伤害 0，实际走回约 0.5739 米，恢复期反击伤害 1；采用当前独立 BossSlam 原片与 .65 接触映射 |

画面帧观测的轻击忙碌时长为 0.4330–0.4335 秒，重击为 0.8333–0.8370 秒，轻微差异来自实际渲染帧观测；固定子步的数值回归单独比较动作时序。Boss 普通受击的 .22 秒是视觉反馈，不误写为打断 Boss 前摇的机械硬直。

[最新灰盒视频](CombatReview/Wuxia-Beat-Independent-Review.mp4)、[实录音轨](CombatReview/MixedSFX.wav)、[逐样本 CSV](CombatReview/CombatMeasurements.csv) 与源码 SHA 清单位于同目录。源码清单应对应本次录制实际版本；历史单庭院 build、旧录像和已标记 superseded 的 ReleaseVerification 不替代当前户外版本的发行验收。
