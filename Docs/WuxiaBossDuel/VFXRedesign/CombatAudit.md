# 水庭决斗：动作与特效资源审计

审计日期：2026-12-04。范围为现行 `Assets/Scenes/WuxiaBossDuel.unity` 与 `Assets/Wuxia/`。本报告为平面设计阶段的只读审计；没有替换运行资源、修改战斗参数或重新运行 Unity。代码行号以本次读取时为准，同项目其他工作仍在进行。

## 已读取的证据

- 场景只序列化 `WuxiaBossDuel_Runtime`，人物、场景、镜头与特效由运行时代码创建：`Assets/Scenes/WuxiaBossDuel.unity:122`、`Assets/Wuxia/WuxiaBossDuel.cs:23`。
- 核心代码：`WuxiaBossDuel.cs`、`WuxiaBossDuel.Presentation.cs`、`DuelFighter.cs`、`DuelArt.cs`、`RodinFighterVisual.cs`、`Editor/RodinAnimationSetup.cs`。
- 对照证据：`Docs/WuxiaBossDuel/Standalone.png`、`RodinPoses/Hero_Light.png`、`RodinPoses/Boss_Heavy.png`；原有验证文件为 `GameplayValidation.txt` 和 `RodinPoses/Validation.txt`。
- 通用依赖：`Assets/MidnightMusicRoom/Scripts/Runtime/RearFollowCameraRig.cs`、`Scripts/Environment/Palette.cs`、`Scripts/Core/FreeCombatRules.cs`。

## 现有资源及节点

| 内容 | 当前实际实现 | 精确入口 |
|---|---|---|
| 人物与剑 | 少年、寒江客从 `Resources/Wuxia/Rodin/Hero/Hero`、`Boss/Boss` 加载；独立剑挂右手 `SwordGrip` | `DuelFighter.cs:31`、`:36`；`RodinFighterVisual.cs:74`、`:83` |
| 九类动作 | Idle、Walk、Light、Heavy、Thrust、Guard、Dodge、Hurt、Death；两人共用同组 Humanoid clip，手动 Playable 采样与混合 | `RodinFighterVisual.cs:8`、`:52`、`:147` |
| 剑光 | `SwordGrip/剑光`，局部位置 `(0,0.94,0)`；单个 TrailRenderer，寿命 0.105 s，首宽 0.07 m、尾宽 0，最小顶点间距 0.04 m | `DuelFighter.cs:81` |
| 水纹 | 人物根下 `水纹`，32 点闭合 LineRenderer、世界空间；走过 0.78 m 后触发，持续 0.6 s，半径从 0.1 到 0.52 m，线宽从 0.018 m 收至零 | `DuelFighter.cs:84`、`:99`、`:109` |
| 水纹范围 | 只检测人物 z 在 `(-7.7,0.5)`，没有独立水材质命中检测；一次只能保留一个水纹中心，后续触发覆盖前者 | `DuelFighter.cs:16`、`:99` |
| 刀光／水纹材质 | 共用程序创建的 `浮光`，色值 `#A4B1B1`、发光系数 0.12；URP/Lit，未设置透明混合、渐隐贴图或专用粒子 shader | `DuelArt.cs:84`；`Scripts/Environment/Palette.cs:41` |
| 命中 | 目标播放 Hurt，显示“中／重创”，无命中点粒子 | `WuxiaBossDuel.cs:105`、`:112` |
| 格挡／弹反 | 显示“格／弹”；弹反使 Boss 播 Hurt、延长恢复。没有剑刃碰撞火花、冲击环或专门弹反动作 | `WuxiaBossDuel.cs:154` |
| 受击／破防 | 播 Hurt，显示“伤／破”；没有独立伤口喷溅、命中闪光、破防冲击层 | `WuxiaBossDuel.cs:160` |
| 危险提示 | Boss 前摇期间屏幕顶部中央显示 `危 · 闪避` 或 `◇ · 可弹`，无世界空间武器／身体预警 | `WuxiaBossDuel.Presentation.cs:65` |
| 反馈单字 | 屏幕约 38% 高处，32 号字，统一金色，持续 0.47 s；不是空间接触特效 | `WuxiaBossDuel.cs:174`；`WuxiaBossDuel.Presentation.cs:67` |
| 水面 | 64×64 程序法线，静态几何水面；每帧改变 `_BaseMap` offset。没有溅水粒子、尾流、碰撞波场 | `DuelArt.cs:68`、`:86` |
| 环境动态 | 宫灯使用静态 Point Light，枫叶为一次生成的静态 mesh；未见风摆、落叶粒子、灯火闪烁或动态薄雾层 | `DuelArt.cs:177`、`:206` |
| 镜头反馈 | 使用锁敌背后跟随镜头。通用镜头有 `impactFeedback` 接口，但 WuxiaBossDuel 未赋值；通用 Attack/Hurt 方法为空 | `WuxiaBossDuel.cs:27`；`RearFollowCameraRig.cs:33`、`:130`、`:233` |

