# 最终完整关卡资产口径

**版本提示：本文盘点的是平面化之前的实机版本。** 最新用户要求已改为 Y=0 连续普通石地，水面停止；最新接口、烘焙和预期数量见 `FlatOutdoorRevision.md`。下文 49 地形/53 collider/水材质实际使用口径已被新方向取代，保留供历史核对。

2026-12-04 只读盘点；依据当前 `WuxiaBossDuel.Start`、`WuxiaBossDuel.Level`、`WuxiaLegacyLevel`、`RodinFighterVisual` 和已烘焙 prefab。此表针对正常启动的完整旧地图适配关卡，不针对 `-wuxiaCombatReview` / `-wuxiaWalkReview` 测试夹具。没有执行 Unity 或修改运行时、材质、模型资源。

## 实际实例化的 Rodin 类型

推荐 ReleaseVerification 使用：**最终完整关卡实例化 12 种 Rodin prefab 类型：9 种环境、2 种人物、1 种武器。** 不使用“共有 16 个交付模型”或笼统“资产总数”。下表的放置数来自当前初始化代码，指顶层 prefab 实例，不是 Renderer、子网格、材质、文件或生成任务数量；敌人显隐随关卡流程变化。

所有路径前缀为 `Assets/Wuxia/Resources/Wuxia/Rodin/`，各类型 prefab 为 `{Role}/{Role}.prefab`。

| 类型 | 当前初始化放置数 | 用途 |
| --- | ---: | --- |
| Hero | 1 | 玩家 |
| Boss | 4 | 庭前、守桥、守门、最终 Boss 共用同一人物类型 |
| Sword | 5 | 每名人物挂载 1 把独立 Rodin 剑 |
| GateFrame | 3 | 三个独立户外门架，不连接高墙 |
| DoorLeaf | 6 | 每门左右门扇各 1 |
| Maple | 4 | 原 Rodin 树干 |
| MapleCanopy | 4 | 独立 Rodin 叶冠，与上述树干组成 4 棵树；无程序叶片 |
| Lantern | 21 | 独立宫灯；每盏另配真实 Point Light |
| Flag | 6 | 独立旗帜 |
| Rocks | 9 | 中景山石组 |
| RocksWide | 6 | 宽山石组 |
| RocksTall | 6 | 高山石组 |

环境部分合计 65 个顶层 prefab 放置，仍只有 9 种类型。不要把树干与树冠两种资源说成 8 棵完整树，也不要把四名敌人说成四种不同人物模型。

## Resources 留存与退回模型

Rodin Resources 当前有 16 种 prefab。以下 4 种不在最终 `WuxiaLegacyLevel` 布置中实例化：

| 类型 | 实际状态 |
| --- | --- |
| Steps | 旧单庭院夹具资产；完整关卡的楼梯直接复用原几何。 |
| FloorSlab | 纠正后的文本生成版可用，但户外贴图方案没有使用它铺地。 |
| WallModule | 纠正后的文本生成版可用，但户外方案没有使用它拼墙。 |
| MapleFull | 当前第二版仍为 `rejected_visual`，未作为最终完整关卡树木使用。 |

`DuelArt.Prepare` 仍预加载 Steps 与 MapleFull，旧 `DuelArt.Court` 夹具也会引用它们。因此它们是“未在最终完整关卡实例化”，**不是已从 Resources、构建包或所有测试路径删除**。完整关卡没有调用 `Court`。

`RodinSources/legacy-generations.json` 保留 4 次视觉退回记录：FloorSlab 首版、WallModule 首版、MapleFull 两版。前三个历史原始文件集在 `RodinSources/RejectedLegacy/`；MapleFull 当前第二版亦在 manifest 明确退回。最新实际树冠是独立 `MapleCanopy`，不是把退回的 MapleFull 宣称验收通过。

## 实际材质口径

12 种实际 Rodin prefab 各引用 1 个源材质，合计 12 个唯一源 `.mat` 引用；均为 URP Lit：

- Hero 与 Boss：各自 `Materials/Material_0.mat`。同目录的旧 `Materials/model.mat` 不是当前人物 prefab 的材质引用。
- 其他 10 种：各自 `Materials/model.mat`。
- 环境 9 种源材质在运行时克隆为 `_OutdoorMatte`，关闭微法线与强镜面；这不会增加 prefab 类型。三种 Rocks 的 BaseMap 替换为 `RockPainted.png`，MapleCanopy 使用 `MapleCanopyMuted.png`。宫灯保留发光贴图，暖光另由 Point Light 提供。

非 Rodin 的地形/背景/水面使用 5 个持久环境材质：`OutdoorPainted/StonePainted.mat`、`RockPainted.mat`、`SkyPainted.mat`，以及 `ShallowWater.mat`、`PoolWater.mat`。石面/岩面是 URP Lit；天空曲面复用原 `ClockyardBackdrop` shader；水面是 MIT Uber Stylized Water。另有运行时 DuskSky 天空盒材质和战斗/VFX/UI 的动态材质，**不报告混合的运行时材质总数**。

## 地形与水面说明核对

- `WuxiaLegacyCollision.prefab` 实际保存 49 个 `terrainMeshes` 和 49 个 `groundColliders`。运行时直接挂原网格并换贴图；断桥间隙和原楼梯保持，取消旧高墙、顶棚、室内柱。三门组有 4 个 blocker（2+1+1），物理 Collider 总数为 53。
- `PhysicsBake.json` 的 `artSurfaces: 250` 是保留下来的旧 surface 元数据，最终 Dress 不用它实例化 FloorSlab/WallModule。旧 notes 中“3 gate blockers”和 Baker 的“Rodin surface placements”文字不能作为最终数量证据；准确口径是“三门组、4 blocker、49 原地形网格”。这里保留原烘焙报告，不修改历史证据或冻结源码。
- `SOURCE.json` 当前记录 3 项兼容补丁：可选 planar asmdef、GetEntityId API、Forward+ 实际 screen UV。三项 installed hash 均与当前文件匹配。生成版主 shader 保持上游字节一致，不能说全部 HLSL 未改。
- 实际代码为 128px HDR 自有 cubemap、临时启用实时捕获、5 秒超时、成功转 Custom、恢复原质量开关。`INTEGRATION.txt` 与最终实机日志一致；原质量资产未改。
- 水面已通过的实机证据和单点 cubemap 视差/时序限制仍以 `WaterReflectionReview/Review.json` 为准，不扩写成精确动态镜面。
