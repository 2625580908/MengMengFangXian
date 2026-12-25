# Level 1-1 标准块试做

本轮只应用于 `Assets/_Development/LegacyRebuild/Scenes/Level_1_1_Rebuilt.unity`。

## 素材与拼装

- `Floor_1x1.prefab`：路面顶面 1×1、厚度 0.18，原点在顶面中心。直路、转角、固定坡道和机关路面共用它，场景缩放全部为 (1,1,1)。
- `Visual_REPLACE_HERE`：替换美术的入口。保持顶面尺寸、原点和接缝位置。机关仅覆盖顶面材质为橙色。
- `Edge_1.prefab`：独立一米边条。按实际连接方向保留封闭边；开放接口不能有横向边条。方块名称的 N/E/S/W 分别是 +Z/+X/-Z/-X 的开放方向。
- `Rail_1.prefab`、`Carriage.prefab`：独立下部结构。不得进入路面或堵住接口。
- 基础路面没有箭头；入口、终点框架独立。

## 这一关的布局

保留旧关卡的折线路线、上下层、旋转分支、平移斜桥、固定坡道和四个动物塔区域。为整块拼装，对接口做了对齐：上层 y=10，下层 y=5.2；两条坡道分别由 8 块地板旋转拼成，水平跨度 6.4、落差 4.8。没有拉伸整块或机关模型。

机关层级分开保存 Moving deck、Moving structure、Fixed structure。旋转桥 6 块，平移斜桥 8 块；平移轨道位于路面下方。当前场景为布局验收样例，尚未接入塔防战斗。

## 再生成与检查

- 仅运行 `SourceLayoutBuilder.Build("Level_1_1")`，不要执行批量生成。
- `SourceLayoutValidation.Run("Level_1_1")` 检查四种静态组合的道路连通并截图。
- `Tools/LevelPipeline/ReviewLevel11UnitTiles.cs` 的 `UnitReview.Run` 检查共享预制体、缩放和下部结构净空，并输出不同状态、接口和底部截图。
- 检查输出位于 `Reports/Generation/LevelProduction/SourceLayoutRevision/Level_1_1/`。连通检查不代表美术验收通过，需结合场景视图确认。
