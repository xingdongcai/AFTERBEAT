# 旧版动作与粒子复用审计

2026-12-04，只读审计旧 `MidnightMusicRoom` 表现系统。当前水庭模式没有直接挂载旧节拍表现组件；下列经验被拆成独立武侠实现。

| 旧实现 | 借鉴内容 | 本次边界 |
| --- | --- | --- |
| `Scripts/Runtime/CombatImpactPresentation.DirectionalSparks.cs:10` | 接触点定向、尖细长短火星、亮芯与外羽化 | 独立武侠网格粒子，格挡单侧偏折、弹反双侧碎火 |
| `Scripts/Runtime/CombatImpactPresentation.cs:84` | 12槽池、材质属性块、接触分层 | 新组件固定池，不绑定节拍时钟或旧角色控制器 |
| `Scripts/Runtime/CombatImpactPresentation.cs:400` | 根据姿态时间采轨迹、短寿命残轨 | 新采真实剑刃根/尖，不采手脚、不继承拳脚发光形状 |
| `Scripts/Runtime/BossGroundImpactPresentation.cs:129` | 纯表现的Trigger/Tick/Reset与资源回收 | 新水花/涟漪/尘屑不改变位移、碰撞或时间倍率 |
| `Scripts/Environment/ClockyardRouteAtmosphere.cs:83` | 世界空间、固定种子、低量环境粒子 | 少量慢速枫叶留在场边，不带室内烟尘定位与节拍依赖 |

上表路径相对于 `Assets/MidnightMusicRoom/`。旧 `CombatImpactPresentation.Accents.cs:113` 的第四拍金色双环冲击、`:133` 的金蓝护盾，以及 `AttackPhaseLight.cs:45` 的发光蓄力环没有带入水庭。旧 `Resources/Clockyard/RhythmJumpV48/Source/08_Star_Sparkle.png`、`09_Gold_Particles.png`、`10_Hit_Ripple.png` 属于节拍UI体系，没有直接用作新世界粒子。

`Assets/MidnightHUD/Resources/MidnightHUD/WorldBeatNotes.shader` 的透明、顶点Alpha和深度测试技术可参考；新资源采用独立URP Shader，不携带音符语义。旧基于onBeat/perfect/fourth的顿帧分档不迁入武侠模式。主集成对话拥有最终玩法和镜头时序。

新实现对应 `Assets/Wuxia/WuxiaCombatEffects.cs`：纸白贴刃曲面、接触点暖金碎火、低亮碎水/水纹/尘屑；原节奏模式文件保持原有用途。