**结论：现行水庭决斗没有 ParticleSystem 或 VisualEffect/VFX Graph 的实例或创建代码。** 不能把项目中午夜音乐室、Clockyard 等旧场景的粒子图和脚本当作此场景已接入的特效。要升级到完整战斗特效，需要新增表现层和资源绑定，不能只覆盖一张现有粒子贴图。

## 动作来源与时序约束

动作导入脚本：`Assets/Wuxia/Editor/RodinAnimationSetup.cs:11`。

| 动作 | 原始来源 | 导出 clip 长度 | 现行播放／规则 |
|---|---|---:|---|
| Idle | Quaternius `Armature\|Sword_Idle` | 1.6667 s | 循环 |
| Walk | Quaternius `Armature\|Jog_Fwd_Loop` | 0.9333 s | 循环，根位移由玩法代码提供 |
| Light | KayKit `Melee_1H_Attack_Slice_Horizontal` | 1.3667 s | 玩家压缩为 0.39 s；Boss 分前摇与恢复采样 |
| Heavy | KayKit `Melee_1H_Attack_Chop` | 1.0667 s | 玩家压缩为 0.73 s；Boss 分前摇与恢复采样 |
| Thrust | KayKit `Melee_1H_Attack_Stab` | 1.6000 s | 用于 Boss 突进斩 |
| Guard | KayKit `Melee_Blocking` | 1.0667 s | 循环 |
| Dodge | Quaternius `Armature\|Roll` | 1.4667 s | 压缩为 0.37 s |
| Hurt | Quaternius `Armature\|Hit_Chest` | 0.3333 s | 覆盖其他动作 0.22 s |
| Death | Quaternius `Armature\|Death01` | 2.4000 s | 单次；已有脚底与倒地高度校正 |

所有上述 `.anim` 的 `m_Events` 均为空，特效不可依赖已经存在的动画事件。文件位于 `Assets/Wuxia/Resources/Wuxia/Rodin/Animations/`。

- 玩家轻斩：0.39 s，统一归一化 phase ≥ 0.48 时命中一次，即理想连续时间约 0.1872 s；判定半径 1.9 m、半角 58°。重斩：0.73 s，命中约 0.3504 s；半径 2.25 m、半角 58°。实际触发在首个跨过阈值的 Update。依据 `WuxiaBossDuel.cs:90`、`:102`、`:105`。
- 玩家刀光开关由 `abs(sin(phase × 2π)) > 0.4` 决定。按该公式，phase 约 0.4345–0.5655 区间停止发射，恰好覆盖 phase 0.48 的实际命中。这是代码可确定的时间错位，旧轨迹还会继续存活 0.105 s；不能简单断言该帧屏幕上完全没有刀光。依据 `WuxiaBossDuel.cs:103`、`DuelFighter.cs:108`。
- Boss 横斩／突进斩／破势重斩前摇分别 0.65／0.82／1.16 s；接触发生于前摇结束，动画采样 phase=0.48。攻击距离 2.1／2.0／2.5 m，半角 76°／32°／76°。依据 `WuxiaBossDuel.cs:22`、`:143`、`:149`。
- Boss 突进仅在前摇最后 0.25 s 前移，速度 6 m/s，理论位移 1.5 m。普通恢复 0.93 s、重斩恢复 1.55 s，成功弹反改为 2.05 s。依据 `WuxiaBossDuel.cs:144`、`:151`、`:158`。
- 格挡初始 0.2 s 为弹反窗；重斩不可格挡。闪避 0.37 s，速度 6.3 m/s，理论位移 2.331 m，现行免伤条件为整个 dodgeTime>0 区间。依据 `WuxiaBossDuel.cs:85`、`:96`、`:152`、`:156`。
- Hurt 优先覆盖已请求攻击，Death 最优先；混合系数为 `1-exp(-dt×28)`。视觉根不承载玩法位移，`Animator.applyRootMotion=false`。依据 `RodinFighterVisual.cs:40`、`:149`、`:162`。
- 现行空间命中是人物根之间的扇形判定，没有剑刃碰撞点。未来火花位置应从双方剑／胸口接触参考点估算，并由**已经通过的玩法判定**触发，不能让粒子碰撞重新决定伤害。

