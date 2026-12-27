# AvatarStudio Avatar Edit Skill v0.1

**FROZEN — v0.1**

支持 Codex 和 Claude Code 的项目级安装。两个客户端共用一个 Skill 发行源，使用相同的运行器、Unity Editor 源码及 SHA-256 清单。

用户指定 Unity 工程路径、底模 Prefab、替换部件 Prefab 和全新输出路径。AI 分析骨架层级与静止姿态，生成骨骼对应表，再按授权将部件添加到底模副本。用户决定改模目标和最终外观。

- Bone Array Remap 只重映射骨骼引用，保留部件槽序、权重索引和蒙皮权重数值。
- 逐槽校验 Bindposes 与目标骨架的坐标空间，复用原 Mesh，不重算权重或绑定矩阵。
- 保存后的检查涵盖 BlendShape 名称、帧、权重和变形数据，以及材质和主纹理引用。

## 验证状态与限制

v0.1 已验证两个项目级安装入口和合成输入的 Unity 规划接口。**发行版完整装配与磁盘重载复验尚未完成，Codex 和 Claude Code 客户端自动发现尚未独立验证。** 不据此宣称兼容任意商业 Avatar。

每个输入限单个 SkinnedMeshRenderer、单材质槽、可读主纹理，每个 Mesh 最多 4096 个顶点。骨架层级和静止姿态必须能够明确对应。暂不支持任意复杂组件或非同构骨架。完整限制见文末。

## 运行环境

适用于 Windows、PowerShell 7、Python 3.12+ 和 Unity 2022.3。编译验证使用 2022.3.22f1。选择与 ProjectSettings/ProjectVersion.txt 相符的编辑器。无需 pip 或 SDK。仅使用已导入、可编译、可信且已备份的工程副本。运行 Editor 会触发工程自身的脚本及导入过程。

## 项目级安装

在 PowerShell 设置下面变量。工程和工作区使用绝对路径，工作区可以是工程根目录。两个 Agent 入口按需选用，互不依赖。

```powershell
$skill = (Resolve-Path -LiteralPath (Read-Host '发行目录')).Path
$workspace = (Resolve-Path -LiteralPath (Read-Host '工作区')).Path
& "$skill/scripts/install-codex.ps1" -Root $workspace
& "$skill/scripts/install-claude.ps1" -Root $workspace
```

安装到 .agents/skills/avatarstudio-avatar-edit/ 或 .claude/skills/avatarstudio-avatar-edit/，均复制同一份清单及全部发行文件。既有目录拒绝覆盖。安装后可将 $skill 指向任一已安装目录。安装器不修改全局配置。部署 Unity 工具是另一项写入，需获得用户授权，先关闭工程。

```powershell
$project = (Resolve-Path -LiteralPath (Read-Host '独立工程副本')).Path
$unity = (Resolve-Path -LiteralPath (Read-Host 'Unity.exe')).Path
& "$skill/scripts/install.ps1" -Target Unity -Root $project
```

工具部署在 Assets/Editor/AvatarStudioEdit。保持项目默认 Editor 编译边界，避免自定义 asmdef 屏蔽 UnityEditor。只预检时跳过部署。

## 调用

对 Agent 说明“请用 avatarstudio-avatar-edit，将我指定的部件绑定到底模副本，输出新 Prefab 并重载验证”，同时提供下面的参数。每次选择一种模式。输入路径和输出路径区分于操作系统路径，统一写作 Assets/目录/文件.prefab。输出父目录必须已存在。

```powershell
$base = Read-Host '底模 Prefab'
$part = Read-Host '部件 Prefab'
$output = Read-Host '全新输出 Prefab'
$report = Read-Host '工程外尚不存在的报告目录绝对路径，父目录须存在'
$mode = 'check'  # 按目标改为 plan 或 assemble
python -I -S -B "$skill/scripts/run.py" --mode $mode --project $project --unity $unity --base $base --part $part --output $output --report $report
if ($LASTEXITCODE -ne 0) { throw '停止，查看参数、error.txt 和 unity.log' }
Get-Content -LiteralPath "$report/result.json"
```

check 不运行 Unity。plan 只分析并生成计划。assemble 在同一任务内重做计划、保存并重新加载。查看 [执行规则](SKILL.md) 和 [状态判断](references/pitfalls.md)。保存输出仍引用源网格、材质及纹理，请一起保留。若保存后验证失败，不使用该文件。

## 已支持边界

- 两个不同的 Prefab，各有独立 Mesh 和一套层级路径相同的骨架。根为单位变换，名称不含斜杠，渲染器是根的直接叶子子节点，部件渲染器名与底模根下对象不冲突。每个输入一个启用的 SkinnedMeshRenderer，仅支持 Transform 和该渲染器。带 Animator、脚本、额外组件、多渲染器、非同构骨架等输入会停止。不要为了运行而删除用户组件。
- 每个 Mesh 最多 4096 顶点、单三角形 SubMesh、无退化面、单材质及可读主 Texture2D（最多 1048576 像素）。允许无形态、单帧或多帧。每个网格最多 4096 帧，帧数乘顶点数不超过 131072。每次快照最多 512 个对象。只支持工程 Assets 内的依赖。不自动更改导入设置。
- 含 meta 的审计路径最多 64 个，单文件 ≤ 8 MiB。共享 60 秒、64 MiB 逻辑工作区、16 MiB 文本、16 MiB 记录预算。计时覆盖同一次命令的所有 Editor 启动。逻辑计费含固定预留及文件读取，不限制整个 Editor 物理内存。首次导入耗时长可能超时。超时终止本次 Editor，保留日志，手工复核副本。
- 仅处理新增部件，暂不支持移除旧部件、穿模修正、材质合并或发布。查看 [功能对应表](SOURCE_MAP.md)。
