# 《照夜 · 水庭问剑》资产来源记录

核对日期为 2026-12-04，覆盖 `WuxiaBossDuel` 当前接入的模型、动作、UI、字体、环境、特效和声音。生成任务以工程中的 JSON 清单为准，运行资源以实际 prefab、动画复制脚本和 AudioProfile 绑定为准。

| 内容 | 来源与加工 | 工程证据 |
| --- | --- | --- |
| 少年、黑衣剑客与独立直剑 | 用户指南的单件参考图经过 Rodin Gen-2.5 生成。角色再做 BANG 拆件、去除身体上合并的兵器部件，并重新绑定骨骼 | `RodinSources/generations.json`、`Assets/Wuxia/Editor/RodinParts/`、`Assets/Wuxia/Resources/Wuxia/Rodin/` |
| 古枫、宫灯、战旗、三种山石、石阶 | Rodin 单件生成；Unity 做尺度、材质、布局与灯光处理 | 两份生成清单、对应各角色目录中的 FBX、贴图和 prefab |
| 完整关卡的门框、门扇、树冠及中间模块候选 | 新增独立 Rodin 资产；整树两版无冠已退回，后续独立 Rodin 叶冠与原树干组合。最新户外方案不使用地板/墙段候选铺装地形或建造高墙 | `RodinSources/legacy-generations.json`、`Assets/Wuxia/WuxiaLegacyLevel.cs` |
| 户外关卡地形与碰撞 | 从工程已有 FreeCombatPrototype 对应工厂和 BC1RearLevel 复用真实地形、桥、楼梯与门的位置；E 区固化到基础高度并保留缝隙；室内高墙、顶棚、柱体及不必要高碰撞剔除 | `Assets/Wuxia/Editor/WuxiaLegacyLevelBake.cs`、`LegacyLevel/PhysicsBake.json`、`LegacyLevelAcceptance.md` |
| 角色动作 | Rodin 官方目录待机与步行；KayKit 剑术动作和 Quaternius 翻滚、受击、死亡动作，分别重定向到角色骨架 | `Assets/Wuxia/Editor/RodinAnimationSetup.cs`、`Editor/AnimationSources/RodinOfficialLocomotion.json`、动画目录 `SOURCE-LICENSE.txt` |
| 标题原画与 UI 构图概念图 | 内置 image_gen 生成二维背景，水墨标题重绘另存提示词 | `Docs/UI-Zhaoye-v1/source/ink-title-prompt.txt`、`source/image-prompts.txt`、`source/court-prompt.txt` |
| UI 图标、墨色面板、边框与标志 | V1.4；本项目代码生成 SVG/PNG、水墨样式和字标；当前显示字体为志莽行书，功能字体为 Noto Sans SC | `Docs/UI-Zhaoye-v1/source/build-assets.py`、`source/restyle-ink.py`、`source/replace-display-font.py`、`asset-manifest.json` |
| 水面 | MatrixRex/Uber-Stylized-Water 开源 URP Shader，MIT 许可；本项目调整水庭材质与运行配置 | `Assets/ThirdParty/UberStylizedWater/SOURCE.json`、随包 MIT 许可、`Environment/ShallowWater.mat` 与 `PoolWater.mat` |
| 户外石面、岩面、天空和树冠调色 | 内置 image_gen 生成三张块面贴图，并对 Rodin 树冠贴图作降饱和调色；绑定原地形与真实 Rodin 网格 | `OutdoorArtDirection/texture-sources.json`、`OutdoorArtDirection/canopy-muted-source.json`、`Resources/Wuxia/Environment/OutdoorPainted/` |
| 早期程序环境与当前天空着色 | 早期单庭院测试场景的程序地面/叶片保留为历史实现；当前户外运行环境另见贴图和 Rodin 来源，天空呈现含项目代码 | `Assets/Wuxia/DuelArt.cs`、`Assets/Wuxia/WuxiaLegacyLevel.cs`、`Resources/Wuxia/Environment/` |
| 剑迹、火星、水滴、预警与命中反馈 | 项目运行时网格及透明 Shader；表现方向稿通过 image_gen 生成 | `Assets/Wuxia/WuxiaCombatEffects.cs`、`Resources/Wuxia/VFX/`、`Docs/WuxiaBossDuel/VFXRedesign/` |
| 短音效与环境循环 | 本项目确定性音频合成脚本生成，30 类音效共 70 个变体，另有 3 条立体声环境循环 | `Tools/Audio/generate_wuxia_audio.py`、`Docs/WuxiaAudio/audio-manifest.json` |
| 背景音乐 | 用户提供《Mist Courtyard Duel》M4A，转换为标题与探索共用 WAV；独立战斗变奏待用户提供 | `Docs/WuxiaAudio/MusicSources/`、`Assets/Wuxia/Resources/Wuxia/Audio/Music/MistCourtyard_Title_Exploration.wav`、`WuxiaAudioProfile.asset` |

