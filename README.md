# VRChat AvatarStudio Skills

AvatarStudio 的目标是让用户通过 AI 在 Unity 工程副本中分析 VRChat 模型、规划骨骼适配，并验证保存后的装配结果。

## AvatarStudio Avatar Edit v0.1

[AvatarStudio Avatar Edit](skills/avatarstudio-avatar-edit/README.md) 是当前冻结的基础改模 Skill。它分析底模和部件的骨骼层级与静止姿态，将部件的骨骼引用映射到底模副本，保留蒙皮权重、BlendShape、材质和纹理。装配模式会保存新 Prefab 并在独立 Editor 进程中重载检查。

## 项目级安装

在 Windows 上使用 PowerShell 7、Python 3.12+ 和与工程版本匹配的 Unity 2022.3。在仓库根目录运行以下命令，按需选择一个安装入口。两个客户端使用同一份发行文件。

```powershell
$workspace = (Resolve-Path -LiteralPath (Read-Host '目标工作区')).Path
$skill = './skills/avatarstudio-avatar-edit'

# Codex
& "$skill/scripts/install-codex.ps1" -Root $workspace

# Claude Code
& "$skill/scripts/install-claude.ps1" -Root $workspace
```

安装器会校验 [SHA-256 清单](skills/avatarstudio-avatar-edit/SHA256.csv)，已有目录不会被覆盖。若检出后校验失败，请检查 Git 是否自动转换了换行符。只对可信、已备份的独立工程部署 Editor 工具。详见 [部署与调用说明](skills/avatarstudio-avatar-edit/README.md)。先用 `check` 预检路径，再用 `plan` 检查映射，确认目标后使用 `assemble`。

## 能力边界与验证状态

- 每个输入限一个 SkinnedMeshRenderer、单材质槽、可读主纹理和最多 4096 个网格顶点。要求骨架路径与静止姿态可明确对应。仅支持 Transform 与该渲染器。
- 当前只添加蒙皮部件，不移除原衣物，不处理任意复杂组件、非同构骨架、穿模或 SDK 上传。
- 已验证项目级安装和合成资产的 Unity 规划。发行版完整装配与重载、两个客户端的自动发现、真实商业模型兼容性尚未独立验证。

[MIT 许可证](skills/avatarstudio-avatar-edit/LICENSE)
