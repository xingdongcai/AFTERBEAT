# 照夜 · 字体与水墨 Shader 规范 V1.4

沿用用户指定的《影之刃零》水墨方向。展示字使用志莽行书，选中仍是一笔墨迹；字效只增加飞白、墨色浓淡和少量笔画边缘积墨，不产生发光、光晕、闪烁或橙色描边。字体与按键规范共同覆盖标题、暂停、指南、设置、故事、确认、胜利和死亡页面。

## 颜色与字号

所有字号是 1920×1080 设计画布单位，随画布等比缩放。颜色是显示空间 sRGB 输入；主色为纸白，不使用纯白高亮。

| 用途 | 颜色 | 字号 | 字体 / 字效 |
| --- | --- | --- | --- |
| 暂停、胜利、死亡大标题 | #EEE6D8 | 112 | 志莽行书 / Heading |
| 指南、设置、故事页标题 | #EEE6D8 | 88 | 志莽行书 / Heading |
| 确认框标题 | #EEE6D8 | 76 | 志莽行书 / Heading |
| 普通菜单项 | 默认 #CEC9BF，选中 #EEE6D8 | 46 | 志莽行书 / Menu |
| 确认项、返回按钮 | 默认 #CEC9BF，选中 #EEE6D8 | 34 | 志莽行书 / Menu |
| 标题章节名 | #EEE6D8 | 40 | 志莽行书 / Menu |
| 玩家 / 敌人名 | #EEE6D8 | 38 / 48 | 志莽行书 / Menu |
| 当前行程目标 | #EEE6D8 | 34 | 志莽行书 / Menu |
| 功能键、页脚动作说明 | 键名 #EEE6D8，说明 #B7B7AE | 22，长键名最低 20 | Noto Sans SC / 无纹理破坏 |
| 操作说明 | #B7B7AE | 22 | Noto Sans SC / 无纹理破坏 |
| 菜单副说明 | #B7B7AE | 20 | Noto Sans SC / 无纹理破坏 |

危险提示、敌方血条继续使用朱红 #982F31。死亡大标题不再使用灰暗的次级文字色。图形资源的破边、细线可以保持原有较暗纸色，以免所有元素争抢注意力。

## 可复用实现

- Shader：`Assets/Wuxia/Resources/Wuxia/UI/Zhaoye/ZhaoyeInkText.shader`，名称 `AFTERBEAT/UI/InkText`。
- 绘制组件：`Assets/Wuxia/WuxiaInkText.cs`，类型 `MidnightMusicRoom.WuxiaInkText`。
- 已接入：`WuxiaGameUi.Text()` 的书法字，以及标题 `logo-zhaoye` 字标。键帽、正文仍走原本清晰的 GUIStyle。
- 适用范围：当前 IMGUI 画布上的动态字体和透明字标。不是未经接入即可支持 TextMeshPro、SDF 或 Canvas 裁切的替代材质。

| 参数 | 含义 | 大标题 Heading | 菜单 Menu |
| --- | --- | --- | --- |
| `_Dryness` | 飞白造成的覆盖率变化 | 0.16 | 0.07 |
| `_Grain` | 笔画内部墨色变化 | 0.10 | 0.045 |
| `_InkSpread` | 邻近边缘少量积墨 | 0.12 | 0.08 |
| `_GrainScale` | 局部笔画纤维尺度 | 0.65 | 0.65 |
| `_InkColor` | Vector 属性传入线性空间 RGBA，alpha 不变 | 由文字色决定 | 由文字色决定 |
| `_PreserveTextureRGB` | 是否保留透明字标自身颜色 | 字标为 1，字体为 0 | 字体为 0 |

噪声绑定局部字形坐标，不读取时间，因此不会闪烁。透明度使用 `SrcAlpha / OneMinusSrcAlpha`，无叠加发光通道。每个实例持有自己的材质；颜色、飞白等可按每条文字设置，不修改字体共享材质。