**Rodin 任务链**

模型参考来自用户提供的 `/Users/nova/Desktop/指南.docx` 内嵌图 `word/media/image2.png` 与 `image3.png`。单件裁图保存在 `Docs/WuxiaBossDuel/RodinSources/`。少年、Boss 与道具使用 Gen-2.5-Medium、Quad 网格和 FBX 输出。初始角色及古枫目标面数为 18,000，其余首批道具为 8,000；补充山石目标面数为 10,000。目标面数是请求参数，实际导出网格可有差异。

| 资产或处理 | 任务 ID | 当前用途 |
| --- | --- | --- |
| Hero | `9ac996e7-758f-496d-b199-bcb4e89f4221` | 少年外观原始生成 |
| Boss | `05143984-7c31-4a05-a1bb-deb99e9ec63d` | 黑衣剑客外观原始生成 |
| HeroRig | `c99a2dfa-cc66-4d49-aad8-61ac0cd75976` | 初次角色绑定记录 |
| BossRig | `ddef556c-8efe-498e-a097-ab15245c1c08` | 初次角色绑定记录 |
| HeroParts | `a0b04cbb-1d02-4ebb-ba07-8e94c304287a` | BANG 拆分，保留身体 `root.0` |
| BossParts | `98c2d6ef-2a1d-4d5e-940c-661dde3e27e8` | BANG 拆分，保留身体、发型与斗笠 `root.1`、`root.2`、`root.3` |
| HeroBodyRig | `94749a33-5311-47ca-aef1-65dfc050a5cb` | 拆分后少年身体重新绑定，当前 HeroRig.fbx |
| BossBodyRig | `c17ca8de-577e-4b7d-a9b8-fc27b6fba192` | 拆分后 Boss 身体重新绑定，当前 BossRig.fbx |
| Sword | `a7c74180-a54c-4585-b44b-1a834f843d47` | 独立直剑，挂在右手握持点 |
| Maple | `21c8506a-1da5-47da-9d86-f67453e5bd8d` | 古枫树干与根部 |
| Lantern | `13812e17-31e0-4aa8-887e-3ef70c0d60c2` | 宫灯模型，另配发光蒙版与实际点光源 |
| Flag | `1fd86f40-d214-4b74-b8b9-a63db407cfab` | 红色战旗，保留生成结果中可读的“剑”字 |
| Rocks | `af727a95-06bd-4370-bcf4-1097bc61263e` | 首批山石 |
| Steps | `06f916cc-3ac3-40a3-a2bd-5ba3f2a027c5` | 石阶模块 |
| RocksWide | `78968876-dc9c-455e-a0a4-1d7e241a9747` | 补充低矮宽石，目标高度 1.1 米 |
| RocksTall | `4ef54221-00a9-480f-8799-6f44c38c84d2` | 补充高石，目标高度 2.8 米 |
| FloorSlab 首版（退回） | `b637543d-357e-444f-82c7-4f560d229c7a` | 视觉不合格：生成结果仍是阶梯，不能作为合格平地模块 |
| WallModule 首版（退回） | `a582d24f-bf3f-4665-8192-fb2ca87045fb` | 视觉不合格：生成结果仍是阶梯，不能作为合格竖墙模块 |
| GateFrame | `89ef655b-8efa-4ea1-9656-38414d5846bd` | 三道门的独立中式门框 |
| DoorLeaf | `3d1b3f2e-ff82-4596-a396-407a1f223f59` | 独立门扇，组合成两扇旋转门 |
| MapleFull 首版（退回） | `24dbe5b3-c612-4ffc-8e86-94db4c17ca03` | 视觉不合格：仍为裸枝，没有要求的完整叶冠 |
| FloorSlab 纯文字重做 | `b86a1fa8-ccb0-495d-94bc-50a53bf929bc` | 中间候选已下载；最新户外方案改用原地形加贴图，不作为最终铺装 |
| WallModule 纯文字重做 | `929e849a-0a10-4109-91f2-9f09e27ac2de` | 中间候选已下载；最新户外方案移除高墙，不用于建立室内墙面 |
| MapleFull 纯文字重做（再次退回） | `f6e63378-2f7b-4169-a1c2-5f1e123786c2` | 实际结果仍缺完整叶冠，清单已标记 `rejected_visual`；不作为已完成完整枫树 |
| MapleCanopy 独立叶冠 | `d96319ec-8b65-49fb-b939-c31facad4a97` | 16,000 面目标的真实独立叶冠；与原 Rodin Maple 树干组合，不补程序叶片 |

