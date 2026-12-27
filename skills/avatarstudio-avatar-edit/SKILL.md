---
name: avatarstudio-avatar-edit
description: Analyze two skinned Unity Prefabs, plan a rest-pose checked bone remap, attach a part to an avatar copy and verify the saved Prefab. Use for VRChat avatar clothing fitting, bone array remapping and skinning preservation. 用于人形底模与蒙皮部件的分析、适配、装配及磁盘重载验证。
---

# AvatarStudio Avatar Edit

用户决定目标、选用部件和审美。你负责检查输入、制定计划、执行获准的装配、比对证据和说明限制。只处理用户明确指定的可信 Unity 工程副本。本版向底模添加一个蒙皮部件，不删除原有衣物或身体。

## 收集输入

确认工程和匹配的 Unity.exe 绝对路径、底模及部件的 Assets 相对 Prefab 路径、新输出 Prefab 路径、工程外的新报告目录。缺失或歧义时询问用户，不搜索素材库。先读 [使用说明](README.md) 和 [容易出错的地方](references/pitfalls.md)。路径以本 SKILL.md 所在目录为起点定位工具。

## 执行顺序

1. 检查用户授权范围、备份和工程关闭状态。默认运行 scripts/run.py 的 check 模式，不启动 Unity。PREFLIGHT_ONLY 只代表输入与路径预检。未知工程可能自动执行编辑器代码，不对不可信工程启动 Unity。
2. 仅在用户授权部署工具的工程副本中运行 scripts/install.ps1 -Target Unity，核对 unity/Analyze.cs 与 unity/Fit.cs 哈希。已有相同版本可直接使用。不要覆盖工具、输入或已有输出。
3. 分析请求用 plan。读取 Preview/base.json、part.json、plan.json 和 compatibility.json。报告骨架、父级、姿态、权重、帧、材质和纹理引用，列出每个源槽、目标路径、目标底模槽和误差。以 compatibility.json 为最终规划判断。仅规划时到此停止。
4. 用户明确要求实际装配且范围清晰时用 assemble。该模式已内置 Preview，执行同一计划的复核、骨引用重定向、新文件保存和独立 Editor 重载。若另跑过 plan，先复核输入和目标没有变化。每次运行使用新报告目录。禁止自行扩展容差、改权重、按名称猜骨或覆盖资产。
5. 检查 result.json、三个进程的 unity.log 和 metrics.json，比较 before、after-assembly、after-reload 三份摘要与 Reload/assembled.json、verified-map.json。逐项报告骨槽、Bindpose、权重、形态及材质纹理。仅 assemble 且 verified 为 true 才能报告已完成磁盘复验。CONDITIONAL 必须留给用户审核。
6. 异常、超时、超限、目标冲突、未知映射或重载不一致均停止。保留日志和失败输出，标记未经验证的文件，禁止自动重试覆盖。用户负责目视确认外观与穿模。不运行 SDK 构建、上传或客户端。
