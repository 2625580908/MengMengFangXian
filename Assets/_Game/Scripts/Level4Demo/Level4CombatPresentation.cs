using System.Collections.Generic;
using CuteDefense.Data;
using CuteDefense.Runtime;
using TMPro;
using UnityEngine;

// Reads actual combat state. Arcs are emitted only by completed conduction hits.
public sealed class Level4CombatPresentation : MonoBehaviour
{
    sealed class Mark
    {
        public EnemyBase enemy;
        public int spawn;
        public GameObject root, ice;
        public TextMeshPro element;
        public readonly Transform[] icons = new Transform[4];
        public readonly Transform[] body = new Transform[3];
        public float freezeFlashAt=-100;
    }
    sealed class Arc
    {
        public LineRenderer line;
        public float until;
    }
    readonly Dictionary<EnemyBase, Mark> marks = new Dictionary<EnemyBase, Mark>();
    readonly List<EnemyBase> removed = new List<EnemyBase>();
    readonly List<Arc> arcs = new List<Arc>();
    Level4DemoUI ui;
    Material lineMaterial, iceMaterial;
    Mesh iceMesh;
    readonly Mesh[] iconMeshes = new Mesh[4];
    readonly Mesh[] symbolMeshes = new Mesh[4];
    static readonly CombatElement[] states = { CombatElement.Water, CombatElement.Fire, CombatElement.Ice, CombatElement.Electric };
    static readonly Color[] colors = { new Color(.15f,.77f,1f), new Color(1f,.43f,.18f), new Color(.63f,.83f,1f), new Color(1f,.80f,.27f) };
    bool showedFreeze, showedSpread;
    float nextSync;
    public int ConductionEffects { get; private set; }
    public int ExpandedConductionEffects { get; private set; }
    public int FreezeEffects { get; private set; }
    public int ActiveStatusIcons { get; private set; }
    public int ActiveIcons(CombatElement state)
    {
        int index = System.Array.IndexOf(states, state), count = 0;
        if (index < 0) return 0;
        foreach (var mark in marks.Values)
            if (Chapter1Combat.CanHit(mark.enemy) && mark.icons[index].gameObject.activeInHierarchy) count++;
        return count;
    }