任务 ID、裁图和筛选部件可以交叉核对。PBR 材质经 `RodinAssetSetup.cs` 转为 URP Lit，粗糙度转换为 smoothness 并与 metallic 合并贴图。角色尺度与正面朝向在独立 Visual 层修正。旧初次绑定记录用于追踪加工历史，当前角色 prefab 引用拆分后重新绑定的 FBX。两份任务清单分别记录首批资产与补充山石。[首批生成清单](RodinSources/generations.json) · [补充山石清单](RodinSources/environment-generations.json)

完整关卡首轮五件资产同样使用 Gen-2.5-Medium、Quad、FBX 与 PBR，目标面数分别为 8,000、8,000、10,000、8,000、12,000。FloorSlab 与 WallModule 首轮使用指南中的石阶裁图作石材与风格参考；MapleFull 首轮使用指南原枫树裁图。Unity 真实渲染发现前两项仍生成阶梯、枫树仍为裸枝，因此这三个结果已退回，不以压扁模型或添加程序叶片替代重做。纯文字重新生成的地板/墙段保留为中间候选，最新户外方案不再使用它们铺装地形或建立高墙；MapleFull 第二次生成仍缺冠，已再次退回。指南没有对应门框、门扇单件图，因此这两项以指南文字配色、材质与原通道实测尺寸生成，没有另外制作概念参考图。首轮 25 个 FBX/PBR 文件的大小和 SHA-256 曾逐项匹配生成清单，这只证明来源与文件一致，不代表美术合格；退回版本及其证据在清单历史和 `RejectedLegacy/` 中保留。[完整关卡 Rodin 模块清单](RodinSources/legacy-generations.json)

两次整树失败后，独立叶冠 MapleCanopy 使用内置 image_gen 制作的孤立冠层图作为 Rodin 参考，参考图依据已展示的户外风格图派生；这不是指南原始裁图。生成清单记录了这次经授权的策略调整、参考图 SHA-256 和五个导出文件。当前五个 FBX/PBR 文件逐项匹配清单哈希，叶冠为 Rodin 生成的网格；后续较暗朱红材质通过 image_gen 修改原 diffuse 的色彩，原贴图保留，未用程序叶片补齐。来源记录证明生成和加工过程，最终实机视觉效果以独立环境截图审查为准。[叶冠生成与参考记录](RodinSources/legacy-generations.json) · [树冠调色记录](OutdoorArtDirection/canopy-muted-source.json)

