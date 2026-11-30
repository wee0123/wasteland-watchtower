# 废土守望者（Godot 4.7.2 · C#）

> 说明：本仓库**不含美术资源**，所有场景与角色均为占位色块。

## 这是什么

第一人称叙事的 2D 横版探索游戏。玩家在一座避难所的保安室醒来，探索六处场景、拼凑实验真相，在离开前做出两个不可逆的决定。

- 状态模型：`flags` 扁平键值（bool / int / string）
- 流程模型：节点图，六种节点 `start / event / dialogue / decision / butterfly / location`（另有 `ending`）
- 表现：横版单屏场景，横向滚动，A/D 走动，靠近物件按 E 交互

## 跑起来

需要 Godot **4.7.2 .NET 版** + .NET 8 SDK。

```bash
# 编译
dotnet build

# 用编辑器打开
godot --path . -e

# 无头自检（不开窗口，约 1 秒）
godot --headless --path . -- --smoke

# 批量截图（8 张，约 5 秒）
godot --path . -- --shots
```

## 目录

```
scripts/core/     Flags、条件表达式、章节数据、节点执行器、存档
scripts/game/     GameScreen（装配）、WalkView（横版场景）
scripts/ui/       StoryBox、MapPanel、ConfirmPanel、TransitionLayer、Backlog、调试台、主界面、设置
data/chapters/    章节数据（唯一的剧情来源）
docs/             需求对照清单、运行截图
tools/            导出与模板获取脚本
```

## 文档

| 文件 | 内容 |
|---|---|
| `docs/需求对照清单.md` | **对照团队程序需求的完成度清单（策划侧请先看这个）** |
| `docs/架构说明.md` | 架构说明与踩坑记录 |
| `shouwang_requirements_v1.md`、`v2.md`（本地，未入库） | **已作废**，保留仅供追溯 |

## 导出

```bash
python3 tools/export_exe.py       # → build/（exe + pck + data_ 目录）
```

分发必须三件一起：`WatchTower.exe` + `WatchTower.pck` + `data_shouwang_windows_x86_64/`。
产物约 180 MB，未入库；需要时报出来重新生成。

## 调试入口

| 参数 | 作用 |
|---|---|
| `--smoke` | 主线自动回归，打印节点流与最终 flags |
| `--shots` | 批量截图到 `docs/shots/auto_*.png` |
| `--layouts` | 打布局探针，检查控件尺寸 |
| `--goto=<nodeId>` | 跳到指定节点（可加 `--shot`、`--px=0.5`） |
| `--resume` | 读档并打印恢复出的节点与 flags |

游戏内：`A/D` 移动、`E` 交互、`Tab` 历史、`M` 地图、`` ` `` 调试台。
