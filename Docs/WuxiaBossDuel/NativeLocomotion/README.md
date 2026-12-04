# 当前原生骨骼与动作

当前来源以 Assets/Wuxia/Editor/AnimationSources/Native/SOURCE.json 为准。两角色分别由原始 Rodin 身体模型、整体转正后的输入重新生成原生骨架和动画，启用 Rodin in_place 导出；模型与动作在同一次任务中输出。

根因：原输入脸朝 −Z，违反 Rodin 的 +Z forward 要求；此前 Unity 又将 Hips 用作 root motion 节点，抽掉了原骨骼高度和旋转。现按官方输入方向重新绑定，并保留全部原片髋骨曲线。

- GroundDiagnostic.txt：每角色 810 项 source/runtime 骨骼变换比较，角度差和缩放差为 0。Idle 脚底接近 Y=0。
- OriginalHero / OriginalBoss：当前输出直接采样的源模型；只改变检视相机和灰材质。
- Runtime/Native-Walk-Run.mp4：实际游戏控制器的起步、转身、停止与跑步录屏。
- InputFacing：原始上传模型的 +Z/−Z 方向证据；InputOrientation.json 记录整体刚性转正和前后哈希。
- TravelReference：正确方向的非原地 Rodin 输出，只用于测量自然行进速度；不在游戏中播放。当前 067 跑步按实际 3.6m/s 匹配速率。
- RejectedWrongFacing、HistoricalSourceExperiments：被替代的历史记录，不能作为当前展示。

官方要求：https://docs.hyper3d.ai/en/api-specification/rigging
