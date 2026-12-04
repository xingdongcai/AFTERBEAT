# 平面户外版（最新方向）

用户最新要求覆盖此前保留地形高差和水面的方案：移除全部地面高台，改为连续平面；水域改普通地面贴图。本轮保留原路线/流程位置的 XZ，不再保留旧桥缝、楼梯高度或上下层。

## 烘焙与接口

- 菜单：`AFTERBEAT/Bake Wuxia Flat Outdoor Level`。原 `Bake Wuxia Legacy Level` 菜单也执行相同的新流程。
- `WuxiaLegacyLevel.BuildMode` 为 `FlatOutdoor`，烘焙 prefab 标记 `flatOutdoor=true`。运行时拒绝载入旧未重烘焙的高差 prefab，避免旧资源与新坐标混用。
- Baker 仍调用原 BuildFree / BuildLevel / BuildApproachRamp / E 来源几何以获取实际路线、门位置和来源记录；然后删除旧地形导出对象，仅输出 Y=0 的连续顶面 MeshCollider。没有厚板侧面、裙边、桥缝或台阶。
- 地面以原路线中心附近 `(31,0,23)` 为中心，480m 见方，延伸到 180m 半径天空曲面之外，没有可见的高台边缘。使用现成 CC0 手绘土地图 `OpenGround/Soil`；原 PNG 字节不变。平面细分为 8×8 网格，仅缩短碰撞三角形边长，所有顶点仍为 Y=0。连续地面范围内均可站立，不添加看不见的墙强迫窄路。
- 三门的 XZ/旋转与原值相同，整个门组及其 blocker 平移至地表。门数 3、阻挡体 4；新导出的地面 mesh/collider 各 1，因此预期总 collider 数为 5。最终数量由主侧重烘焙报告确认。

| 接口 | 新位置（米） |
| --- | --- |
| Spawn | (0, 0, -10.6) |
| FirstCheckpoint | (0, 0, 14.6) |
| UpperCheckpoint（保留旧 API 名） | (35.7, 0, 53.4) |
| GuardPositions | (30.6, 0, 51.6)、(33, 0, 48.6) |
| BossSpawn | (55.2, 0, 53.4) |
| Exit | (58.8, 0, 63.376) |

WorldBounds、GuardBounds、BossBounds 的中心 Y 也全部为 0，XZ 范围不变。`TryGroundHeight` 保留对烘焙地面 collider 的近距离向下查询；`IsWaterAt` 永远 false；`WaterSurfaceHeightAt` 保留接口，返回实际地面高度（无命中时返回本地 Y=0 的世界高度）。主控负责更新其自身的遭遇、重力和流程测试。

## 美术与历史证据

Rodin 人物、门、灯、旗、完整枫树和少量山石继续使用；所有独立道具的落地点归零。天空/远山仍是已有绘画素材。此次没有新增模型、图像生成或付费任务。

完整关卡不再调用 Water / OuterWater，不创建水 Renderer、反射探针或临时质量开关，也不保留水域检测；对应脚步/VFX/音效经 `IsWaterAt=false` 选择普通地面分支。开源水文件与早期实机验证保留作历史来源，但不是本轮最终场景的视觉功能。

此前 `ProductionPlan`、`FinalRuntimeAssetInventory`、`PhysicsBake` 与 `WaterReflectionReview` 中的 49 地形、53 collider、保留桥缝/下层和水面通过记录属于之前的高差版本；不能作为当前平面版数量或实机验收。主集成已重新 Bake：1 个连续平面地面、3 组门和 4 个门阻挡体。新平地流程 139 项、四战全路线 58 项通过，FlatOutdoorReview 已更新土地图截图。
