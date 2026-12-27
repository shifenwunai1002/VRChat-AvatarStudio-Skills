# 会影响装配结论的细节

- Bone Array Remap 保留部件槽顺序。权重中的索引指向部件自己的 bones 数组。只替换该槽的 Transform，切勿把底模数组下标填入权重。
- Bindpose 应等于目标骨骼 worldToLocalMatrix 乘渲染器静止 localToWorldMatrix。相同骨名不能证明同一父链或坐标空间。此版不重建 Bindpose。
- FBX Shape Target 与 Unity BlendShape Frame 未必一一对应。逐个核对 Unity 的形态名、索引、当前权重、帧权重及位置、法线、切线增量。FBX Control Point 可能在 UV 或法线接缝处拆分成多个 Unity Vertex。不要按原文件点序重排权重。
- SubMesh 与材质槽按导入结果验证。材质同名或纹理文件存在都不足以证明引用。此版只处理单槽，核对 Mesh、Material、主纹理的路径、GUID、fileID 和像素摘要。
- 局部位置差 ≤ 1e-5 m，局部缩放差 ≤ 1e-5，四元数相对角 ≤ 0.001°，矩阵逐元素最大绝对差 ≤ 1e-5。非零且在限内为 CONDITIONAL。权重和误差 ≤ 1e-6，仅用于合法性。权重保留和形态内容按字节摘要精确比对。
- 保存成功无法证明引用已经序列化。必须在新进程同步重导并 LoadPrefabContents。烘焙位移 ≤ 1e-4 m 仅说明探测不足，不能证明没有变形能力。
- UNKNOWN 表示证据不足，关键对应关系不明时 BLOCKED。BLOCKED 表示停止，已有输出不可视为成功。CONDITIONAL 表示结果仍须复核。UNTESTED 表示未执行或没有适用样本。PASS 仅覆盖该模式实测的检查。