```csharp
// 初始化一次；销毁时调用 Dispose()。
ink = new WuxiaInkText(Resources.Load<Shader>("Wuxia/UI/Zhaoye/ZhaoyeInkText"));

// OnGUI：先绘制背景和普通 UI，再在末尾统一 Flush。
ink.Begin();
ink.Label(new Rect(148,156,1600,100), "江湖旧事", brushFont, 88,
    paperDisplayColor, TextAnchor.MiddleLeft, WuxiaInkText.Paint.Heading);
ink.Label(new Rect(200,600,320,80), "重新挑战", brushFont, 46,
    paperDisplayColor, TextAnchor.MiddleLeft, new WuxiaInkText.Paint(.07f,.045f,.08f));
ink.Flush(GUI.matrix); // 使用现有设计画布到屏幕的矩阵
```

只在 Repaint 入队和绘制。字体字形通过 TextGenerator 生成并缓存，动态字体图集重建后重建 UV。Unity 6000.6 的 uGUI Text 使用完整顶点数组，本实现保持一致，不删除最后四个顶点，避免丢失最后一字。参考：[Unity uGUI Text 源码](https://github.com/Unity-Technologies/uGUI/blob/main/com.unity.ugui/Runtime/UGUI/UI/Core/Text.cs)。

字体颜色在绘制前只做一次 sRGB → Linear；字标纹理维持 Default、sRGB=true。原图片 Shader 和 Fill 路径不改。当前字体不包含的装饰符号继续回退 Noto Sans SC；Shader 缺失或不支持时输出错误日志并使用普通字体显示。

## HUD 关卡接口

快照新增 `string enemyName`、`string levelObjective`、`bool showEnemyHealth`。两个字符串都为空时兼容原单场寒江客 HUD。关卡探索必须提供目标文字并设 `showEnemyHealth=false`；遭遇时设置敌人名称并设为 true，生命数值继续使用既有 `bossHealth/bossMaxHealth`。

目标在左下角“水庭问剑 / 当前行程”下方显示，建议不超过 12 个汉字，例如“穿过长廊”“穿过石径”“击败守门剑客”。顶部敌方条只在当前遭遇需要时出现。不增加架势条，不改变主控制器。

## 验证边界

隔离 C# 编译通过；平面稿的 11 个界面及键帽边界、鼠标/键盘导航回归通过。当前字库包含 UI 源码使用的 280 个汉字。HTML 平面稿展示颜色、字号与字形，不模拟 GPU 水墨 Shader；Shader 的可见性、位置、最后一字与颜色已通过本版两种比例独立包截图验收，透明边缘完成目检。旧 V1.1 的像素验收不能替代本轮验收。

## 实机字色修正记录

首轮 V1.4 的 1600×900 实机图中，动态字体比字标偏暗、偏黄；亮部采样约为 (216,200,173)，接近目标 #EEE6D8 的线性数值直接显示。调用端已经 `.linear`，而 ShaderLab 的 `Color` 属性在传给 HLSL 时又作转换。因此仅将 `_InkColor` 改为 `Vector`，保留已转换的数值；纹理、飞白参数、字体字号和布局不变。[Unity 官方颜色/向量属性说明](https://docs.unity.com/en-us/engine/6000.0/manual/materials-and-shaders/shaders/writing-custom/shader-writing/writing-shader-change-properties/sl-properties-in-programs)。复验以 `source/standalone-typography-colors.json` 为准，首次问题证据保留在 `source/standalone-typography-before-fix.json`。

2026-12-04 14:53（香港时间）重拍复验：1600×900 的 5 组字标/动态字体亮部采样全通过。死亡大字亮部均值约 (235.58,227.68,213.78)，与字标约 (235.73,227.77,213.88) 一致，符合纸白加少量纹理变化；Title/Pause/Defeat 已再次目检，未见缺字和裁切。此为14:53阶段记录；1920×929随后已完成以下最终验收。

## 最终实机验收

2026-12-04 最终 UI：1600×900 与 1920×929 均通过。非16:9 的12个页面逐一目检，字形等比缩放、末字、键帽和确认布局完整；画布外两侧的暂停、指南、设置与确认遮罩均有实际压暗，没有裸露侧边。两比例的字体纸白与字标一致。标题背景分别采样180,000和192,448像素，最大通道误差均为1；朱红血条误差1。非整数画布的图片绘制边界需按实际像素取整后比较，原始错误采样诊断已留档，验收阈值未放宽。

最终报告为 `source/standalone-ui-review.json`，其中记录两批实际截图的SHA256与时间；比例报告为 `source/standalone-non16x9-review.json`。UI源码和资源冻结，主对话统一提交。本验收范围是UI，不代替完整关卡、动画或水面的验收。
