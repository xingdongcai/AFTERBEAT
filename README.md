# AFTERBEAT · 水庭决斗

武侠演示场景为 `Assets/Scenes/WuxiaBossDuel.unity`。在 Unity 中打开后按 Play，少年剑客会在水庭迎战寒江客。WASD 相对锁敌镜头移动，J 或鼠标左键轻斩，K 重斩，空格闪避，按住 L 格挡。敌剑命中前 0.2 秒内起手格挡可触发弹反。朱红「危」字提示的重斩须闪避。R 可随时再战。

选择 `AFTERBEAT → Build Wuxia Boss Duel for macOS` 可生成 `Builds/WuxiaBossDuel.app`。当前版本接入 Rodin Gen-2.5 生成的少年、黑衣剑客、古枫、宫灯、战旗、山石、石阶和独立直剑。角色使用 Humanoid 重定向，宫灯使用独立发光遮罩和 Point Light。运行画面见 [macOS 实机截图](Docs/WuxiaBossDuel/Standalone.png)。

Rodin 原始参考裁图和生成任务记录位于 `Docs/WuxiaBossDuel/RodinSources/`。模型、材质、骨骼和预制体位于 `Assets/Wuxia/Resources/Wuxia/Rodin/`。Unity 菜单 `AFTERBEAT → Prepare Rodin Assets` 可重新导入，`Validate Rodin Character Poses` 可检查九类动作并输出预览。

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
