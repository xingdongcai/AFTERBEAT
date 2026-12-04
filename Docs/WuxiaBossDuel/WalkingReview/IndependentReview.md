# 最终有界 Walking：独立画面审查

结论为有限通过，可作为当前改进版交付。审查对应 2026-12-04 09:01:45 UTC（香港时间 17:01:45）完成的独立 Player 录制，共 834 帧。直接检查了原始连续关键帧，未以早期 903 帧、StopTailTrial、StopTailActive、StopTailIK 或第一次 BoundedWalking 结果替代。

| 实际帧段 | 检查内容 | 观察 |
| --- | --- | --- |
| 178、180、183、186、195、221 | 第一松键与保持 | 保留原左右脚前后关系，未出现旧版强行并脚、跨步反接或大幅突跳。 |
| 223、227、230 | 再次起步 | 从可见停姿连续进入步行，无明显单帧姿态跳。 |
| 515、517、521、524、528 | 第二次长停 | 原步行连续减速后保持腿位，没有明显支撑脚横扫。 |
| 716、718、723、733、735、739、742 | 短停及转向再起步 | 停姿稳定，再起步连贯；正常抬脚位移不计作贴地滑移。 |
| 760、762、766、769、774、792、830 | 最终停止与保持 | 维持同一只脚在前，未再出现上一版左右跨步互换或大幅低位重新排脚；停后稳定。 |

本次未见明显高抬脚悬空定格或失控续行。姿态仍偏宽，来源是原 Walking 的持姿；重定向及必要融合仍保留厘米级脚位误差，候选鞋底阈值为可达 3.5cm、备用 4cm。这里没有宣称鞋底完全锁定、零滑步、所有相位均达到精修品质或人工完整试玩。停止时间/距离与逐帧数值由另一个审查记录负责，画面结论只覆盖上述实际片段。[数值审查](RuntimeReview.json) · [实际帧报告](Runtime/Report.json) · [逐帧数据](Runtime/Frames.csv)

原始画面读取位置为 `/Users/nova/Library/Application Support/com.Unity-Technologies.com.unity.template.urp-blank/WalkingReview/frame_XXXXX.png`。该运行目录可能被之后的录制覆盖，以下哈希用于固定本次证据；归档精选画面使用 `FirstStop_*`、`SideStop_*`、`FinalStop_*` 命名，不依据旧版遗留的同名 `frame_*.png` 判断。

| 本次证据 | SHA-256 |
| --- | --- |
| `Runtime/Report.json` | `d8ba96598e0f7498130c61f436647b1444ff4941de79d072ee206b7af919bd5d` |
| `Runtime/Frames.csv` | `f8e1b362f9db5933fc2c754405e6320b93b7b1c7dc5ae47f24008886a5a9e1b0` |
| 原始 `frame_00180.png` | `e3d4ff09326742e0c7645f55dc57945ed635c6961f766fdd77fbcbcc448dde5c` |
| 原始 `frame_00528.png` | `0d4527b65b20e0c8830b33dea978faece9ba9e2769ed90fa298a2b040032ef59` |
| 原始 `frame_00774.png` | `e12af4521599d3c3b0d53adab4b5ba1a3cfd190d5f6301bd43f0ed753ff3845b` |
| 原始 `frame_00830.png` | `eb4fa417999ffd5f37a0a127261b6b2245e0b7971efa143e6d3f387782c3127d` |
| [最终停止约 0.12 秒](Runtime/FinalStop_+0.12.png) | `1283c398223ca5927a01e18efd42544b691b9a1c50a834341250456f3e5cffec` |
| [最终停止约 0.25 秒](Runtime/FinalStop_+0.25.png) | `90a05c73982795f97f954917f340ad0cc35a615f9a5a94dc27ef114a98e391d8` |
| [最终停止约 0.50 秒](Runtime/FinalStop_+0.50.png) | `b9a25dce09e2f303ab1c21bd13227d9174ac4a5ac3bac15dcaaacc5d8eb9db7c` |

审查时 `RodinFighterVisual.cs` SHA-256 为 `39aef6789ede516f6bdcdde62a3239491de1f3fb695384a2df97559e97e9e395`，`RodinAnimationSetup.cs` 为 `f6469f3709a782978f1364a78c95c517f87b9981125d3515279e686ee50cec4b`。本次审查未修改运行时代码、动作或图像，也未调用 Unity 控制桥。
