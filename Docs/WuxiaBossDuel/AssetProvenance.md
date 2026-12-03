# 《照夜 · 水庭问剑》资产来源记录

核对日期为 2026-12-04，覆盖 `WuxiaBossDuel` 当前接入的模型、动作、UI、字体、环境、特效和声音。生成任务以工程中的 JSON 清单为准，运行资源以实际 prefab、动画复制脚本和 AudioProfile 绑定为准。

| 内容 | 来源与加工 | 工程证据 |
| --- | --- | --- |
| 少年、黑衣剑客与独立直剑 | 用户指南的单件参考图经过 Rodin Gen-2.5 生成。角色再做 BANG 拆件、去除身体上合并的兵器部件，并重新绑定骨骼 | `RodinSources/generations.json`、`Assets/Wuxia/Editor/RodinParts/`、`Assets/Wuxia/Resources/Wuxia/Rodin/` |
| 古枫、宫灯、战旗、三种山石、石阶 | Rodin 单件生成；Unity 做尺度、材质、布局与灯光处理 | 两份生成清单、对应各角色目录中的 FBX、贴图和 prefab |
| 角色动作 | Quaternius Universal Animation Library 与 KayKit Character Animations 的现有 Humanoid 动作，重定向到 Rodin 骨架 | `Assets/Wuxia/Editor/RodinAnimationSetup.cs` |
| 标题原画与 UI 构图概念图 | 内置 image_gen 生成二维背景 | `Docs/UI-Zhaoye-v1/source/image-prompts.txt`、`source/court-prompt.txt` |
| UI 图标、墨色面板、边框与标志 | 本项目代码生成 SVG，再导出 PNG；文字使用随包开源字体 | `Docs/UI-Zhaoye-v1/source/build-assets.py`、`asset-manifest.json` |
| 水面、石板细节、天空与枫叶 | Unity 程序网格、噪声贴图和着色器；古枫保留 Rodin 树干，并补充程序叶片 | `Assets/Wuxia/DuelArt.cs`、`Resources/Wuxia/Environment/` |
| 剑迹、火星、水滴、预警与命中反馈 | 项目运行时网格及透明 Shader；表现方向稿通过 image_gen 生成 | `Assets/Wuxia/WuxiaCombatEffects.cs`、`Resources/Wuxia/VFX/`、`Docs/WuxiaBossDuel/VFXRedesign/` |
| 短音效与环境循环 | 本项目确定性音频合成脚本生成，30 类音效共 70 个变体，另有 3 条立体声环境循环 | `Tools/Audio/generate_wuxia_audio.py`、`Docs/WuxiaAudio/audio-manifest.json` |
| 背景音乐 | 当前四个正式音乐槽位留空；已有 Suno 提示词供后续曲目制作 | `Assets/Wuxia/Resources/Wuxia/Audio/WuxiaAudioProfile.asset`、`Docs/WuxiaAudio/SunoPrompts.txt` |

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

任务 ID、裁图和筛选部件可以交叉核对。PBR 材质经 `RodinAssetSetup.cs` 转为 URP Lit，粗糙度转换为 smoothness 并与 metallic 合并贴图。角色尺度与正面朝向在独立 Visual 层修正。旧初次绑定记录用于追踪加工历史，当前角色 prefab 引用拆分后重新绑定的 FBX。两份任务清单分别记录首批资产与补充山石。[首批生成清单](RodinSources/generations.json) · [补充山石清单](RodinSources/environment-generations.json)