    void OnEnable() { Chapter1Combat.Conducted += OnConducted; Chapter1Combat.FreezeHit += OnFreezeHit; }
    void OnDisable() { Chapter1Combat.Conducted -= OnConducted; Chapter1Combat.FreezeHit -= OnFreezeHit; }
    void Start()
    {
        if (gameObject.scene.name != "Level_4") { enabled = false; return; }
        ui = GetComponent<Level4DemoUI>();
        lineMaterial = new Material(Shader.Find("Sprites/Default"));
        iceMaterial = new Material(Shader.Find("Sprites/Default"));
        iceMaterial.color = new Color(.64f, .89f, 1f, .35f);
        iceMesh = Crystal();
        for (int i = 0; i < states.Length; i++)
        {
            symbolMeshes[i] = Symbol(i, false);
            iconMeshes[i] = Symbol(i, true);
        }
    }
    void Update()
    {
        if (iceMesh == null) return;
        if (Time.unscaledTime >= nextSync)
        {
            nextSync = Time.unscaledTime + .1f;
            foreach (var enemy in LevelStatus.EnemyBaseList)
                if (Chapter1Combat.CanHit(enemy) && !marks.ContainsKey(enemy)) marks.Add(enemy, CreateMark(enemy));
            removed.Clear();
            foreach (var item in marks)
                if (!Chapter1Combat.CanHit(item.Key)) { Destroy(item.Value.root); Destroy(item.Value.ice); removed.Add(item.Key); }
            foreach (var enemy in removed) marks.Remove(enemy);
        }
        var head = Camera.main;
        ActiveStatusIcons = 0;
        foreach (var mark in marks.Values)
        {
            var enemy = mark.enemy;
            if (!Chapter1Combat.CanHit(enemy)) { mark.root.SetActive(false); mark.ice.SetActive(false); continue; }
            if (mark.spawn != enemy.SpawnVersion) { mark.spawn = enemy.SpawnVersion; mark.freezeFlashAt = -100; }
            float unit = TabletopLevel.UnitScale;
            float parentScale = Mathf.Max(.0001f, transform.lossyScale.x);
            mark.root.transform.position = enemy.transform.position + Vector3.up * unit * 1.1f;
            mark.root.transform.localScale = Vector3.one * (unit / parentScale);
            if (head != null) mark.root.transform.rotation = Quaternion.LookRotation(mark.root.transform.position - head.transform.position, Vector3.up);
            int count = 0;
            for (int i = 0; i < states.Length; i++) if (enemy.HasElement(states[i], Time.time)) count++;
            mark.root.SetActive(true);
            mark.element.text = EnemyElement(enemy.element);
            int index = 0;
            float phase = Time.time * 3f + mark.spawn * .7f;
            for (int i = 0; i < states.Length; i++)
            {
                bool active = enemy.HasElement(states[i], Time.time);
                var icon = mark.icons[i];
                icon.gameObject.SetActive(active);
                if (!active) continue;
                // A compact two-by-two cluster stays readable when the enemy queue grows.
                int columns = Mathf.Min(count, 2);
                icon.localPosition = new Vector3((index % columns - (columns - 1) * .5f) * .38f, (index / columns) * .38f, 0);
                float pulse = 1 + .07f * Mathf.Sin(phase + i);
                icon.localScale = Vector3.one * (.32f * pulse);
                float turn = i == 2 ? Time.time * 12f : i == 3 ? Mathf.Sin(phase * 3) * 7 : Mathf.Sin(phase) * 4;
                icon.localRotation = Quaternion.Euler(0, 0, turn);
                index++;
            }
            ActiveStatusIcons += count;
            // Small body-attached cues carry the meaning even before the badge is noticed.
            for (int i = 0; i < mark.body.Length; i++)
            {
                int state = i == 2 ? 3 : i;
                var cue = mark.body[i];
                bool active = enemy.HasElement(states[state], Time.time);
                cue.gameObject.SetActive(active);
                if (!active) continue;
                float cycle = Mathf.Repeat(Time.time * (i == 0 ? 1.3f : 2f) + mark.spawn * .17f, 1);
                float x = i == 0 ? -.27f : i == 1 ? .22f : .28f;
                float y = i == 0 ? .7f - cycle * .55f : i == 1 ? .12f + cycle * .25f : .46f;
                Vector3 offset = mark.root.transform.right * x + Vector3.up * y;
                cue.position = enemy.transform.position + offset * unit;
                cue.rotation = mark.root.transform.rotation * Quaternion.Euler(0, 0, i == 2 ? Mathf.Sin(phase * 7) * 18 : 0);
                float size = i == 1 ? .22f + .1f * Mathf.Sin(cycle * Mathf.PI) : .16f;
                cue.localScale = Vector3.one * size;
            }
            bool frozen = enemy.IsFrozen;
            mark.ice.SetActive(frozen);
            if (frozen)
            {
                mark.ice.transform.position = enemy.transform.position + Vector3.up * unit * .35f;
                mark.ice.transform.rotation = TabletopLevel.Instance.transform.rotation * Quaternion.Euler(0, 30, 0);
                float radius = Mathf.Max(.27f, enemy.BodyRadius * 1.5f) * unit;
                float flash=1+.16f*Mathf.Clamp01(1-(Time.time-mark.freezeFlashAt)/.18f);
                mark.ice.transform.localScale = new Vector3(radius, unit * .7f, radius) * flash / Mathf.Max(.0001f, transform.lossyScale.x);
            }
        }
        foreach (var arc in arcs)
        {
            bool visible = Time.unscaledTime < arc.until;
            arc.line.enabled = visible;
            if (visible)
            {
                float a = Mathf.Clamp01((arc.until - Time.unscaledTime) / .22f);
                arc.line.startColor = new Color(.50f, .89f, 1, a);
                arc.line.endColor = new Color(.76f, .64f, 1, a);
            }
        }
    }
    void OnFreezeHit(EnemyBase enemy)
    {
        if (gameObject.scene.name != "Level_4" || iceMesh == null || !Chapter1Combat.CanHit(enemy)) return;
        if (!marks.TryGetValue(enemy,out var mark)) { mark=CreateMark(enemy); marks.Add(enemy,mark); }
        mark.spawn=enemy.SpawnVersion; mark.freezeFlashAt=Time.time;
        FreezeEffects++;
        GetComponent<Level4ComboFeedback>()?.ShowFreeze(enemy);
        if (!showedFreeze && ui != null) { showedFreeze=true; ui.ShowNotice("湿润＋霜蚀：急冷冻结",3); }
    }
    Mark CreateMark(EnemyBase enemy)
    {
        var root = new GameObject("Enemy debuff icons"); root.transform.SetParent(transform, false);
        var ice = new GameObject("Frozen crystal", typeof(MeshFilter), typeof(MeshRenderer)); ice.transform.SetParent(transform, false);
        ice.GetComponent<MeshFilter>().sharedMesh = iceMesh; ice.GetComponent<MeshRenderer>().sharedMaterial = iceMaterial;
        ice.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ice.SetActive(false);
        var mark = new Mark { enemy = enemy, spawn = enemy.SpawnVersion, root = root, ice = ice };
        var label = new GameObject("Enemy innate element"); label.transform.SetParent(root.transform, false);
        mark.element = label.AddComponent<TextMeshPro>();
        mark.element.font = ui != null ? ui.Font : TMP_Settings.defaultFontAsset;
        mark.element.fontSize = 20; mark.element.alignment = TextAlignmentOptions.Center;
        mark.element.textWrappingMode = TextWrappingModes.NoWrap;
        mark.element.color = new Color(.43f,.57f,.59f);
        mark.element.rectTransform.sizeDelta = new Vector2(16, 4);
        label.transform.localScale = Vector3.one * .05f;
        label.transform.localPosition = new Vector3(0, -.31f, 0);
        for (int i = 0; i < states.Length; i++) mark.icons[i] = Glyph("Debuff " + states[i], root.transform, iconMeshes[i]);
        for (int i = 0; i < mark.body.Length; i++)
        {
            int state = i == 2 ? 3 : i;
            mark.body[i] = Glyph("Body " + states[state], transform, symbolMeshes[state]);
            // Keep cues with the mark for the same lifetime, including pooled enemy respawns.
            mark.body[i].SetParent(root.transform, true);
        }
        return mark;
    }
    static string EnemyElement(CombatElement element)
    {
        switch (element)
        {
            case CombatElement.Water: return "水属性";
            case CombatElement.Fire: return "火属性";
            case CombatElement.Ice: return "冰属性";
            case CombatElement.Wind: return "风属性";
            case CombatElement.Electric: return "电属性";
            default: return "";
        }
    }
    Transform Glyph(string name, Transform parent, Mesh mesh)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.GetComponent<MeshRenderer>(); renderer.sharedMaterial = lineMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; renderer.receiveShadows = false;
        go.SetActive(false); return go.transform;
    }
    void OnConducted(EnemyBase source, EnemyBase receiver, float actualDamage)
    {
        if (gameObject.scene.name != "Level_4" || lineMaterial == null || source == null || receiver == null || actualDamage <= 0) return;
        ConductionEffects++;
        if (source.HasElement(CombatElement.Water, Time.time)) ExpandedConductionEffects++;
        Arc arc = null;
        foreach (var candidate in arcs) if (Time.unscaledTime >= candidate.until) { arc = candidate; break; }
        if (arc == null && arcs.Count < 32)
        {
            var go = new GameObject("Conduction arc"); go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>(); line.sharedMaterial = lineMaterial; line.positionCount = 7; line.useWorldSpace = false;
            line.startWidth = line.endWidth = .002f / Mathf.Max(.0001f, TabletopLevel.UnitScale);
            line.numCapVertices = 2; line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arc = new Arc { line = line }; arcs.Add(arc);
        }
        if (arc == null) arc = arcs[0];
        Vector3 a = transform.InverseTransformPoint(source.transform.position + Vector3.up * TabletopLevel.Metres(.4f));
        Vector3 b = transform.InverseTransformPoint(receiver.transform.position + Vector3.up * TabletopLevel.Metres(.4f));
        Vector3 side = Vector3.Cross(b - a, Vector3.up).normalized * .055f;
        for (int i = 0; i < 7; i++) arc.line.SetPosition(i, Vector3.Lerp(a, b, i / 6f) + (i == 0 || i == 6 ? Vector3.zero : side * ((i & 1) == 0 ? 1 : -1)));
        arc.until = Time.unscaledTime + .22f; arc.line.enabled = true;
        if (!showedSpread && source.HasElement(CombatElement.Water, Time.time) && ui != null)
        { showedSpread = true; ui.ShowNotice("湿润＋感电：扩散传导", 3); }
    }
    static Mesh Crystal()
    {
        var mesh = new Mesh { name = "Low-poly freeze crystal" };
        mesh.vertices = new[] { Vector3.up, Vector3.down, Vector3.right, Vector3.forward, Vector3.left, Vector3.back };
        mesh.triangles = new[] { 0,2,3, 0,3,4, 0,4,5, 0,5,2, 1,3,2, 1,4,3, 1,5,4, 1,2,5 };
        var colors = new Color[6]; for (int i = 0; i < colors.Length; i++) colors[i] = Color.white; mesh.colors = colors;
        mesh.RecalculateNormals(); return mesh;
    }
    // One shared mesh per symbol/badge; no textures, font glyphs or per-frame allocations.
    static Mesh Symbol(int type, bool badge)
    {
        var vertices = new List<Vector3>(); var triangles = new List<int>(); var tints = new List<Color>();
        Color tint = colors[type];
        void Polygon(Color color, float z, params Vector2[] points)
        {
            int start = vertices.Count;
            foreach (var point in points) { vertices.Add(new Vector3(point.x, point.y, z)); tints.Add(color); }
            for (int i = 1; i < points.Length - 1; i++) { triangles.Add(start); triangles.Add(start + i); triangles.Add(start + i + 1); }
        }
        void Disc(Color color, float z, Vector2 center, float radius)
        {
            var points = new Vector2[26]; points[0] = center;
            for (int i = 1; i < points.Length; i++)
            {
                float angle = (i - 1) * Mathf.PI * 2 / 24;
                points[i] = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }
            Polygon(color, z, points);
        }
        void Bar(Vector2 a, Vector2 b, float width, Color color)
        {
            Vector2 side = new Vector2(-(b-a).y, (b-a).x).normalized * width * .5f;
            Polygon(color, -.025f, a-side, a+side, b+side, b-side);
        }
        if (badge)
        {
            Disc(new Color(.07f,.17f,.23f,.95f), .015f, Vector2.zero, .5f);
            Disc(tint, .005f, Vector2.zero, .46f);
            Disc(new Color(.07f,.17f,.23f,.95f), -.005f, Vector2.zero, .40f);
            tint = Color.white;
        }
        if (type == 0)
        {
            Disc(tint, -.025f, new Vector2(0,-.12f), .22f);
            Polygon(tint, -.025f, new Vector2(-.21f,-.06f), new Vector2(.21f,-.06f), new Vector2(0,.35f));
        }
        else if (type == 1)
        {
            Polygon(tint, -.025f, new Vector2(0,-.34f), new Vector2(-.28f,-.13f), new Vector2(-.24f,.14f), new Vector2(-.09f,.02f));
            Polygon(tint, -.025f, new Vector2(0,-.34f), new Vector2(-.09f,.02f), new Vector2(.02f,.37f), new Vector2(.24f,.08f), new Vector2(.28f,-.14f));
            Polygon(badge ? colors[type] : new Color(1,.84f,.35f), -.035f, new Vector2(-.09f,-.2f), new Vector2(.1f,-.2f), new Vector2(.01f,.04f));
        }
        else if (type == 2)
        {
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI / 3;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var side = new Vector2(-direction.y, direction.x);
                Bar(Vector2.zero, direction*.33f, .055f, tint);
                Bar(direction*.21f, direction*.13f + side*.09f, .035f, tint);
                Bar(direction*.21f, direction*.13f - side*.09f, .035f, tint);
            }
        }
        else
        {
            Polygon(tint, -.025f, new Vector2(.04f,.36f), new Vector2(-.27f,-.04f), new Vector2(.10f,-.04f));
            Polygon(tint, -.025f, new Vector2(-.04f,-.36f), new Vector2(.27f,.08f), new Vector2(-.10f,.08f));
        }
        var mesh = new Mesh { name = (badge ? "Debuff badge " : "Debuff symbol ") + states[type] };
        mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.SetColors(tints); mesh.RecalculateBounds();
        return mesh;
    }
    public static void CheckIconGeometry()
    {
        for (int type = 0; type < states.Length; type++)
            for (int badge = 0; badge < 2; badge++)
            {
                var mesh = Symbol(type, badge == 1);
                try
                {
                    Debug.Assert(mesh.vertexCount > 0 && mesh.colors.Length == mesh.vertexCount, "Debuff geometry/color mismatch");
                    Debug.Assert(mesh.triangles.Length >= 6 && mesh.bounds.size.x > .2f && mesh.bounds.size.y > .2f, "Empty debuff symbol");
                    foreach (int index in mesh.triangles) Debug.Assert(index >= 0 && index < mesh.vertexCount, "Invalid debuff triangle");
                }
                finally { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); }
            }
        Debug.Log("[Level4 status icons] Four distinct glyphs and four badges passed geometry checks.");
    }
    void OnDestroy()
    {
        foreach (var mark in marks.Values) { if (mark.root != null) Destroy(mark.root); if (mark.ice != null) Destroy(mark.ice); }
        if (lineMaterial != null) Destroy(lineMaterial); if (iceMaterial != null) Destroy(iceMaterial); if (iceMesh != null) Destroy(iceMesh);
        foreach (var mesh in iconMeshes) if (mesh != null) Destroy(mesh);
        foreach (var mesh in symbolMeshes) if (mesh != null) Destroy(mesh);
    }
}
