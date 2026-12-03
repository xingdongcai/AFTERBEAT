# 照夜 · 序章「水庭问剑」

基于 AFTERBEAT 自由战斗基座制作的独立 3D 武侠 Boss 战演示。用 Unity 6000.6.12f1 打开 `Assets/Scenes/WuxiaBossDuel.unity`，按 Play 后从标题选择「开始游戏」。少年沈照在水庭迎战寒江客，攻击、闪避和格挡使用游戏时间，与音乐节拍无关。原教学、节奏与自由战斗场景保留。

| 操作 | 实际绑定 |
| --- | --- |
| 移动 | WASD，相对锁敌镜头 |
| 轻斩 / 三连 | J / 鼠标左键 |
| 重斩 | K / 鼠标右键 |
| 格挡 / 弹反 | L / 左 Shift，接触前 0.2 秒内起手为弹反 |
| 闪避 | 空格，0.65 秒冷却 |
| 暂停 / 返回 | Esc |
| 再战 | R，或结果页「重新挑战」 |

寒江客有横斩、突进斩、破势重斩三招。金白预警可格挡/弹反，朱红「危」提示必须闪避。标题含操作指南、江湖旧事与退出确认；暂停含继续、指南、五路音量与返回标题确认。音量设置会保存。

选择 Unity 菜单 `AFTERBEAT → Build Wuxia Boss Duel for macOS` 生成 `Builds/WuxiaBossDuel.app`。实际运行截图与验收记录位于 `Docs/WuxiaBossDuel/`。

模型逐件由 Rodin 生成：少年、Boss、独立直剑、古枫、宫灯、战旗、三种山石、石阶，共十类预制体。角色采用 Humanoid 重定向十类动作，剑挂在右手，留有腰侧剑鞘挂点。浅水、青石庭、天光、真实宫灯点光、雾与剑迹均在 Unity 中实时渲染。全部来源及许可记录见 [AssetProvenance.md](Docs/WuxiaBossDuel/AssetProvenance.md)。

音效包含 30 类 / 70 个变体和 3 条环境循环，预留标题、战斗、胜利、失败四个音乐槽。按音效对话的要求，Suno 背景音乐等待用户提供，当前不播放替代曲；词包见 `Docs/WuxiaAudio/SunoPrompts.txt`。

可复跑的 Unity 菜单：`Validate Duel in Play Mode`、`Validate Rodin Character Poses`、`Validate Wuxia VFX (Isolated Preview)`、`Audio/Validate Audio in Play Mode`、`Validate Zhaoye UI Resources`。`Prepare Rodin Assets` 重建模型与动作，`Prepare Rodin Animations` 只重建动作。预览使用独立场景，手动同帧蒙皮渲染启用了矩阵重算，避免旧姿态缓存。

## 午夜音乐室 · 基础灰盒

Unity 6000.6.10f1 / URP / 本地桌面原型。

完整流程打开 `Assets/Scenes/Opening.unity`，按 Play：六幕前情→标题→教学→关卡1。正式动画尚未制作，当前使用可跳过的漫画分镜占位。原 `MidnightMusicRoom.unity` 保留作直接地基检验。游戏场景在 Play 时生成占位环境和角色。

- WASD／方向键：踩拍移动一格；目标格有敌人时原地转向挥槌。
- 空格：原地大跳躲低扫。普通移动跳步不免疫伤害。
- R：恢复满血、敌人和节拍，重开。
- Esc：暂停／继续。F1（部分Mac需Fn＋F1）：调试格线。

默认100 BPM、4/4拍、前后各120ms判定。玩家10血，木槌伤害1，普通布偶2血，低扫布偶3血，低扫伤害2；无自动回血。

`Assets/MidnightMusicRoom/Config/` 内有音乐、Camera与地图配置。改参数前先退出Play。Camera跟随独立地面目标，模型替换请保留Girl_GridRoot、Doll_格子逻辑根和地面目标，只替换视觉子层。

木纹地板按最新要求采用交错明暗格，两组逐拍交换。当前L形地形是临时测试场。水平巡逻、精英与Boss还处于方案阶段，当前可玩行为是靠近与预告低扫。

双击 `Tools/RunCoreChecks.command` 可复查11组纯逻辑检验。完整操作表与36拍通关路线在工程上一级的《基础地基检验说明.md》，模型／音乐／地图资料也在同级 outputs 目录。
