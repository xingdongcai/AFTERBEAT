# 照夜 UI V1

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

遵循原《武侠参赛版美术与 UI 指南》的六色工作值：墨黑 #25282D、青灰石 #59636B、纸白 #D9D5CB、朱红 #982F31、暖灯金 #D99A4B、冷雾灰 #A7ADB0。标题使用大字笔锋、疏排英文和一枚红印；功能文字清晰克制。主交互是暖金细菱形加浅墨刷底；危险同时使用朱红与「危」形状，避免只靠颜色传意。

画布 1920×1080，安全边距水平 96、垂直 54。标题、章节名使用 Ma Shan Zheng；功能文字使用 Noto Sans SC。开源字体及各自 OFL 许可随包附带；标题标志的 SVG 已轮廓化。原始变量字体用于可复现生成，Unity 使用静态 Regular TTF。

左上只显示生命；顶部是寒江客生命；右下只显示轻斩、重斩、格挡/弹反和闪避。没有节拍轨道、BPM、音乐符号，也不虚构架势和技能资源。

## 流程

标题 → 开始游戏 → 战斗；Esc → 暂停。暂停含返回游戏、操作指南、音量设置、返回标题。指南和音量页 Esc 返回暂停；标题进入的指南 Esc 返回标题。返回标题需确认，默认选中「留在水庭」，确认会放弃当前决斗，再次开始从起点重置。

标题还提供江湖旧事与退出游戏。退出有确认；Editor 中停止 Play，独立构建调用 Application.Quit。结果页提供重新挑战和返回标题。音量页立即更新总音量、音乐、战斗、环境与界面音量。

所有 Unity 按键提示通过主控制器 readBinding 回调获取。默认映射由主对话维护：WASD 移动、J/左键轻斩、K/右键重斩、L/左 Shift 格挡、Space 闪避、Esc 暂停、R 再战。平面稿反映这组默认绑定。手柄接入后，显示回调提供的相应文字。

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