## 平面稿应解决的视觉问题

以下前四项直接由代码可见；最后两项来自已保存截图，只代表该截图状态。

1. **结果区分不足。** 普通命中、格挡、弹反、破防均缺少空间接触效果，现有金色文字负担过多。应在平面稿中将“短促钢火”“弹反高亮核心”“受击墨屑”“重斩水幕”做出形状与亮度差。
2. **刀光没有动作语义。** 全部攻击共用剑尖细线与一套阈值。平面稿要区分横斩薄弧、重斩纵向厚刃、突进收束细线，并标注前摇／接触／收势三段。
3. **动作与接触峰值错位。** 当前玩家命中位于刀光停止发射窗口；Boss 刀光又会在部分前摇和恢复期间持续发射。替换阶段需要将表现开关和玩法 phase 对齐。
4. **材质层次单一。** 刀光与水纹共用不透明 URP/Lit 材质，无法呈现软边、细碎破面和自然透明尾迹；没有溅水、稀疏火星、薄雾、落叶等近中远景层次。
5. **灰度压缩。** `Standalone.png` 中背景雾、石板、水面多为相近中灰，空间层次与战斗焦点不突出。效果应以克制的局部高亮强化接触，不宜整屏铺满发光雾。
6. **脚下反馈需要分材质。** 保存截图有浅水与干石区域，未来应分别画水花／涟漪与细尘／石屑，保持足部接触清晰。

## 可替换节点与拟新增资源清单

以下均为设计建议，未实施。

| 优先级 | 设计包 | 接入位置 | 平面稿必需内容 |
|---|---|---|---|
| P0 | 轻斩／重斩／突进剑迹 | 替代 `DuelFighter.cs:81` 的共用剑光；保留 RightHand/SwordGrip 层级 | 三种轮廓，透明材质分层、主刃与残影宽度、接触峰值 |
| P0 | 命中／格挡／弹反／破防接触组 | `WuxiaBossDuel.cs:112`、`:157`、`:160` 之后的表现事件 | 同比例四格对照；核心、碎屑、余辉及消散轨迹 |
| P0 | 重斩危险预告 | Boss Windup 状态入口及 phase 推进 | 朱砂色局部起势，武器区域可读；与 UI 团队保留“危”提示接口 |
| P1 | 闪避脚底水痕与水花 | dodge 开始／位移期间；只表现不控制免伤 | 起步喷溅、方向性水尾、终点余波；不使用遮蔽身体的大烟团 |
| P1 | 水纹／干地步尘 | 替代 `DuelFighter.cs:84`，按地表选择效果 | 双环破边涟漪、细水珠、干石尘粒；同时容纳多个脚步实例 |
| P1 | 环境落叶／薄雾／微小灯火 | `DuelArt` 场景层 | 近景低密度叶片，中远景低对比薄雾；战斗范围留空 |
| P2 | 动作表现优化 | 九类 Humanoid 动作及手动 phase 采样 | 起势、出手、接触、收势关键姿态；先验证握剑和脚底，再决定是否换 clip |

## 落地时需保留的边界

- 保留 `CharacterController`、人物 `Root`、`GroundAnchor`、`Visual` 分层。特效挂点不承担玩法移动。
- 保留一次攻击只结算一次、phase=0.48 命中、Boss 前摇和恢复、弹反窗、闪避时长；如果以后确需改节奏，另列玩法变更。
- 本轮出图不能算成 AAA 级实时画面已达标；图稿只能确认材质、轮廓、色彩、强度与节奏方向，最后仍须在现有镜头、场景曝光和目标帧率下验证。
- 原有 `GameplayValidation.txt` 记载 11 项玩法检查通过，`RodinPoses/Validation.txt` 记载九类动作与挂剑验证通过。这些是已有记录，本次审计未重跑，也未验证新效果。
- 目前同目录有音效和 UI 工作进行，后续实施应采用独立 VFX 组件与表现事件接口，避免覆盖 `WuxiaBossDuel.Presentation.cs` 或音效文件。
