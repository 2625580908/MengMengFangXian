using System;
using System.Collections.Generic;
using System.Linq;
using CuteDefense.Chapter1;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CuteDefense.EditorChapter1
{
    public static partial class Chapter1ContentBuilder
    {
        // Kept separate from data/UI so the road owner's final construction contract can be integrated locally.
        static void ConfigureRoads(TabletopLevel table, int level)
        {
            var root = table.transform;
            var graph = table.gameObject.AddComponent<TabletopRouteGraph>(); table.Graph = graph; graph.chapterOneRules = true;
            var m1 = Mechanism(root, "M1 端点旋转桥", 1, "m1", ChapterOneMechanismKind.M1, new Vector3(-3,0,0));
            m1.GetComponent<SwitchPathTrigger>().enabled = level != 1;
            m1.rotate = true; m1.endpointTurnDegrees = -90;
            var mesh = Cube(m1.transform,"Bridge mesh · pivot at entrance",new Vector3(1,-.04f,0),new Vector3(2,.08f,1.4f),Material("Bridge",new Color(.95f,.65f,.18f)));
            mesh.GetComponent<Collider>().enabled = false;
            Target(m1, mesh.GetComponent<Renderer>());
            TabletopRouteGraph.Point P(Transform frame, float x, float z) => new TabletopRouteGraph.Point { frame = frame, local = new Vector3(x,0,z) };
            TabletopRouteGraph.Road R(string name, int[] next, params Vector3[] points) => new TabletopRouteGraph.Road {
                name = name, next = next, points = points.Select(x => new TabletopRouteGraph.Point { frame = root, local = x }).ToArray(), lane = 0
            };
            Vector3 V(float x, float z) => new Vector3(x,0,z);
            var roads = new List<TabletopRouteGraph.Road> {
                R("Entry 2LU",new[] {1},V(-5,0),V(-3,0)),
                new TabletopRouteGraph.Road { name = "M1 bridge 2LU", points = new[] { P(m1.transform,0,0), P(m1.transform,2,0) }, mechanism = 1, next = level == 1 ? new[] {2} : new[] {2,3}, lane = 0 },
                R("A docking",new[] {5},V(-1,0),V(-1,-1)),
                R("B docking",new[] {6},V(-3,2),V(-3,3)),
                R("Fixed A bypass",new[] {5},V(-3,0),V(-3,-.8f),V(-1,-.8f),V(-1,-1)),
                R("A fixed continuation",Array.Empty<int>(),V(-1,-1),V(-1,-5),V(5,-5),V(5,0)),
                R("B fixed continuation",Array.Empty<int>(),V(-3,3),V(-3,5),V(5,5),V(5,0))
            };
            roads[0].bypass = 4;
            roads[2].condition = 1; roads[2].alternate = false;
            roads[3].condition = 1; roads[3].alternate = true;
            if (level == 3)
            {
                // 1-3 uses radius .18/.22 bodies: 2LU fits four and the first swarm reaches the gate before its 2s deadline.
                var m5 = Mechanism(root,"M5 有限暂存闸",5,"m5",ChapterOneMechanismKind.M5,V(-3,3));
                m5.rotate = false;
                var platform = Cube(m5.transform,"Holding lane 2LU",new Vector3(0,-.025f,1),new Vector3(1.4f,.05f,2),Material("Holding",new Color(.5f,.3f,.8f)));
                platform.GetComponent<Collider>().enabled = false; Target(m5,platform.GetComponent<Renderer>());
                roads[3].bypass = 8;
                roads[6] = R("M5 B holding lane 2LU",new[] {7},V(-3,3),V(-3,5)); roads[6].mechanism = 5;
                roads.Add(R("B after holding",Array.Empty<int>(),V(-3,5),V(5,5),V(5,0)));
                roads.Add(R("M5 fixed bypass",new[] {7},V(-3,3),V(-4.5f,3),V(-4.5f,5),V(-3,5)));
            }
            graph.roads = roads.ToArray();
            var a = Material("Road_A",new Color(.2f,.6f,.65f)); var b = Material("Road_B",new Color(.4f,.65f,.9f));
            for (int i = 0; i < roads.Count; i++)
            {
                if (i == 1 || i == 6 && level == 3 || (i == 3 || i == 6) && level == 1) continue;
                var road = roads[i];
                for (int j = 1; j < road.points.Length; j++)
                {
                    Vector3 from = road.points[j - 1].local, to = road.points[j].local, delta = to - from;
                    var strip = Cube(root,road.name + " segment " + j,(from + to) * .5f - Vector3.up * .05f,new Vector3(.75f,.08f,delta.magnitude),i == 3 || i == 6 ? b : a);
                    strip.transform.localRotation = Quaternion.LookRotation(delta); strip.GetComponent<Collider>().enabled = false;
                }
            }
        }
        static TabletopMechanism Mechanism(Transform root, string title, int id, string key, ChapterOneMechanismKind kind, Vector3 position)
        {
            var transform = Child(root,title); transform.localPosition = position;
            var mechanism = transform.gameObject.AddComponent<TabletopMechanism>(); mechanism.id = id; mechanism.chapterOneKind = kind;
            var binding = transform.gameObject.AddComponent<MechanismBinding>(); binding.instanceId = key; binding.displayName = title;
            transform.gameObject.AddComponent<SwitchPathTrigger>().id = id; return mechanism;
        }
        static void Target(TabletopMechanism mechanism, Renderer renderer)
        {
            var target = mechanism.gameObject.AddComponent<TabletopTarget>(); target.id = mechanism.id; target.renderers = new[] { renderer };
            var hit = Child(mechanism.transform,"MR 3cm hit target"); hit.localPosition = new Vector3(0,.5f,0); hit.gameObject.layer = LayerMask.NameToLayer("Lu");
            var collider = hit.gameObject.AddComponent<BoxCollider>(); collider.size = new Vector3(.9f,1,.9f);
            hit.gameObject.AddComponent<TabletopHitProxy>().target = target; target.aimAnchor = hit;
        }
        public static void ValidateAll()
        {
            RequireCleanEditor();
            int waves = 0, enemies = 0;
            int[] expected = { 3,4,5,5,6 };
            var active = EditorBuildSettings.scenes.Where(x => x.enabled).Select(x => x.path).ToArray();
            Require(active.SequenceEqual(new[] { StartScene }.Concat(Enumerable.Range(1,5).Select(ScenePath))),"构建场景顺序必须START+五关");
            for (int i = 1; i <= 5; i++)
            {
                var scene = EditorSceneManager.OpenScene(ScenePath(i),OpenSceneMode.Single);
                var context = Object.FindAnyObjectByType<LevelContext>(); GameDataValidation.Validate(context.definition,context);
                var definition = context.definition; var table = context.GetComponent<TabletopLevel>(); var graph = table.Graph;
                Require(definition == Definition(i) && definition.startMoney == 120 && definition.startLives == 8,"关卡初始值");
                Require(definition.waves.rounds.Length == expected[i - 1],"波次数");
                Require(definition.deployment.towers.All(x => x.initialNodeId == "level_1" && x.tower.definition.special != Chapter1TowerSpecial.None),"起始塔等级/本章行为");
                Require(definition.deployment.towers.All(x => x.tower.definition.GetStages()[1].node.cost == 100 && x.tower.definition.GetStages()[2].node.cost == 150),"统一升级价格");
                for (int j = 0; j < definition.waves.rounds.Length; j++)
                {
                    var round = definition.waves.rounds[j]; waves++;
                    Require(round.clearGold == (j == expected[i - 1] - 1 ? 0 : 25),"结波奖励");
                    foreach (var group in round.groups)
                    {
                        var stats = group.enemy.Resolve(); enemies += group.count;
                        Require(stats.armorRatio == 0 && stats.element != CombatElement.Neutral && (stats.isBoss || stats.capacityUnits == 1),"不得混入装甲/精英旧数据");
                    }
                }
                Require(graph.chapterOneRules && Mathf.Abs(Length(table,0) - 2) < .001f && Mathf.Abs(Length(table,1) - 2) < .001f,"入口/桥LU");
                Require(Mathf.Abs(Length(table,2) + Length(table,5) - 16) < .001f && Mathf.Abs(Length(table,3) + Length(table,6) + (i == 3 ? Length(table,7) : 0) - 16) < .001f,"固定双路各16LU");
                var m1 = table.GetComponentsInChildren<TabletopMechanism>(true).Single(x => x.chapterOneKind == ChapterOneMechanismKind.M1);
                Require(m1.transform.localPosition == new Vector3(-3,0,0) && m1.endpointTurnDegrees == -90,"M1入口转轴/角度");
                Require(Vector3.Distance(rootPoint(table,graph.roads[1].points[1]),new Vector3(-1,0,0)) < .001f,"A桥端");
                Require(Vector3.Distance(Quaternion.AngleAxis(-90,Vector3.up) * new Vector3(2,0,0) + m1.transform.localPosition,new Vector3(-3,0,2)) < .001f,"B桥端");
                Require(graph.roads[0].bypass >= 0 && graph.roads[4].points.All(x => x.frame == table.transform),"M1固定旁路不能随桥转动");
                Require(graph.roads[4].next.SequenceEqual(new[] {5}) &&
                    rootPoint(table,graph.roads[4].points[graph.roads[4].points.Length - 1]) == new Vector3(-1,0,-1),"M1旁路必须直接汇入A continuation，不能折返A端");
                var mechs = table.GetComponentsInChildren<TabletopMechanism>(true);
                Require(mechs.Count(x => x.chapterOneKind == ChapterOneMechanismKind.M5) == (i == 3 ? 1 : 0),"M5只出现在1-3");
                if (i == 3)
                {
                    float holdingLength = Length(table,6);
                    float maxRadius = definition.waves.rounds.SelectMany(x => x.groups).Max(x => x.enemy.Resolve().bodyRadius);
                    float fourBodies = 4 * maxRadius * 2 + 3 * .05f;
                    Require(Mathf.Abs(holdingLength - 2) < .001f && holdingLength >= fourBodies && graph.roads[3].bypass == 8,"M5真实四名本关来敌间距/2LU暂存道/旁路");
                    var firstGroup = definition.waves.rounds[0].groups[0];
                    float travelSeconds = holdingLength / (firstGroup.enemy.Resolve().speed * definition.enemySpeedScale);
                    Require(firstGroup.count == 4 && travelSeconds < 2,"M5教学首人到达出口必须早于首入+2秒截止");
                    Debug.Log($"[MVP-CONTENT-01] M5 tutorial: travel {travelSeconds:0.000}s, nominal observable hold {2 - travelSeconds:0.000}s; four-body length {fourBodies:0.00}LU <= {holdingLength:0.00}LU. Actual runtime still required.");
                }
                var ui = table.GetComponentInChildren<Chapter1UI>();
                Require(ui != null && ui.levelIndex == i && ui.towers.Length == definition.deployment.towers.Length,"章节UI绑定");
                Require(table.manipulation != null && table.manipulation.handle != null && table.transform.localScale == Vector3.one * .064f,"桌面统一缩放与操作板");
                foreach (var follower in table.GetComponentsInChildren<TabletopTowerArtFollower>(true))
                    Require(follower.target != null && follower.sourceVisual != null && follower.sourceMotion != null,"旧塔美术引用链");
                Require(Object.FindObjectsByType<ButtonMaster>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length == 0,"旧结算UI未移除");
                CheckPanelOutsideBoard(ui,table);
                CheckWorldTowerSelection(ui,table);
                CheckExclusiveCoverage(table,i);
                Debug.Log($"[MVP-CONTENT-01] 1-{i} 静态配置通过；A/B路径长度与逐塔覆盖已核对。运行、平衡、设备仍未验证。");
            }
            Require(waves == 23 && enemies == 335,"候选五关应为23波335敌人");
            EditorSceneManager.OpenScene(StartScene,OpenSceneMode.Single);
            var menu = Object.FindAnyObjectByType<Chapter1UI>(); Require(menu != null && menu.mainMenu && menu.levels.Length == 5,"五关菜单");
            Debug.Log("[MVP-CONTENT-01] ValidateAll PASS: 5 levels, 23 waves, 335 enemies. This is static scene/data validation only.");
        }
        static void CheckPanelOutsideBoard(Chapter1UI ui, TabletopLevel table)
        {
            var canvas = ui.GetComponentInChildren<Canvas>(true);
            var corners = new Vector3[4]; ((RectTransform)canvas.transform).GetWorldCorners(corners);
            float left = corners.Min(x => table.transform.InverseTransformPoint(x).x);
            Require(left > 7.6f,"章节侧栏仍投影进棋盘宽度：最左X=" + left);
            var legend = canvas.transform.Find("Route legend")?.GetComponent<UnityEngine.UI.Text>();
            Require(legend != null && legend.text.Contains("A路青色") && (ui.levelIndex == 1 || legend.text.Contains("B路蓝色")),"道路A/B图例缺失");
            if (ui.levelIndex == 1) Require(ui.mechanisms.text.Contains("本关固定A路（不可切换）"),"首关M1固定A路提示缺失");
        }
        static void CheckWorldTowerSelection(Chapter1UI ui, TabletopLevel table)
        {
            Physics.SyncTransforms();
            for (int i = 0; i < ui.towers.Length; i++)
            {
                var tower = ui.towers[i];
                var proxy = tower.GetComponentsInChildren<TabletopHitProxy>(true).Single(x => x.target != null && x.target.GetComponentInParent<TowerSlotBinding>() == tower);
                var collider = proxy.GetComponent<Collider>();
                Vector3 origin = collider.bounds.center + table.transform.up * table.transform.lossyScale.x * 2;
                Require(Physics.Raycast(origin,-table.transform.up,out var hit,table.transform.lossyScale.x * 3,LayerMask.GetMask("Turret"),QueryTriggerInteraction.Ignore),"世界射线未命中塔代理：" + tower.slotId);
                ui.SelectFromWorldHit(hit);
                Require(ui.SelectedTower == tower && ui.towerLabels[i].text.StartsWith("已选中") && ui.towerLabels[i].text.Contains("LU"),"世界点击选塔/射程高亮未接通：" + tower.slotId);
            }
            Debug.Log("[MVP-CONTENT-01] actual Physics.Raycast → Chapter1UI world-selection handler PASS for every tower; XRI device event delivery remains a runtime/device check.");
        }
        static float Length(TabletopLevel table, int index)
        {
            var points = table.Graph.roads[index].points;
            float total = 0;
            for (int i = 1; i < points.Length; i++) total += Vector3.Distance(rootPoint(table,points[i - 1]),rootPoint(table,points[i]));
            return total;
        }
        static Vector3 Sample(TabletopLevel table, int index, float distance)
        {
            var points = table.Graph.roads[index].points;
            for (int i = 1; i < points.Length; i++)
            {
                var from = rootPoint(table,points[i - 1]); var to = rootPoint(table,points[i]); float length = Vector3.Distance(from,to);
                if (distance <= length) return Vector3.LerpUnclamped(from,to,distance / length);
                distance -= length;
            }
            return rootPoint(table,points[points.Length - 1]);
        }
        static Vector3 rootPoint(TabletopLevel table, TabletopRouteGraph.Point point) => table.transform.InverseTransformPoint(point.World);
        static void CheckExclusiveCoverage(TabletopLevel table, int level)
        {
            var graph = table.Graph;
            foreach (var tower in table.GetComponentsInChildren<TowerSlotBinding>(true))
            {
                var config = tower.Preview(); var origin = table.transform.InverseTransformPoint(tower.transform.position);
                bool routeA = tower.slotId.StartsWith("A."); float coverage = 0;
                int[] own = routeA ? new[] {2,5} : (level == 3 ? new[] {3,6,7} : new[] {3,6});
                int[] other = routeA ? (level == 3 ? new[] {3,6,7} : new[] {3,6}) : new[] {2,5};
                bool Hits(Vector3 point)
                {
                    Vector3 delta = point - origin; delta.y = 0;
                    return config.Kind == AttackKind.Beam ? delta.x >= 0 && delta.x <= 4 && Mathf.Abs(delta.z) <= .3f : delta.sqrMagnitude <= config.Range * config.Range;
                }
                foreach (int road in own)
                {
                    float length = Length(table,road);
                    for (float s = .005f; s < length; s += .01f) if (Hits(Sample(table,road,s))) coverage += .01f;
                }
                foreach (int road in other)
                    for (float s = 0; s <= Length(table,road); s += .02f)
                        Require(!Hits(Sample(table,road,s)),"双路火力交叉：" + tower.slotId);
                Require(coverage > .2f,"塔未覆盖本路：" + tower.slotId);
                Debug.Log($"[MVP-CONTENT-01] {tower.slotId}: actual static coverage {coverage:0.00} LU; hits/timing require runtime recalculation.");
            }
        }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException("[MVP-CONTENT-01] " + message); }
    }
}
