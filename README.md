# 照夜 · 序章「水庭问剑」

基于 AFTERBEAT 自由战斗基座制作的独立 3D 武侠关卡。用 Unity 6000.6.12f1 打开 `Assets/Scenes/WuxiaBossDuel.unity`，按 Play 后从标题选择「开始游戏」。复用原关卡的入口、长路、断桥、上下层石阶、水庭与出口；户外版本移除原高墙、屋顶和室内柱。少年沈照依次迎战庭前剑客、两名守卫与寒江客。攻击、闪避和格挡使用游戏时间，与音乐节拍无关。原教学、节奏与自由战斗场景保留。

| 操作 | 实际绑定 |
| --- | --- |
| 移动 | WASD，相对跟随镜头；正常走动朝移动方向 |
| 轻斩 / 三连 | J / 鼠标左键 |
| 重斩 | K / 鼠标右键 |
| 格挡 / 弹反 | L / 左 Shift，接触前 0.2 秒内起手为弹反 |
| 闪避 | 空格，0.65 秒冷却 |
| 暂停 / 返回 | Esc |
| 再战 | R，或结果页「重新挑战」；途中/死亡回最近歇脚点，通关后从入口重开 |

靠近当前敌人 4.8 米或首次命中后进入交战。四名敌人的生命依次为 9 / 12 / 18 / 36；对应敌人被击败后开门。断桥保留原来的真实缝隙，用空格闪避跨过；两处歇脚点经过后恢复生命并记录重试位置。寒江客有横斩、突进斩、下劈砸地三招，朱红「危」提示必须闪避。击败寒江客只打开出口，实际走过庭后门才通关。标题含操作指南、江湖旧事与退出确认；暂停含继续、指南、五路音量与返回标题确认。音量设置会保存。

选择 Unity 菜单 `AFTERBEAT → Build Wuxia Boss Duel for macOS` 生成 `Builds/WuxiaBossDuel.app`。实际运行截图与验收记录位于 `Docs/WuxiaBossDuel/`。

人物、独立武器与环境道具使用真实 Rodin 资产。待机/正常步行来自 Rodin 官方原片 human_000093 / human_000089；剑术、防御与其他动作来自 KayKit、Quaternius 的 CC0 动画。下劈使用 Quaternius `Sword_Regular_C` 原片，保留该攻击自身的短小腾空，不给待机和走路添加程序跳动。浅水使用 MatrixRex 的 MIT 开源 Uber Stylized Water 原 Shader 与法线。户外美术以 [块面风格参考图](Docs/WuxiaBossDuel/OutdoorArtDirection/01-Outdoor-Block-Painterly-Reference.png) 为设计依据，已完成对应户外贴图与实际场景复核；该参考图不是实机截图。浅水沿岸使用原材质深度渐隐，环境反射采用一次捕获的128px Cubemap。来源及许可见 [AssetProvenance.md](Docs/WuxiaBossDuel/AssetProvenance.md)。

音效包含 30 类 / 70 个变体和 3 条环境循环。标题使用用户提供的《Mist Courtyard Duel》；探索与战斗使用用户提供的 `fadeinwav` / `battlemusic` 配对曲目。两轨从同一 DSP 时刻启动，静音伙伴持续推进；进战/回探索均用 4 秒渐变，脱战等待 4 秒。遇敌不会把战斗曲从头重播。环境水声已重新分层降噪并降低总电平；标题、战斗与暂停采用平滑的环境声衰减，独立音频验收通过 94 项。

武侠伤害独立于节拍：`WuxiaCombatRules` 不读取 OnBeat/BPM，轻斩 1、第三段轻斩 2、重斩 3，硬直与招式计时使用秒。对照数据见 `Docs/WuxiaBossDuel/BeatIndependence.json`；关 BGM、保留音效的实机录屏见 [灰盒战斗验收](Docs/WuxiaBossDuel/CombatReview/Wuxia-Beat-Independent-Review.mp4)。原节奏模式保持原规则。

Rodin Walking 已提取根位移，修复每循环约 1.8 米跳回。步行按真实移动距离连续采样，保持转向步相；收步复用原 Walking 与标准镜像姿态，最多延续 0.30 秒 / 0.27 米，战斗输入可立即打断。当前 [实机行走录像](Docs/WuxiaBossDuel/WalkingReview/Wuxia-Walking-Review.mp4) 实测主要停步最多延续 18 厘米、约 0.22 秒，无左右脚反接或大跳。保留原步行较宽的停姿，重新起步仍有少量可见的重定向融合脚滑；具体范围见 [行走验收](Docs/WuxiaBossDuel/WalkingReview/RuntimeReview.md)。

可复跑的 Unity 菜单：`Validate Wuxia Legacy Level` 检查碰撞、门与检查点；`Validate Wuxia Legacy Full Run` 通过真实输入完成四战和全路线（不改血、不直接清敌、不沿路瞬移）；另有 `Validate Duel in Play Mode`、`Validate Rodin Character Poses`、`Validate Wuxia VFX (Isolated Preview)`、`Audio/Validate Audio in Play Mode`、`Validate Zhaoye UI Resources`。`Bake Wuxia Legacy Level` 重新导出旧地形；`Prepare Rodin Animations` 重建原片重定向资源。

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
