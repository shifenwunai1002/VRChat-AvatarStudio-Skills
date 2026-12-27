# 冻结实现与发行文件对应表

抽取前已复核 tests/c5_0 下的验收报告、清单及下列三个文件。本表中的路径仅用于源代码审查，发行程序无需原仓库。

|冻结源及方法|发行位置|保持与变化|
|---|---|---|
|Project/Assets/Editor/Analyze.cs · Analyze、Key、PathOf|unity/Analyze.cs|保留层级、静止矩阵、网格、骨槽、依赖、GUID/fileID、材质纹理和对象检查。用输入参数替代固定路径。|
|Analyze.cs · Hash、Error、Angle|unity/Analyze.cs|逐字节比较权重、Bindpose、帧数据。保留原姿态与权重和阈值。|
|Analyze.cs · Bake|unity/Analyze.cs|保留临时烘焙、转动骨骼、形态探测及复位。选取实际正权重骨槽，不依赖专有名称，零形态或无可见位移单独记录。|
|Project/Assets/Editor/Fit.cs · Match、ArrayHash|unity/Fit.cs|沿用唯一路径、父级、静止姿态、槽顺序和目标骨架数组查找。新增仅规划入口。|
|Fit.cs · Copy、Assemble|unity/Fit.cs|副本重映射、验证目标逆矩阵、复用网格、只保存新路径。移除两个输入必须有不同材质或贴图的夹具断言。|
|Fit.cs · Exact、CheckOutput、Reload|unity/Fit.cs|新进程强制同步导入，重新打开磁盘 Prefab，检查引用、数据、数量和映射。|
|run.py · launch、step、snapshot、主过程|scripts/run.py|保留 Windows 采样、三进程共享截止时间、文件摘要与独立复验。输入生成阶段改为规划。由计划推导预期槽位。|
|framework/prefab_core.py · Budget|scripts/run.py|内置原上限与计时方法，无仓库导入。|
|输入生成器与专用夹具|不发行|仅接受现有 Prefab。|

冻结源 SHA-256 按 Analyze、Fit、run 顺序

```
BE9407109A2B0C38EC7447F57D2D3E407643289F40BEFE41A2CD3F63527D563B
B2EFC228292AFE4AC1DD59548410370F26B785E0B5AAA94FF0A84B9654E797AE
28007A350139830E99C51CC4F4C6AB9EEA89648CBD13BB9C213AA7A266E00BB4
```