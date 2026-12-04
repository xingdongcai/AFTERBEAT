# 水庭动作特效独立验收

状态：当前连续平面Y=0、CC0手绘土地、无水版本已重新Bake并实际运行，UTC `2026-12-04T12:33:05.0478560Z` 新报告208项通过。历史多层208项报告归档为 `Validation/MultiLevel-208-Validation.txt`，原庭144项报告归档为 `Validation/OriginalCourt-144-Validation.txt`；与当前结果分开。具体契约见 `FlatStoneAdaptation.md`。

入口为 Unity 菜单 `AFTERBEAT → Validate Wuxia VFX (Isolated Preview)`，或编辑器桥调用 `MidnightMusicRoom.EditorTools.WuxiaVfxValidation.Run`。须先退出 Play，等待脚本编译完成；此脚本本身不进入 Play、不构建、不保存或替换场景。由主集成对话独占 Unity 桥执行。

脚本在 `EditorSceneManager.NewPreviewScene()` 中创建临时根、两名真实 Rodin 角色及其现行动作、独立特效组件、相机和灰青色检视地面。每次采样真实动作后调用 `EditorSimulate(dt)`，可以重复生成刀轨和瞬时反馈。结束或异常时销毁临时内容，校验原场景集合、活动场景、脏标记和全局 `timeScale` 均未改变。

## 自动检查

1. **真实握剑绑定**：从 `DuelFighter` 读取 `BladeBase/SwordBase` 与 `BladeTip/SwordTip`。不使用临时棍子替代；两名角色各自的锚点必须在角色子树中，刃长合理，实际 Humanoid 动作能移动剑尖。
2. **刀轨几何**：分别打开少年与 Boss 的挥剑窗口，采样轻斩；检查独立窗口、实际 Mesh 顶点数、世界空间非零三角形面积、坐标有限和附着范围；关闭窗口后残轨应正常消退。
3. **预警与命中范围一致**：三招分别使用 `2.1m / 76° / 0.65s`、`2.0m / 32° / 0.82s`、`2.5m / 76° / 1.16s`。这些角度是半角。检查诊断参数及实际外缘/左右边界，再平移并旋转预警验证其跟随变化；仅第三招标记不可格挡。
4. **材质**：全部特效材质有受支持 Shader、非 `InternalErrorShader`、透明 RenderType 与透明渲染队列；预览图不出现明显错误洋红色块。检查特效子树不含碰撞体。
5. **接触类型**：命中、重击、格挡、弹反、受伤、破防都必须产生局部粒子或接触亮点。
6. **压力与资源上限**：240 次接触，附加脚步、闪避与死亡反馈后，物体、粒子系统、材质、Mesh 数量不增加；粒子预算最多 2048、粒子系统最多 24、涟漪与亮点池各最多 32，并检查实际计数不越界。
7. **重开清理**：在粒子、两把刀轨、预警同时活跃时 Reset；检查粒子实际数量、实际刀轨顶点和各通道活动数归零，保留两角色绑定。
8. **水陆区分与暂停**：脚步在 `(0,0,4)` 的干燥庭院只产生尘土、不产生水纹或水滴；在 `(0,0,-3)` 的浅水区产生水滴与水纹、不产生干尘。刀轨、预警和水纹同时活跃时连续输入零步长，检查实际刀轨顶点、活动状态、变换和材质颜色不推进。
9. **实机预警回归**：输入原点Y=-0.04时，保留原始诊断原点、半径和半角，实际网格顶点仍高于0.0279米；预警透明队列高于水面3000。视觉时钟超过duration仍保持预警及有效网格，只有显式Clear才移除，避免与截断步长的战斗时钟不同步。
10. **完整平面关卡地表**：实例化标记 `flatOutdoor` 的真实烘焙碰撞prefab，不调用Dress。通过 `EditorActivateForValidation()` 临时激活并在结束时恢复原引用。入口、守卫区、终庭西侧和终庭中心均须真实地表Y=0、干地；检查预警世界Y=0.028及跨区域跟随、脚步／闪避／死亡只用干地反馈且无水滴水纹、缺面回退和BossBounds落叶。第二PreviewScene继续验证foreign Active不污染原单庭水域与防埋规则。

## 产物与人工复核

运行后输出至 `Docs/WuxiaBossDuel/VFXRedesign/Validation/`：

- `Validation.txt`：PASS/FAIL、断言明细与异常。
- `Hero-BladeRibbon.png`、`Boss-BladeRibbon.png`：真实角色挥剑刀轨。
- `Moving-Thrust-Telegraph.png`、`Unblockable-Telegraph.png`：移动后的突进预警和不可格挡预警。
- `Parry-Contact.png`、`Guard-Contact.png`：同机位交刃反馈对照。
- `Step-Water.png`、`Step-Stone.png`：同坐标事件的水陆脚步近景。
- `Opening-Blockable-Telegraph.png`：初始0.04秒预警，防止只审阅后段高对比画面。
- `Step-Water-EffectsOnly.png`、`Step-Stone-EffectsOnly.png`：保留原人物图后，在同一时间、同一相机隐藏角色，单独检查粒子材质；不改变运行时强度，不作为实机无遮挡证据。

另由主集成实际构建输出并归档：`Gameplay-Telegraph-Before.png`、`Gameplay-Telegraph-After.png` 与 `Gameplay-Telegraph-Diagnostics.json`。它们是实际游戏画面及同帧诊断，不由本专项菜单生成。此次确认初段预警清晰且受角色正常深度遮挡，不代表完整持续战斗性能认证。

需人工看图确认：刀轨贴刃、人物轮廓不被淹没、预警边界可辨、色彩遵循冷白剑锋／暖金接触／朱红危险，水纹与背景保持低对比。预览仅验证独立组件，不替代实际游戏的接触时序、暂停/重开接入、全场景透明排序、GPU 性能和完整构建检查；这些由主集成对话在最终场景完成。

## 运行前依赖

- `WuxiaCombatEffects` 已编译，固定 API 见 `Docs/WuxiaBossDuel/VfxHandoff.json`。
- Editor-only `EditorSimulate(float dt)` 与只读诊断属性已提供。
- 特效节点使用 `HeroBladeRibbon`、`BossBladeRibbon`、`AttackTelegraph` 命名。
- 两角色真实刃根／刃尖锚点已由主集成代码接入。
- 需要 Unity 编辑器有效图形设备与 URP 渲染上下文；`-nographics` 不适合此验收。
- 新增旧关卡专项需要先执行 `AFTERBEAT/Bake Wuxia Legacy Level`，生成 `Resources/Wuxia/LegacyLevel/WuxiaLegacyCollision`；仅使用真实碰撞，不依赖新Rodin装饰模型。
