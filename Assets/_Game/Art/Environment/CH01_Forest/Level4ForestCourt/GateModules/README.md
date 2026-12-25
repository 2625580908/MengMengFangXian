# Forest Court 起终点整套模型

## 两个可复用预制体

- `ForestCourt_EntryGateTower.prefab`：蓝色出生门楼、高承柱、外扩柱头、水平平台、分层柱脚。
- `ForestCourt_ExitGateTower.prefab`：橙色终点门楼、同款矮承柱及底座。
- `ForestCourt_GateKit.asset`：两套模型的独立网格与材质。唯一外部美术依赖是 `Assets/_Game/Art/Environment/CH01_Forest/MonumentCourt/ArchitecturalColor.shader`。

每套 282 个三角形、14 个网格节点，无运行时脚本、相机、灯光或碰撞体。模型不包含关卡机关和导航规则。

## 复用

1. 把需要的 prefab 拖到关卡美术根节点下，整体移动、旋转及等比缩放。
2. 根节点原点在门槛中心正下方的地面高度。`06 Anchors/Ground` 为落地基准；`Gate threshold` 为门槛；`Road socket` 为平台进路接口。对齐接口时同时核对道路宽度和顶面高度。
3. 预制体采用局部制作单位，root scale=1。当前 Level4 放在 scale=0.064 的场景根节点下；直接放到世界根时需要按目标关卡单位等比缩放。
4. 预制体默认 Layer 0；当前小样的两个实例覆盖为 Layer 31，以匹配 Review camera。拖入当前小样后，整个实例须设为同一可见层。
5. 调整门楼外形可编辑 `05 Pavilion`。若改变支撑高度，需要同时调整柱身、柱头、平台、门楼、连接锚点和本关路线数据；不要只沿 Y 拉伸整个预制体。

| 规格（制作单位） | 出生点 | 终点 |
| --- | --- | --- |
| 地面至平台顶面 | 5.995 | 1.430 |
| 平台宽度 | 1.50 | 1.50 |
| 平台深度 | 0.90 | 1.10 |
| 平台相对门槛向本地 +Z 偏移 | 0.145 | 0.200 |
| 门楼缩放 | 0.62 | 0.62 |
| 当前关卡平台世界制作坐标 Y | 6.165 | 1.600 |

## 当前场景集成

`Assets/_Game/Art/Environment/CH01_Forest/Level4ForestCourt/Review/Level4_ReferenceSample.unity` 中的两个对象已关联上述 prefab。

保留用户调整的齿轮 `(0.784, 6.090, -1.460)`、门楼位姿、机关变换、塔位、路线图和场景比例。入口道路为本关单独的 `Assets/_Game/Art/Environment/CH01_Forest/Level4ForestCourt/Review/EntryGateRoadAdapter.asset`，沿新平台边缘裁切后对接；这个关卡适配网格不属于通用门楼模型。

修改前场景快照：`Backups/BeforeLevel4GateModules_20260925/Level4_ReferenceSample_user_gear.unity`，包含用户未保存的修改。

检查：独立实例化两套预制体，无网格/材质缺失；8 种机关停靠状态下，新平台与原道路/桥面未检出有面积的顶面相交；多角度实际 Unity 渲染。仍为美术小样，未进行头显或完整运动过程物理验收。
