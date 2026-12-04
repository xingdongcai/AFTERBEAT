# 水庭动作特效重制包

2026-12-04。先核读「按两份文档操作项目」对话、《指南.docx》《提示词.pdf》与现行动作实现，再制作平面稿，最后实现独立 Unity 表现层。

后续完整旧关卡复用已完成 [多层地形适配](LegacyTerrainAdaptation.md)，Unity专项通过 **208项断言**。旧庭实机证据属于已提交的原庭版本，完整旧关卡的运行画面由主集成继续验收。

完整户外地图的 [终庭起始突进实机图](Validation/FullMap-OpeningThrust.png) 已独立确认预警贴地、可见且正确受角色遮挡；同帧预警Y=-3.209、队列3100。该图是终战视觉夹具，完整路线及水面最终外观仍由主集成验收。

## 平面稿

| 图稿 | 审阅内容 |
| --- | --- |
| [01 整体美术方向](Concepts/01-ArtDirection.png) | 贴刃灰白剑迹、接触点暖金碎火、脚下水花的主次关系 |
| [02 九类动作拆解](Concepts/02-ActionBreakdown.png) | 轻斩、重斩、突进、命中、格挡、弹反、闪避、危招、踏水 |
| [03 动作时间分镜](Concepts/03-TimingStoryboard.png) | 起手、出锋、接触、收势，以及弹反火星的衰减 |

三张均为内置 imagegen 生成的设计稿，**不是实机截图**。完整提示词分别见 [01](Prompts/01-art-direction.txt)、[02](Prompts/02-action-breakdown.txt)、[03](Prompts/03-timing-storyboard.txt)。品质目标以指南中的清冷、克制、纯3D国风为准；实际画面须按运行证据评估。

## 实现

- `Assets/Wuxia/WuxiaCombatEffects.cs`：两把剑的真实刃根/刃尖轨迹、六类接触反馈、脚步/闪避水花与干地尘屑、死亡收尾、少量慢速落叶、精确扇形预警。
- `Assets/Wuxia/Resources/Wuxia/VFX/Shaders/Ribbon.shader`：透明灰白剑锋与破碎墨尾。
- `Assets/Wuxia/Resources/Wuxia/VFX/Shaders/Particle.shader`：火星、水滴、尘屑、叶片、水纹与预警的透明材质基础。
- `Assets/Wuxia/Resources/Wuxia/VFX/WaterCourtVfxProfile.json`：可调视觉寿命、强度、透明度、落叶间隔；运行时读取。
- `Assets/Wuxia/Editor/WuxiaVfxValidation.cs`：隔离预览场景专项验收。

材质和低面数粒子网格由组件初始化创建并复用，平面稿不作为游戏贴图。固定上限为5个粒子系统、736个粒子、24个水纹、16个接触瞬光、两把剑各36次采样；这是资源池上限，不是常态发射量或实测性能结论。实际步行每次5滴，闪避17滴；普通格挡12火星、弹反20火星。

玩法、输入、音效、UI和Unity操作由主集成对话统一负责。旧刀光与水纹通过 `UseExternalEffects()` 持续停用；新组件在已确认的战斗分支播放效果，不重算伤害，不修改全局时间倍率。完整关卡使用同Scene的 `WuxiaLegacyLevel` 查询地表和水域；无同Scene关卡时使用纯原庭多边形 `DuelArt.IsOriginalCourtWaterAt`，避免预览被其他Scene污染。

## 依据与验收

- [原有动作与特效审计](CombatAudit.md)
- [旧版粒子与表现技术审计](LegacyAudit.md)
- [原美术指南审计](ArtGuideAudit.md)
- [设计规格与时序](DesignSpec.md)
- [公共接口与接入契约](../VfxHandoff.json)
- [专项验收方法](ValidationPlan.md)

当前验证状态：完整关卡地表适配后的Unity专项通过 **208项断言**，见 [完整报告](Validation/Validation.txt)，覆盖入口、上下层、水陆发射高度、跨层跟随、缺地表回退和跨Scene隔离。独立图复核见 [人工复核记录](VisualReview.md)。

预警高度随当前地表／水面，透明队列为3100，结束由主战斗逻辑显式清除；只在原庭回退中保留最低世界Y=0.028米的防埋规则，不对完整关卡强制归零。攻击半径、半角、XZ原点和伤害不变。

此前在原庭1600×900真实游戏中已确认初段横斩预警清楚可见，见 [原庭实机截图](Validation/Gameplay-Telegraph-After.png)、[同帧诊断](Validation/Gameplay-Telegraph-Diagnostics.json) 与 [原庭144项报告](Validation/OriginalCourt-144-Validation.txt)。完整旧关卡的实机画面、完整玩法回归和持续性能测试由主集成负责。概念稿和独立图不等于3A实机品质或GPU性能认证。
