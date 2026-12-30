# 叠拱水庭 · 地形样板

按参考图制作的独立 Unity 地形。蓝顶入口在后方高台，红顶出口在前侧低台；奶白色石拱撑起三层步道，珊瑚色坡桥负责跨层。青绿水庭、浅色描边、灰紫色塔座和低多边形树用来保持微缩棋盘的观感。

- Unity 场景：`Assets/_Game/Levels/ArcadeWaterCourt/ArcadeWaterCourt.unity`
- 可拖入其他场景的地形：`Assets/_Game/Levels/ArcadeWaterCourt/ArcadeWaterCourt.prefab`
- [参考角度预览](Images/ArcadeWaterCourt.png) · [正俯视](Images/ArcadeWaterCourt-Top.png) · [侧视高差](Images/ArcadeWaterCourt-Elevation.png)

棋盘约 14.45 × 12.73 Unity 单位，主路宽约 1.17。三个主要路面标高为 6.55、3.72、2.12。左侧坡廊在平面上沿 Z 轴，转弯落在水平平台；内侧桥提供第二条从高层下到中层的空间路线，两路在中层汇合，经前桥抵达低层。两座珊瑚桥都是有实际碰撞面的固定坡桥。

Unity 保存并重新打开场景后，检查了网格和材质引用，并对两条线路的 15 段中心线逐段采样，确认坡面和平台接缝处均有对应的碰撞面。

回廊边留出五个塔座，供后续检验射界。此场景用于确认地形造型、视角和空间关系，未接菜单、机关交互、导航或战斗。现有章节场景独立保留。
