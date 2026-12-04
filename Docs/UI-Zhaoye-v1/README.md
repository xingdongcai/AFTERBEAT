# 照夜 UI V1.4

《照夜》是一套为 AFTERBEAT 武侠水庭场景制作的原创 UI。副标题《水庭问剑》，少年显示名沈照，Boss 沿用寒江客。

## 入口

- `index.html`：可双击的本地交互预览；顶部切换画面。场景图是概念展示，不是 Unity 实机截图。
- `screens/`：1920×1080 平面图与多画面总览。
- `assets/`：20 个可编辑 SVG 与同名透明 PNG；文字按钮没有烘焙文字，便于改键和本地化。
- `art/title-background.png`：标题原画，可用于运行时标题屏。
- `art/court-concept-background.png`：仅供 HUD/暂停平面稿构图展示，不能替代 3D 战斗场景。
- `世界观与故事.md`：游戏名、世界规则、人物、势力、序章对白与完整故事方向。
- `UnityHandoff.json`：主对话接入接口、职责与验证状态。
- `asset-manifest.json`：尺寸、透明通道、建议九宫格边距。

## 视觉规范

按用户最终指定的《影之刃零》水墨方向重绘：墨黑 #141618、纸白 #EEE6D8、朱红 #982F31、冷灰 #B7B7AE。标题使用大字笔锋；功能文字清晰克制。选中态是一笔浓墨，保留飞白和破边，以纸白字与小朱印标记；禁用橘金高亮、光晕、霓虹和硬几何描边。危险同时使用朱红与「危」形状，避免只靠颜色传意。

画布 1920×1080，安全边距水平 96、垂直 54。标题、菜单、章节名和胜败页使用志莽行书（Zhi Mang Xing）；功能文字使用 Noto Sans SC。开源字体及各自 OFL 许可随包附带；标题标志的 SVG 已轮廓化。原始变量字体用于可复现生成，Unity 使用静态 Regular TTF。

左上只显示生命；顶部按遭遇显示当前敌人生命；左下显示当前行程目标；右下只显示轻斩、重斩、格挡/弹反和闪避。没有节拍轨道、BPM、音乐符号，也不虚构架势和技能资源。

## 流程

标题 → 开始游戏 → 战斗；Esc → 暂停。暂停含返回游戏、操作指南、音量设置、返回标题。指南和音量页 Esc 返回暂停；标题进入的指南 Esc 返回标题。返回标题需确认，默认选中「继续行程」，确认会放弃当前行程，再次开始从关卡入口重置。

标题还提供江湖旧事与退出游戏。退出有确认；Editor 中停止 Play，独立构建调用 Application.Quit。结果页提供重新挑战和返回标题。音量页立即更新总音量、音乐、战斗、环境与界面音量。

所有 Unity 按键提示通过主控制器 readBinding 回调获取。默认映射由主对话维护：WASD 默认行走、按住 Ctrl＋WASD 跑步、J/左键轻斩、K/右键重斩、L/左 Shift 格挡、Space 闪避、Esc 暂停、R 再战。平面稿反映这组默认绑定。手柄接入后，显示回调提供的相应文字。

## Unity 文件

运行时组件：`Assets/Wuxia/WuxiaGameUi.cs`。资源：`Assets/Wuxia/Resources/Wuxia/UI/Zhaoye/`。导入器与资源检查菜单：`Assets/Wuxia/Editor/ZhaoyeUiImport.cs`。

UI 采用 IMGUI，按 1920×1080 等比缩放并居中。运行时暂停罩暗真实相机画面。主对话负责战斗门禁、Time.timeScale、音频和回调；UI 不触碰既有战斗控制器或旧节奏场景。资源按 Default、sRGB 开启、无 mipmap、Clamp、Bilinear 导入；透明组件保留 alpha。PNG 的 Sprite 九宫格参数是未来迁移 Canvas 的参考，纹理形状必须显式设为 Texture2D，NPOT 缩放设为 None，避免导入成 Cubemap 或改变 UI 原比例。图片使用独立 Resources shader，原始 PNG 不作亮度补偿。

## 来源与生成记录