2026-12-04 查阅的 Hyper3D 官方服务条款第 5(b) 节允许在协议、适用法律及相关第三方条款范围内使用 Rodin 输出，并说明服务方不保证输出的著作权资格或第三方权利状态。第 2 节同时说明导出用途与订阅方案有关。生成任务记录证明了模型的制作过程，账户具体订阅合同和参考图原始权利凭证尚未在本仓库中核验。实际对外使用应结合该账户适用条款与参考素材权利记录判断。[Hyper3D 官方服务条款](https://hyper3d.ai/legal/terms)

Hyper3D 另有官方 Copyright License 页面，具体授权受其适用产品、购买内容与限制条款约束。该页面保留 `[module]`、`[Price]` 等模板字段，因此此记录只提供官方文件入口，资产授权范围仍以实际适用协议为依据。[Hyper3D 官方 Copyright License](https://hyper3d.ai/legal/copyright-license)

**Humanoid 动作**

当前复制脚本从工程已有的两个 FBX 提取十个动作。脚本保留动作来源名称，完成 Humanoid 重定向、循环设置和朝向校正。

| 运行时动作 | 来源文件 | 原始 clip |
| --- | --- | --- |
| Idle | `Quaternius_UAL1_Standard.fbx` | `Armature\|Idle_Loop` |
| Walk | `Quaternius_UAL1_Standard.fbx` | `Armature\|Jog_Fwd_Loop` |
| Dodge | `Quaternius_UAL1_Standard.fbx` | `Armature\|Roll` |
| Hurt | `Quaternius_UAL1_Standard.fbx` | `Armature\|Hit_Chest` |
| Death | `Quaternius_UAL1_Standard.fbx` | `Armature\|Death01` |
| Light | `KayKit_Medium_Combat.fbx` | `Melee_1H_Attack_Slice_Horizontal` |
| Heavy | `KayKit_Medium_Combat.fbx` | `Melee_1H_Attack_Slice_Diagonal` |
| Thrust | `KayKit_Medium_Combat.fbx` | `Melee_1H_Attack_Stab` |
| Guard | `KayKit_Medium_Combat.fbx` | `Melee_Blocking` |
| Parry | `KayKit_Medium_Combat.fbx` | `Melee_Block_Hit` |

Quaternius 的 Universal Animation Library 官方页面标注 CC0，并说明可用于个人、教育和商业项目。工程原有 `Assets/MidnightMusicRoom/Resources/Animation/CombatReadabilityV47/SOURCE-LICENSE.txt` 记录了该库及旧 Jab/Cross 改编，当前十动作映射以以上表格和 `RodinAnimationSetup.cs` 为准。[Quaternius 官方动画库页面](https://quaternius.com/packs/universalanimationlibrary.html)

Kay Lousberg 的 Character Animations 官方页面标注 CC0，说明可用于个人与商业项目、无需署名，并支持重定向到其他 Humanoid 角色。当前工程使用其中的 Medium Combat FBX，以上表格明确记录实际提取的五个剑术动作。[KayKit 官方动画页面](https://kaylousberg.com/game-assets/character-animations) · [作者发布页与许可标记](https://kaylousberg.itch.io/kaykit-character-animations)

两个动作库的作者、官方许可声明、源 FBX 路径、十个 clip 映射和改编方式统一保存在运行时动画目录中。原有 KayKit FBX 旁未发现独立包内许可文件，记录明确使用本次直接查阅的作者官方声明作为来源证据。[动作来源与许可记录](../../Assets/Wuxia/Resources/Wuxia/Rodin/Animations/SOURCE-LICENSE.txt)

**字体、二维稿与运行时图形**

Ma Shan Zheng 用于标题笔锋，Noto Sans SC 用于功能文字。运行时目录随附两个 SIL Open Font License 1.1 文本，分别保留 Ma Shan Zheng Project Authors 与 Adobe 的版权标记。UI 标志基于字体轮廓化生成。字体文件及许可均在 `Assets/Wuxia/Resources/Wuxia/UI/Zhaoye/`，设计源文件位于 `Docs/UI-Zhaoye-v1/`。

image_gen 生成的 `title-background.png` 用于标题。`court-concept-background.png` 用于平面布局审阅。UI 图标、边框、按钮状态与标志由 `build-assets.py` 绘制，SVG 与 PNG 成对保存。提示词、原始生成图、导出脚本和资产清单构成制作记录；美术说明中的参考游戏链接用于视觉方向研究。[UI 制作说明](../UI-Zhaoye-v1/README.md) · [UI 资产清单](../UI-Zhaoye-v1/asset-manifest.json)

VFX 的三张 image_gen 方向稿及提示词保存在 `VFXRedesign/Concepts/` 与 `Prompts/`。运行效果由项目代码创建剑迹网格、粒子网格与预警几何，并使用 `Ribbon.shader`、`Particle.shader`。环境采用 `WeatheredSurface.shader`、`DuskSky.shader` 和 `DuelArt.cs` 生成的水面、石板与枫叶。生成方向稿、运行时代码和 Rodin 网格各自保留可追溯文件。[VFX 设计与制作记录](VFXRedesign/DesignSpec.md)

**声音与音乐**

音效和环境声的来源是 `Tools/Audio/generate_wuxia_audio.py` 的确定性合成过程。脚本、清单、PCM WAV、峰值与循环接缝验证记录均保存在工程中。当前音库共 73 个 WAV，格式为 48 kHz、16-bit PCM，短音效单声道，环境声立体声。[音频说明](../WuxiaAudio/README.md) · [音频清单](../WuxiaAudio/audio-manifest.json) · [离线验证](../WuxiaAudio/OfflineValidation.json)

`titleMusic`、`battleMusic`、`victoryMusic`、`defeatMusic` 四个槽位当前留空。Suno 文件保存后续生成提示词，曲目文件及其服务授权记录待实际曲目接入时补充。原型合成曲 `WaterCourt.wav` 仍在资源目录，当前音频控制器通过 AudioProfile 的槽位选择音乐。[音频交接记录](AudioHandoff.json)