完整关卡的原始布局和地形来自本工程已有的 `ClockyardEnvironment.BuildFree`、`BuildLevel(connected=true)`、原入口坡与门阻挡构造，以及 `ClockyardBeatStairRoute` 的支撑几何构造方法。最新要求是户外环境：保留真实地形、桥、楼梯和门的位置，去掉室内高墙、顶棚、柱体及不必要的对应高碰撞；可见地形直接使用原网格和生成的块面贴图，独立道具仍由 Rodin 生成。StonePainted、RockPainted、SkyPainted 三张贴图来自内置 image_gen，不能标成外部 CC0 贴图库；清单保留提示词、生成源路径、导入路径与 SHA-256，三张当前文件均匹配，树冠调色文件也匹配其独立清单。烘焙不导出旧控制器或拍点驱动；原源工厂在编辑器临时场景中创建的历史可见模型不自动成为新户外关卡的发布美术。地形复用也不表示原项目内所有历史资产已重新做完整许可审计。[户外贴图生成记录](OutdoorArtDirection/texture-sources.json) · [户外生产说明](OutdoorArtDirection/ProductionPlan.md) · [完整旧关卡事实与验收](LegacyLevelAcceptance.md)

本次户外物理清单实际为 49 个支撑地面碰撞体，加三道门的 4 个阻挡碰撞体，总计 53 个。时间戳 `2026-12-04T06:38:59.4158100Z` 的独立全程报告为 PASS 67：脚本通过真实游戏输入累计造成 75 HP 伤害，击败四敌并走到出口；几何及门禁报告 `2026-12-04T06:39:59.8977010Z` 为 PASS 116。这只验证对应版本物理与玩法执行，不构成人工试玩或美术观感完成的验收。[户外物理来源清单](LegacyLevel/PhysicsBake.json) · [本次实际四战报告](LegacyLevel/FullRunValidation.json)