本地参考：`/Users/nova/Desktop/指南.docx`；主对话「按两份文档操作项目」和当前 WuxiaBossDuel 源码。视觉参考：[《影之刃3》官方介绍](https://www.taptap.cn/app/154690/all-info)所呈现的水墨国风与肃杀江湖气质，以及[《影之刃零》官方视觉](https://pbz.s-game.com/zh-CN/)。本包为原创排版、图标和故事，未抽取参考游戏资源。

两张背景由内置 image_gen 生成；提示词完整保存在 `source/image-prompts.txt`、`source/court-prompt.txt`。图标、面板和 Logo 由代码生成；生成脚本 `source/build-assets.py`，平面导出及预览流程验证脚本 `source/export-preview.cjs`。图像原尺寸由工具返回，平面输出为 1920×1080。

## 检查记录

本地交互检查详见 `source/preview-verification.json`。Unity 资源与流程由主对话统一使用正在运行的编辑器验证，最终状态见 `UnityHandoff.json`。本包中的概念平面图不能作为真实场景美术验收证据。

UI 资源检查菜单会逐项比较 AssetDatabase 与 Resources 的类型和实际路径；失败时只同步重导入本 UI 的 PNG/TTF/shader，报告写入 `source/unity-resource-validation.json`。所有 21 张纹理、2 份字体与 1 个 shader 必须能按运行时类型加载才算通过。

Linear 项目中，图片仅在 Repaint 事件通过 Graphics.DrawTexture 与 ZhaoyeUiTexture 独立材质绘制：sRGB 采样解码后乘线性顶点 tint，直接输出 linear RGB；不调用 Legacy GUI 图像材质。设计画布的缩放平移显式应用一次，标题保持居中裁切。纯色填充按 Linear 目标转换颜色，GUIStyle 字体保持设计颜色。全屏菜单遮罩在设计画布缩放前按窗口尺寸绘制，避免宽屏或高窗两侧漏出未遮罩的场景。颜色检查脚本 `source/check-runtime-colors.cjs` 对实际截图取样，和朱红标准值及标题源 PNG 比较；不改写图片。

自定义图像绘制依据 [Unity Graphics.DrawTexture 文档](https://docs.unity3d.com/ScriptReference/Graphics.DrawTexture.html)。资源验收包含 21 张 Texture2D、2 套字体与 1 个 shader；shader 必须可支持且没有编译错误。最终 1600×900 实机复验通过：标题背景抽查 192000 个像素，最大通道误差 1；五个参考区域经同样的 sRGB 双线性缩放后均完全一致；朱红生命条最大误差 1。标题、战斗 HUD、暂停和操作指南均无缺字或裁切。报告见 `source/standalone-ui-review.json`；非 16:9 比例尚未在本轮重新截图。

## V1.3：水墨选中态与统一按键提示

规范见 `按键提示UI规范.md`，可视规范见 `按键提示规范.html` 和 `screens/12-input-hint-spec.png`。所有10类运行时界面统一键帽与功能字体，菜单焦点附独立确认键帽；死亡和胜利页新增完整 R / 方向键 / Enter / Esc 提示。返回标题仍进入确认框。详情返回按钮不再把 Esc 与动作名混成书法文字。

本轮替换 `WuxiaGameUi.cs`、预览、平面图、12个水墨组件 PNG（含新字标）和标题背景；字体和显式图像 shader 保持不变。公开接口没有变化。预览还修正了结果页 Esc 返回确认与 R 再战行为，并使用 PNG 背景模拟运行时拉伸，避免 SVG 宽键帽保留纵横比而使文字越出边框。独立编译、11屏键帽边界与流程验证已通过；本轮实机验收状态单独记录在 `source/input-hint-verification.json`，不要用上一轮截图代替。

水墨组件生成脚本为 `source/restyle-ink.py`，在基础矢量生成之后运行；PNG 导出用 `source/export-preview.cjs`。标题背景由内置 image_gen 重绘，完整提示词见 `source/ink-title-prompt.txt`；生成后复制到 `art/title-background.png` 和 Unity Resources 同名文件。选中态不含发光，色彩检查见 `source/ink-restyle-verification.json`。新版本纹理哈希见 `source/png-source-sha256-v1.3.json`；旧哈希保留为历史基线。

最终展示字体选用「志莽行书 / Zhi Mang Xing」，来自 [Google Fonts](https://fonts.google.com/specimen/Zhi+Mang+Xing)。Logo 已按该字形重新轮廓化，运行时新增 `ZhiMangXing-Regular.ttf` 并替换旧 Ma Shan Zheng；功能按键/正文继续使用 Noto Sans SC。270 个 UI 汉字覆盖检查通过，行书缺少的符号在运行时回退功能字体，见 `source/font-verification.json`。可复现顺序：`build-assets.py` → `restyle-ink.py` → `replace-display-font.py` → `export-preview.cjs`。

## V1.4 字体调整

[字体与水墨 Shader 规范](字体与水墨Shader规范.md) 定义颜色、字号、复用接口和验收边界。菜单 46、返回/确认按钮 34、大标题 112、页标题 88、功能键 22；新增 WuxiaInkText 与 ZhaoyeInkText.shader，书法字有克制飞白与墨色变化。平面稿呈现字号和颜色，GPU 字效需以主对话最新实机截图为准。新资源计数为 21 纹理、2 字体、2 Shader，共 25 项。

关卡操作：开始游戏从关卡入口启程；途中 R 或死亡后再战回到最近歇脚检查点，恢复生命及该段敌人；完整通关后再战从入口开始。经过两处歇脚点时自动恢复生命。击败寒江客只开启庭后门，走过出口才通关。

## 最终 UI 验收

V1.4 已通过1600×900和1920×929实机检查：动态书法字的纸白、缩放与末字正确，统一键帽和全屏遮罩完整。最新截图哈希、颜色结果和范围说明见 `source/standalone-ui-review.json` 与 `source/standalone-non16x9-review.json`。源码/资源冻结，由主对话统一提交。

## 连续平地关卡与跑步提示增补

当前玩法为连续普通石地平面，保留原路线、四次遭遇和两处歇脚检查点；操作文案不再要求跨桥缝或上下台阶。WASD 默认走路，按住 Ctrl 并移动跑步；Ctrl 通过 `readBinding("run")` 获取。L / 左 Shift 仍然是格挡。指南与战斗 HUD 使用已有统一键帽显示跑步，V1.4 字号、颜色、水墨选中和 Shader 不变。
