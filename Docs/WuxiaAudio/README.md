# 《照夜》水庭音频交接

这套音效针对当前武侠水庭决斗。30 类音效、70 个变化版本，以及水声、风声、枫叶三条立体声环境循环；全部由本工程的确定性合成脚本原创生成，未使用第三方录音包。实际音色可用下方试听文件审阅，今后也能单独替换任一 WAV 或配置中的 AudioClip。

- 试听：`Wuxia_SFX_Preview.wav`（约 24 秒）。对应时间与声音名称见 `audio-manifest.json` 的 `preview_timeline`。
- Suno 词包：`SunoPrompts.txt`。先做「水庭问剑」这一首即可。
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

四个槽位 `titleMusic`、`battleMusic`、`victoryMusic`、`defeatMusic` 有意留空。收到用户的曲子后，把音频导入 Assets，再拖入配置对应字段即可；只有一首时先放 `battleMusic`，标题也可引用同一首。旧 `WaterCourt.wav` 保留，但不自动播放。

标题和战斗曲循环播放，胜负曲播放一次。切换默认交叉淡化 1.2 秒，空槽位平滑淡出，音乐不会参与动作计时。生成曲目的首尾需试听后裁切成适合循环的素材，不能把提示词中的 “loop” 当作已经处理好的循环点。

音量由配置提供基础混音：主音量 0.8、音效 0.8、音乐 0.4、环境 0.22、UI 0.55。后续设置菜单调用 `SetVolumes` 的五个值是 0–1 乘数，可持久化到 UI 的设置存储。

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

// 返回标题：清除残留心跳、受击、结算声音，不播放再战提示。
audio.ResetDuelEffects();
audio.SetMusic(WuxiaMusicState.Title);

audio.BeginDuel(false); // 新开局
audio.BeginDuel(true);  // 再战
audio.EndDuel(won);     // 胜负切换时只调用一次
audio.SetVolumes(master, effects, music, ambience, ui);
```

UI 音效资源和接口均已就绪，实际标题、暂停与设置按钮由 UI/主对话集成。`Time.timeScale == 0` 也会暂停战斗声部；音乐和环境保持低音量，UI 声音使用预留的 4 个声部。另有 16 个战斗声部，优先级保证脚步不会抢断弹反。所有音效选择避免紧邻重复版本，并通过冷却抑制同一接触重复触发。

## 验证与重生成

`OfflineValidation.json` 记录 73 个 WAV 的格式、峰值、均方根、哈希及环境循环接缝检查。70 个短音效首尾归零；导入关闭归一化，保留设计的响度关系。

Unity 菜单 `AFTERBEAT → Audio → Validate Audio Bank` 检查资源完整性和音频数据。`Validate Audio in Play Mode` 检查实际加载、变体、去重、声部限制、暂停与 UI、返回标题清理、胜负状态、静音、音乐切换、空槽位和销毁清理，输出 `UnityValidation.txt`。当前由主对话统一调度 Unity，避免同时切场景或构建。

```sh
python3 -m venv /tmp/afterbeat-audio-venv
/tmp/afterbeat-audio-venv/bin/pip install numpy scipy
/tmp/afterbeat-audio-venv/bin/python Tools/Audio/generate_wuxia_audio.py
```

重生成默认保留配置中的手工音量和音乐绑定。只有显式添加 `--write-profile` 才重建配置并清空音乐槽位。资源为 48 kHz / 16-bit PCM：短音效单声道，环境立体声。环境音使用 12 秒首尾交叠循环，控制器轻微左右声像跟随镜头位置。