2026-12-04 查阅的 Hyper3D 官方服务条款第 5(b) 节允许在协议、适用法律及相关第三方条款范围内使用 Rodin 输出，并说明服务方不保证输出的著作权资格或第三方权利状态。第 2 节同时说明导出用途与订阅方案有关。生成任务记录证明了模型的制作过程，账户具体订阅合同和参考图原始权利凭证尚未在本仓库中核验。实际对外使用应结合该账户适用条款与参考素材权利记录判断。[Hyper3D 官方服务条款](https://hyper3d.ai/legal/terms)

Hyper3D 另有官方 Copyright License 页面，具体授权受其适用产品、购买内容与限制条款约束。该页面保留 `[module]`、`[Price]` 等模板字段，因此此记录只提供官方文件入口，资产授权范围仍以实际适用协议为依据。[Hyper3D 官方 Copyright License](https://hyper3d.ai/legal/copyright-license)

**Humanoid 动作**

已确定的十一个基础动作来自四个来源 FBX。待机与步行使用工程已有的 Rodin 官方动画导出；五个剑术动作使用 KayKit；翻滚、受击、死亡使用 Quaternius UAL1，Boss 下劈使用 Quaternius UAL2。脚本保留动作来源名称，完成 Humanoid 重定向、循环设置和必要的朝向校正。当前另从原 Walking 派生标准 Unity 镜像 `WalkMirror` 供停止姿态融合使用。后续付费采样的 Rodin 106 收步候选经审查淘汰，历史来源单列于下文。

| 运行时动作 | 来源文件 | 原始 clip |
| --- | --- | --- |
| Idle | `RodinOfficialLocomotion.fbx` | `Armature\|human_000093`（Standing idle） |
| Walk | `RodinOfficialLocomotion.fbx` | `Armature\|human_000089`（Walking） |
| Dodge | `Quaternius_UAL1_Standard.fbx` | `Armature\|Roll` |
| Hurt | `Quaternius_UAL1_Standard.fbx` | `Armature\|Hit_Chest` |
| Death | `Quaternius_UAL1_Standard.fbx` | `Armature\|Death01` |
| Light | `KayKit_Medium_Combat.fbx` | `Melee_1H_Attack_Slice_Horizontal` |
| Heavy | `KayKit_Medium_Combat.fbx` | `Melee_1H_Attack_Slice_Diagonal` |
| Thrust | `KayKit_Medium_Combat.fbx` | `Melee_1H_Attack_Stab` |
| Guard | `KayKit_Medium_Combat.fbx` | `Melee_Blocking` |
| Parry | `KayKit_Medium_Combat.fbx` | `Melee_Block_Hit` |
| BossSlam | `Quaternius_UAL2_Standard.fbx` | `Armature\|Sword_Regular_C`（完整原片） |

Rodin 的两个片段通过官方 CLI 动画目录与 presets 核对，使用已下载的 `Assets/MidnightMusicRoom/Art/Xiami04V3/Xiami04_BJD_Official8_Source.fbx`，另存为 `Assets/Wuxia/Editor/AnimationSources/RodinOfficialLocomotion.fbx` 后独立导入。两份 FBX 的 SHA-256 均为 `1ce81a7f47a07e9ef74cd8c35d3511d7c77dec8dec5d8a0f226465e9dbfd441a`，与伴随 JSON 一致。`human_000093` 为 8.333333 秒原地待机，`human_000089` 为 1.033333 秒步行，目录记录每周期前进约 1.845224 米。来源记录保留已有导出、原准备报告与目录条目，本次复用未发起新的付费绑定任务。Rodin 动画按账户适用的 Hyper3D 条款管理，此来源未标注 CC0。[Rodin 动作来源与目录记录](../../Assets/Wuxia/Editor/AnimationSources/RodinOfficialLocomotion.json) · [原始导出准备报告](../../Assets/MidnightMusicRoom/Art/Xiami04V3/Profiles/V3-asset-preparation.json)

步行接入后经过独立原片/足部轨迹审查，提取水平根位移，采用针对当前角色校准的固定反向时间采样，并按目标角色比例设置周期距离；源 FBX 和源动作关键帧没有重写。Idle 保持原向播放。早期 903 帧审查记录了实际输入、步相和骨骼世界坐标，但不是下述最新停止实现的验收；源目录的 1.845224 米也不能直接当成所有重定向角色的世界步幅。[早期步行实机记录](WalkingReview/BeforeStopFix/Report.json)

当前松键停止延续 `human_000089` 原步行相位，控制根节点单调减速，限制在最多 0.30 秒、0.27 米内停止。启动时按角色实际烘焙鞋底采样，优先在距离预算内停到双鞋最低点不高于 3.5cm 的原 Walking 姿态，当前姿态已经合适时允许立即停止；若不可达，则在同一预算内以脚位匹配为优先，短暂融合到鞋底阈值 4cm 内最近的原片或标准镜像姿态。`human_000093` 继续驱动上身，下肢保留所选原姿态，再次起步只匹配一次相位。`WalkMirror.anim` 使用 Unity 标准 Humanoid 镜像设置，原/镜像姿态缓存对照已确认生效，没有新写腿部关键帧；实际运动仍通过 CharacterController。这个方案保留了必要的原 FootIK 通道，仍可能存在厘米级重定向或融合脚部误差。[动作导出脚本](../../Assets/Wuxia/Editor/RodinAnimationSetup.cs) · [运行时原片融合实现](../../Assets/Wuxia/RodinFighterVisual.cs)

2026-12-04 09:01:45 UTC 的独立 Player 录制共 834 帧，停止/再起步的连续关键帧通过有限画面审查：未见左右跨步互换、大幅姿态突跳、明显抬脚悬空定格或失控续行。保留偏宽的原步行停姿及厘米级脚位误差，不宣称零滑步或所有相位均达到精修自然步态。具体帧段、证据哈希与范围单独记录；这不是人工完整试玩，也不能替代独立玩法回归。[本次步行报告](WalkingReview/Runtime/Report.json) · [独立画面审查](WalkingReview/IndependentReview.md)

首次复用 089/093 未新增付费任务；之后为检查原片收步与待机的兼容性，2026-12-04 仅提交了一次采样批次 `30e4adb8-7f18-451a-9ef7-67b8275e952d`，账户记录扣减或预留 0.5 credits。该批次以清理后的 `HeroBody.glb` 为输入，一次取得 `human_000090`、`091`、`092`、`106`、`088`、`089`、`093` 七个官方原片，下载为 `RodinStopCandidates.fbx`，不是七次独立收费。原下载 SHA-256 为 `409152ac1d8c689cb51f670b80ae0f9c727ea75ac99d0c96d584104dcd75279d`；输入模型哈希、任务 ID、预设列表、完成状态和账户变动均有本地记录。这批 Rodin 动作同样不能标为 CC0。[付费候选采样记录](../../Assets/Wuxia/Editor/AnimationSources/RodinStopCandidates.json)

下载模型原点位于人体中央，独立派生文件 `RodinStopCandidatesGrounded.fbx` 将整个场景统一沿 Y 平移 `+0.944698m`：同步平移 Armature、Mesh_0、7 条对应的根 Y 通道及 210 个全局绑定/姿态矩阵。独立二进制节点比较确认其余 3332 条动画曲线和 Geometry 节点逐字节不变，骨骼局部动作、权重与切线保留；原下载文件仍保存不动。派生 SHA-256 为 `1d5c1a15fbae2ffe62d79bc6d2d9d711b30012267be7bd4d66cac033470ebd48`。该不变范围针对 Grounded FBX；运行测试片段另有重定向、镜像、裁段/反向播放及固定的源脚底高度校正，不能混称为全部字节不变。[原点转换记录](../../Assets/Wuxia/Editor/AnimationSources/RodinStopCandidatesGrounded.json) · [可复现转换脚本](../../Tools/Animation/normalize_rodin_fbx_origin.py)

`human_000106` 已完成来源审查并被淘汰，不用于当前运行时。首次 StopTailTrial 导出的编辑器 PreviewAnimationClip 在独立 Player 中被剥离，动作未启用；后续 StopTailActive 的遮罩漏掉 FootIK 通道，保留了底层 Idle 脚部目标。两项接入故障修复后，StopTailIK 才显示真实原片：106 在当前角色上是向后制动，反向尾段也存在侧滑及先减速再加速的表现，不适合前行停止。淘汰结论依据修复后的源片与运行审查，不能归因于前两次故障。当前 runtime 不读取 `StopMotion`、`Stop`、`StopMirror`；原片与测试资源仅保留为历史证据，Prepare 除原十一动作外只新增 `WalkMirror`。[首次接线失败记录](WalkingReview/StopTailTrial/README.md) · [叠层与原片脚坐标对照](WalkingReview/StopLayerMask/Mask.csv) · [真实 106 候选淘汰记录](WalkingReview/StopTailIK/Status.json)

Quaternius 的 Universal Animation Library 官方页面标注 CC0，并说明可用于个人、教育和商业项目。当前使用该库的 Roll、Hit_Chest 与 Death01 三个片段。工程原有 `Assets/MidnightMusicRoom/Resources/Animation/CombatReadabilityV47/SOURCE-LICENSE.txt` 记录了该库及旧 Jab/Cross 改编，当前映射以以上表格和 `RodinAnimationSetup.cs` 为准。[Quaternius 官方动画库页面](https://quaternius.com/packs/universalanimationlibrary.html)

BossSlam 最终采用 UAL2 的原始 `Armature|Sword_Regular_C`，其官方页面同样明确标注 CC0。仅此动作使用恒定的手部相对握柄 Z=-45° 和原片 phase=.65 的接触映射，没有添加肢体修正关键帧。来源文件为工程已有的 `Assets/MidnightMusicRoom/Editor/AnimationSourcesV47/Quaternius_UAL2_Standard.fbx`。此前试用的 KayKit `Melee_1H_Attack_Chop` 因重定向后剑尖仍离地约 .55 米被淘汰；它不是当前 BossSlam 来源。动作来源与实际剑尖轨迹证据分别保留，Hero Heavy 仍为 KayKit 斜斩。[UAL2 官方许可与产品页](https://quaternius.com/packs/universalanimationlibrary2.html) · [最终下劈轨迹摘要](BossSlamRefined/Summary.csv)

Kay Lousberg 的 Character Animations 官方页面标注 CC0，说明可用于个人与商业项目、无需署名，并支持重定向到其他 Humanoid 角色。当前工程使用其中的 Medium Combat FBX，以上表格明确记录实际提取的五个剑术动作。[KayKit 官方动画页面](https://kaylousberg.com/game-assets/character-animations) · [作者发布页与许可标记](https://kaylousberg.itch.io/kaykit-character-animations)

三个动作提供者、各自许可说明、四个基础动作源 FBX、十一个 clip 映射，以及后续 Rodin 候选批次和改编方式，统一保存在运行时动画目录的来源记录中。原有 KayKit FBX 旁未发现独立包内许可文件，记录明确使用本次直接查阅的作者官方声明作为来源证据。[动作来源与许可记录](../../Assets/Wuxia/Resources/Wuxia/Rodin/Animations/SOURCE-LICENSE.txt)

**字体、二维稿与运行时图形**

当前 UI 清单为 V1.4。标题、菜单、章节名和结果页使用志莽行书（Zhi Mang Xing），功能文字使用 Noto Sans SC；Ma Shan Zheng 是已替换的历史显示字体。UI 字标基于当前字体轮廓化生成，字效由项目的 `WuxiaInkText` 与 `ZhaoyeInkText.shader` 提供。志莽行书的 SIL Open Font License 1.1 文本保留 2018 Zhi Mang Xing Project Authors 版权标记，设计源包与运行资源目录均已附带，两个副本逐字节一致；发行包应继续携带对应许可。[志莽行书运行资源许可](../../Assets/Wuxia/Resources/Wuxia/UI/Zhaoye/ZhiMangXing-OFL.txt) · [设计源许可](../UI-Zhaoye-v1/assets/fonts/ZhiMangXing-OFL.txt) · [UI V1.4 资产清单](../UI-Zhaoye-v1/asset-manifest.json)

image_gen 生成并水墨重绘的 `title-background.png` 用于标题，最新提示词在 `source/ink-title-prompt.txt`。`court-concept-background.png` 用于平面布局审阅。UI 图标、边框、按钮状态与标志由 `build-assets.py`、`restyle-ink.py`、`replace-display-font.py` 生成，SVG 与 PNG 成对保存。V1.4 的字标及文件哈希另存 `source/png-source-sha256-v1.4.json`；旧图和旧哈希只作为历史基线。提示词、原始生成图、导出脚本和资产清单构成制作记录；美术说明中的参考游戏链接用于视觉方向研究。[UI 制作说明](../UI-Zhaoye-v1/README.md) · [UI 资产清单](../UI-Zhaoye-v1/asset-manifest.json)

VFX 的三张 image_gen 方向稿及提示词保存在 `VFXRedesign/Concepts/` 与 `Prompts/`。运行效果由项目代码创建剑迹网格、粒子网格与预警几何，并使用 `Ribbon.shader`、`Particle.shader`。早期单庭院测试场景的石板与天空使用项目的 `WeatheredSurface.shader`、`DuskSky.shader`，程序场景网格与枫叶由 `DuelArt.cs` 构建；最新完整户外关卡复用真实地形网格与 image_gen 块面贴图，移除室内高墙，独立道具及树干、叶冠分别使用 Rodin。水面 Shader 来源单独列于下节。生成方向稿、运行时代码和 Rodin 网格各自保留可追溯文件。[VFX 设计与制作记录](VFXRedesign/DesignSpec.md)

**水面 Shader**

水面采用 MatrixRex 的 Uber-Stylized-Water，导入版本为 1.1.5，固定上游提交 `1fdd16c6312611fef7fb248dee86cdd3fd456a1e`。文件保存在 `Assets/ThirdParty/UberStylizedWater/`，来源清单逐项记录上游路径、导入路径与 SHA-256。生成的 `Shader/UberStylizedWater.shader`、原法线贴图与 Clear 预设保持上游内容；HLSL 中的 `SubGraphs/CubeMap.hlsl` 有下述兼容修复。本项目的 `Assets/Wuxia/Resources/Wuxia/Environment/ShallowWater.mat` 和 `PoolWater.mat` 从原 `UWa-Template-Clear.mat` 派生并调整参数。[上游项目](https://github.com/MatrixRex/Uber-Stylized-Water) · [本地来源清单](../../Assets/ThirdParty/UberStylizedWater/SOURCE.json)

主项目保留 MatrixRex 2025 年版权声明与 MIT 许可文本，包内同时保留 Cyanilux 的 Custom Lighting（2020）及 Shader Graph Variables（2021）依赖许可。发布副本应保留这些版权与许可声明。[MatrixRex MIT 许可](../../Assets/ThirdParty/UberStylizedWater/LICENSE) · [Cyanilux Custom Lighting 许可](<../../Assets/ThirdParty/UberStylizedWater/Third Party/URP_ShaderGraphCustomLighting-main/LICENSE>) · [Cyanilux Shader Graph Variables 许可](<../../Assets/ThirdParty/UberStylizedWater/Third Party/ShaderGraphVariables-main/LICENSE>)

接入保留了三个兼容补丁：可选平面反射程序集的依赖由 `Universal.Editor` 调整为 `Core.Runtime`；`PlanarReflectionManager.cs` 的相机调试名称改用 `GetEntityId`，适配 Unity 6000.6；`CubeMap.hlsl` 向 `GlossyEnvironmentReflection` 传入当前片元的真实屏幕 UV，替换固定 `(0,0)`，修复 URP 17.6 Forward+ 的反射探针簇查找。最终 UV 使用 `ComputeScreenPos(TransformWorldToHClip(PositionWS))` 后除以 `w`，与包内 Custom Lighting 路径一致，并保留投影的 Y 翻转。该补丁未改变水面深度、Fresnel、折射或法线算法。73 条来源记录已逐项核对，70 个文件保持上游哈希，另 3 个匹配记录的补丁哈希。[接入说明](../../Assets/ThirdParty/UberStylizedWater/INTEGRATION.txt)

2026-12-04 06:58 UTC 的独立 Player 记录确认探针完成捕获、切换为 Custom 并保留 128 像素纹理，临时开启的实时反射质量开关已恢复原值 False。归档画面验证了两个机位的环境反射与岸边渐隐；这是单点、单次捕获的 cubemap，不能代表持续更新的平面镜面或所有视角的动态效果。[水面实机证据与限制](OutdoorArtDirection/WaterReflectionReview/Review.json)

**声音与音乐**

音效和环境声的来源是 `Tools/Audio/generate_wuxia_audio.py` 的确定性合成过程。脚本、清单、PCM WAV、峰值与循环接缝验证记录均保存在工程中。当前音效与环境声库共 73 个 WAV，格式为 48 kHz、16-bit PCM，短音效单声道，环境声立体声。[音频说明](../WuxiaAudio/README.md) · [音频清单](../WuxiaAudio/audio-manifest.json) · [离线验证](../WuxiaAudio/OfflineValidation.json)

用户提供的《Mist Courtyard Duel》原始 M4A 归档为 `Docs/WuxiaAudio/MusicSources/MistCourtyardDuel_Original.m4a`。准备记录保存原文件 SHA-256、时长、响度和处理参数；工程只作线性降音量、去除末尾近静音填充与首尾交叠循环处理，保留原速度和音高。运行资源为 `Assets/Wuxia/Resources/Wuxia/Audio/Music/MistCourtyard_Title_Exploration.wav`，48 kHz 立体声，约 203.79 秒，通过 AudioProfile 同时绑定 `titleMusic` 与 `explorationMusic`。[音乐来源与处理记录](../WuxiaAudio/MusicSources/MistCourtyard_Preparation.json)

`battleMusic` 等待用户提供同主题战斗变奏；当前进入战斗会继续同一首探索曲并保留播放进度。`victoryMusic`、`defeatMusic` 尚未绑定独立长曲，结算短音效仍正常使用。`BattleVariationPrompt.txt` 与早期 `SunoPrompts.txt` 保存音乐制作提示词，原型合成曲 `WaterCourt.wav` 保留但未绑定当前音乐槽位。[音频说明与音乐接入](../WuxiaAudio/README.md) · [音频交接记录](AudioHandoff.json)
