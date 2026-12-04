# 《照夜》水庭音频交接

这套音效针对当前武侠水庭决斗。30 类音效、70 个变化版本，以及水声、风声、枫叶三条立体声环境循环；全部由本工程的确定性合成脚本原创生成，未使用第三方录音包。实际音色可用下方试听文件审阅，今后也能单独替换任一 WAV 或配置中的 AudioClip。

- 试听：`Wuxia_SFX_Preview.wav`（约 24 秒）。对应时间与声音名称见 `audio-manifest.json` 的 `preview_timeline`。
- 标题原曲与用户新提供的探索/战斗配对已接入，原文件归档在 `MusicSources/`。过渡试听：`Aligned_Music_Preview.wav`（22 秒，第 6–10 秒渐变，截自两曲同一进度）。
- `BattleVariationPrompt.txt` 保留为之后制作同主题变奏的参考；当前战斗曲已提供。
- 早期原创作方向保留在 `SunoPrompts.txt`；继续变奏应以实际原曲速度、旋律与调式为准。
- Unity 配置：`Assets/Wuxia/Resources/Wuxia/Audio/WuxiaAudioProfile.asset`。
- 主对话机器可读交接：`Docs/WuxiaBossDuel/AudioHandoff.json`。

## 已连接的战斗声音

| 事件 | 音效 | 触发时机 |
| --- | --- | --- |
| 轻斩、重斩 | SlashLight / SlashHeavy | 动作起手；挥空也有破风声 |
| 敌方横斩、突进、重斩 | EnemySlash / EnemyThrust / EnemyHeavy | 前摇结束，进入攻击段 |
| 玩家轻击、重击命中 | HitLight / HitHeavy | 扇形命中判定成功，只响一次 |
| 起手格挡 | GuardRaise | 未格挡切换到格挡时 |
| 普通拼刀格挡 | BladeClash | 敌剑命中持续格挡 |
| 完美弹反 | PerfectParry | 原有 0.2 秒弹反窗口命中 |
| 危险重斩破防 | GuardBreak | 持盾/架剑状态被破势重斩命中 |
| 闪避与落脚 | Dodge / DodgeLand | 闪避开始与结束 |
| 双方移动 | StepWater / StepStone | 实际移动累计 0.78 米；水区与原水纹逻辑一致 |
| 预警 | AttackWarning / DangerWarning | 敌人进入普通/危险招式前摇 |
| 受击与濒危 | Hurt / LowHealth | 伤害发生；血量 ≤ 3 时每 1.35 秒低音心跳 |
| 死亡、胜负 | PlayerDeath / BossDeath / Victory / Defeat | 首次进入胜负状态 |
| 开场、再战 | DuelStart / Restart | 开始或重置一局 |

这次音效接入不增加新的拼刀判定规则。拼刀声跟随现有格挡和弹反结果，不会在两把剑尚未命中时凭视觉距离播放。后续主玩法若扩展动作，只需在实际接触点使用对应事件。

## 音乐接入

`titleMusic` 继续使用《Mist Courtyard Duel》，来源和处理记录见 `MusicSources/MistCourtyard_Preparation.json`。导入资源为 `Music/MistCourtyard_Title_Exploration.wav`，48 kHz 立体声、约 203.79 秒，Unity 构建采用流式 Vorbis。标题原曲实测 -20 LUFS / -6.90 dBTP，保留原动态、速度与音高。

当前地图的 `explorationMusic` 绑定用户提供的 `fadeinwav(1).m4a` 派生资源 `Music/WaterCourt_Aligned_FadeIn.wav`；`battleMusic` 绑定 `battlemusic(1).m4a` 派生资源 `Music/WaterCourt_Aligned_Battle.wav`。用户明确两曲从起点对齐；二者解码后均为 9,874,368 帧、48 kHz 立体声、205.716 秒。共同降低 3.64 dB，保留原相对响度、共同起点、全部样本和时长；只在相同边界加 5 ms 防点击包络，不分别裁剪或变速。详细来源/哈希/11 种混音比例峰值检查见 `MusicSources/AlignedPair_Preparation.json`。二者是完整混音，采用交叉淡化，不作两首满音量相加。

配置 `synchronizeExplorationAndBattle = true` 时，配对使用独立的两个音乐源，在同一 DSP 时刻从零开始。未被听到的一曲保持静音播放；切换战斗状态只改变音量，不重头或异步 seek。两曲必须同采样率、同样本数；不满足时使用普通交叉淡化路径。配对曲采用 Compressed In Memory 并预载，以便同时调度；标题/结果沿用另两个声源，因此 `MusicSourceCount = 4`。离开该音乐组后，配对淡至零才整体停止，完整卸载全部停止。

新局 `BeginDuel` 进入 `Exploration`，遇敌调用 `SetCombatEngaged(true)`，本配置 `combatFadeInSeconds = 4` 秒平滑切到战斗曲。脱战调用 `SetCombatEngaged(false)`，持续 `combatExitHoldSeconds = 4` 秒后，再用 `combatFadeOutSeconds = 4` 秒切回探索。中间采用等功率曲线以减少音量凹陷；重新交战取消等待。当前单 Boss 的遭遇锁定由主控管理，停止按攻击键不等于脱战。多遭遇地图可在真实遭遇解除时调用 false；地图转换则由关卡管理决定主题。胜败、返回标题及新局均取消退出等待。音乐不参与战斗判定计时。

`victoryMusic` / `defeatMusic` 仍可选，空槽位会淡出配乐，独立胜负音效照常播放。如果以后配置缺少战斗曲，仍保留继续探索曲的回退。旧 `WaterCourt.wav` 不自动播放。

标题、探索和战斗曲循环，胜负曲单次播放。标题不会因暂停游戏世界而降低音乐音量；只有处于 Battle 时暂停才将音乐降到 25%。弹反等事件的短暂音乐压低保留，环境和 UI 音量逻辑保持独立。

音量由配置提供基础混音：主音量 0.8、音效 0.8、音乐 0.4、环境 0.12、UI 0.55。后续设置菜单调用 `SetVolumes` 的五个值是 0–1 乘数，可持久化到 UI 的设置存储。

## 环境混音调整（2026-12-04）

针对水声/瀑布感过响，三条全局循环改为分层音量：水 0.32、风 0.45、叶 0.20，再乘环境总线。原先三层同电平叠加，默认探索环境合成实测 -29.91 LUFS，接近音乐的输出响度；调整后 -49.34 LUFS，降低 19.43 LU。背景保持轻微流动，音乐与拼刀等短促事件更突出。

水、风、叶分别增加 2600 / 750 / 4200 Hz 二阶低通，去掉持续高频嘶声；按周期稳态过滤，保留无静音段循环，且不重新归一化抬高噪声。战斗环境乘 0.55（额外 -5.19 dB），标题/胜败乘 0.20，暂停玩法乘 0.25。状态切换用约 0.5 秒的平滑衰减进入新电平；设置里的静音仍立即生效。音乐配对时钟、淡入淡出及 70 个短音效资源不变。

测量和循环接缝检查见 `AmbienceBalance.json`。这是默认配置、各用户滑杆为 1 时的数字混音测量；最终设备响度仍取决于系统/耳机音量。执行对话已刷新 Unity 并完成本次 Play 验证，94 项全部通过，包含新增环境分层、独立滑杆和状态过渡检查。音频源码冻结，等待执行对话打入下一构建；旧版本不包含此均衡。

## UI 接口

```csharp
// audio 为已 Initialize 的 WuxiaAudio；当前主控制器通过 game.Audio 暴露它。
audio.Play(DuelCue.UiHover);   // 焦点进入时一次
audio.Play(DuelCue.UiConfirm); // 确认点击
audio.Play(DuelCue.UiCancel);  // 取消/返回

audio.Play(DuelCue.PauseOpen);
audio.SetPaused(true);
// 主控制器负责暂停玩法、管理 Time.timeScale。

audio.SetPaused(false);
audio.Play(DuelCue.PauseClose);

// 返回标题：清除残留心跳、受击、结算声音，保留触发返回的 UI 确认音。
audio.ResetDuelEffects();
audio.SetMusic(WuxiaMusicState.Title);

audio.BeginDuel(false); // 新开局：探索音乐
audio.BeginDuel(true);  // 再战：重置遭遇并进入探索
audio.SetCombatEngaged(true);  // 遭遇开始
audio.SetCombatEngaged(false); // 遭遇解除，延时平滑回探索
audio.EndDuel(won);     // 胜负切换时只调用一次
audio.SetVolumes(master, effects, music, ambience, ui);
```

UI 音效接口已由主对话接入标题、暂停与设置按钮。`Time.timeScale == 0` 也会暂停战斗声部；Battle 音乐和环境降低音量，标题音乐保持设定音量，UI 声音使用预留的 4 个声部。另有 16 个战斗声部，优先级保证脚步不会抢断弹反。所有音效选择避免紧邻重复版本，并通过冷却抑制同一接触重复触发。

`ResetDuelEffects` 只清理战斗声部、心跳和战斗冷却，保留正在播放的 UI 声音及其冷却，确保开始、再战、返回标题的确认音能自然结束。完整禁用或卸载音频对象时，`OnDisable` 仍会停止所有声部，包括 UI、音乐与环境。

## 验证与重生成

`OfflineValidation.json` 记录初版 73 个 WAV 的格式、峰值、均方根、哈希及环境循环接缝检查；本次三条环境 WAV 的更新记录以 `AmbienceBalance.json` 为准。70 个短音效首尾归零；导入关闭归一化，保留设计的响度关系。

Unity 菜单 `AFTERBEAT → Audio → Validate Audio Bank` 检查资源完整性和音频数据。`Validate Audio in Play Mode` 检查实际加载、变体、去重、声部限制、暂停与 UI、返回标题清理、胜负状态、静音、音乐切换、空槽位和销毁清理，输出 `UnityValidation.txt`。当前由主对话统一调度 Unity，避免同时切场景或构建。

```sh
python3 -m venv /tmp/afterbeat-audio-venv
/tmp/afterbeat-audio-venv/bin/pip install numpy scipy
/tmp/afterbeat-audio-venv/bin/python Tools/Audio/generate_wuxia_audio.py
```

重生成默认保留配置中的手工音量和音乐绑定。只有显式添加 `--write-profile` 才重建配置并清空音乐槽位。资源为 48 kHz / 16-bit PCM：短音效单声道，环境立体声。环境音使用 12 秒首尾交叠循环，控制器轻微左右声像跟随镜头位置。

音乐处理可复现：`/tmp/afterbeat-audio-venv/bin/python Tools/Audio/prepare_mist_courtyard.py Docs/WuxiaAudio/MusicSources/MistCourtyardDuel_Original.m4a`。该命令保留归档原文件，不修改音频配置绑定。

配对音乐处理可复现：`/tmp/afterbeat-audio-venv/bin/python Tools/Audio/prepare_aligned_battle.py Docs/WuxiaAudio/MusicSources/Aligned_FadeIn_Original.m4a Docs/WuxiaAudio/MusicSources/Aligned_Battle_Original.m4a`。
