using System.Collections.Generic;
using CuteDefense.Data;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

// Board-local, pooled visual feedback. Damage remains owned by the real projectile.
public sealed class AnimalAttackVfx : MonoBehaviour
{
    enum Kind { None, Water, Splash, Electric, Stun }
    sealed class Burst
    {
        public Transform root;
        public Transform[] pieces;
        public LineRenderer ring, sparks;
        public Kind kind;
        public float began, duration, radius;
        public bool secondary;
    }
    static AnimalAttackVfx host;
    public static int RabbitShots { get; private set; }
    public static int RabbitImpacts { get; private set; }
    public static int WaterImpacts { get; private set; }
    public static Vector3 LastRabbitImpactPosition { get; private set; }
    readonly List<Burst> bursts = new List<Burst>();
    readonly Dictionary<Renderer, bool> originalRenderers = new Dictionary<Renderer, bool>();
    readonly List<Material> ownedMaterials = new List<Material>();
    readonly List<AudioClip> ownedSounds = new List<AudioClip>();
    readonly Vector3[] history = new Vector3[6];
    Mesh crystal;
    Material water, white, violet, aquaLine, electricLine;
    AudioClip electricShot, electricHit;
    Transform flightRoot, core, shell;
    LineRenderer orbit, trail;
    Kind kind;
    bool isHost, flying;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCounters() { host = null; RabbitShots = RabbitImpacts = WaterImpacts = 0; LastRabbitImpactPosition = Vector3.zero; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        SceneManager.sceneLoaded += SceneLoaded;
    }
    static void SceneLoaded(Scene scene, LoadSceneMode mode) { if (scene.name == "Level_4") EnsureHost(); }
    static AnimalAttackVfx EnsureHost()
    {
        if (!Level4DemoProfile.Active || TabletopLevel.Instance == null) return null;
        if (host != null) return host;
        var go = new GameObject("Animal attack feedback"); go.transform.SetParent(TabletopLevel.Instance.transform, false);
        host = go.AddComponent<AnimalAttackVfx>(); host.isHost = true; host.Initialize();
        return host;
    }
    static Kind ShotKind(Projectile shot)
    {
        switch (shot.special)
        {
            case Chapter1TowerSpecial.Crocodile: return Kind.Water;
            case Chapter1TowerSpecial.Octopus: return Kind.Splash;
            case Chapter1TowerSpecial.ElectricRabbit: return Kind.Electric;
            default: return Kind.None;
        }
    }
    public static bool UsesDemoVisuals(Projectile shot) => Level4DemoProfile.Active && ShotKind(shot) != Kind.None;
    public static bool HasIndependentVisual(Projectile shot)
    {
        var effect = shot.GetComponent<AnimalAttackVfx>();
        return effect != null && effect.flying && effect.flightRoot != null && effect.flightRoot.gameObject.activeSelf;
    }
    public static void Begin(Projectile shot)
    {
        if (!UsesDemoVisuals(shot)) return;
        var owner = EnsureHost();
        if (owner == null) return;
        var effect = shot.GetComponent<AnimalAttackVfx>();
        if (effect == null) effect = shot.gameObject.AddComponent<AnimalAttackVfx>();
        effect.Configure(ShotKind(shot), owner);
        bool electric = shot.special == Chapter1TowerSpecial.ElectricRabbit;
        if (electric) RabbitShots++;
        if (electric) owner.Play(owner.electricShot);
        else if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(shot.shootSFX);
        owner.Emit(shot.transform.position, electric ? Kind.Electric : Kind.Water, electric ? .20f : .12f, true);
    }
    public static void ResetFlight(Projectile shot)
    {
        var effect = shot.GetComponent<AnimalAttackVfx>();
        if (effect != null) effect.ClearFlight();
    }
    public static bool Impact(Projectile shot, bool secondary)
    {
        if (!UsesDemoVisuals(shot)) return false;
        var owner = EnsureHost();
        if (owner == null) return false;
        var type = ShotKind(shot);
        if (type == Kind.Electric) { RabbitImpacts++; LastRabbitImpactPosition = shot.transform.position; } else WaterImpacts++;
        float radius = type == Kind.Splash ? Mathf.Max(.4f, shot.explosionRadius) : type == Kind.Electric ? .42f : .32f;
        owner.Emit(shot.transform.position, type, radius, secondary);
        if (type == Kind.Electric) owner.Play(owner.electricHit);
        else if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(shot.hitSFX, secondary ? .65f : 1f);
        var effect = shot.GetComponent<AnimalAttackVfx>();
        if (effect != null) effect.EndFlight();
        return true;
    }
    public static void CrocodileStun(EnemyBase enemy)
    {
        var owner = EnsureHost();
        if (owner != null && enemy != null)
            owner.Emit(enemy.transform.position + Vector3.up * TabletopLevel.Metres(.45f), Kind.Stun, .28f, true);
    }
    void Initialize()
    {
        crystal = new Mesh { name = "Faceted attack seed" };
        crystal.vertices = new[] { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        crystal.triangles = new[] { 0,4,2, 0,3,4, 0,5,3, 0,2,5, 1,2,4, 1,4,3, 1,3,5, 1,5,2 };
        crystal.colors = new[] { Color.white, Color.white, Color.white, Color.white, Color.white, Color.white };
        crystal.RecalculateNormals();
        water = Material(new Color(.38f, .78f, .90f, .94f));
        white = Material(new Color(.92f, 1f, 1f, .96f));
        violet = Material(new Color(.68f, .48f, .91f, .86f));
        aquaLine = Material(new Color(.47f, .85f, .94f, .65f));
        electricLine = Material(new Color(.70f, .84f, 1f, .88f));
        electricShot = Sound("Rabbit charge snap", .095f, 1500, 700, .30f);
        electricHit = Sound("Rabbit electric pop", .14f, 1900, 310, .55f);
        CoolPenguinBeam();
    }
    Material Material(Color color)
    {
        var material = new Material(Shader.Find("Sprites/Default")) { name = "Animal feedback material", color = color };
        ownedMaterials.Add(material); return material;
    }
    AudioClip Sound(string name, float seconds, float from, float to, float noise)
    {
        const int rate = 22050;
        var samples = new float[Mathf.CeilToInt(seconds * rate)]; uint state = 1729;
        float phase = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)samples.Length; phase += Mathf.Lerp(from, to, t) * Mathf.PI * 2 / rate;
            state = state * 1664525u + 1013904223u;
            float grain = ((state >> 8) / 16777215f) * 2 - 1;
            float envelope = Mathf.Min(1, t * 20) * Mathf.Pow(1 - t, 2);
            samples[i] = (Mathf.Sin(phase) * (1 - noise) + grain * noise) * envelope * .35f;
        }
        var clip = AudioClip.Create(name, samples.Length, 1, rate, false); clip.SetData(samples, 0);
        ownedSounds.Add(clip); return clip;
    }
    void Play(AudioClip clip) { if (AudioManager.Instance != null) AudioManager.Instance.PlayClip(clip, .8f); }
    void CoolPenguinBeam()
    {
        foreach (var beam in TabletopLevel.Instance.GetComponentsInChildren<TabletopPenguinEyeBeam>(true))
        {
            if (beam.beamMaterial != null)
            {
                var copy = new Material(beam.beamMaterial) { name = "Level4 ice beam core" };
                Tint(copy, new Color(.70f, .94f, 1f));
                if (copy.HasProperty("_BaseMap")) copy.SetTexture("_BaseMap", Texture2D.whiteTexture);
                ownedMaterials.Add(copy); beam.beamMaterial = copy;
            }
            if (beam.waveMaterial != null)
            {
                var copy = new Material(beam.waveMaterial) { name = "Level4 ice beam flow" };
                Tint(copy, new Color(.43f, .68f, .95f, .7f)); ownedMaterials.Add(copy); beam.waveMaterial = copy;
            }
            foreach (var line in beam.GetComponentsInChildren<LineRenderer>(true))
                line.sharedMaterial = line.name.Contains("wave") ? beam.waveMaterial : beam.beamMaterial;
        }
    }
    static void Tint(Material material, Color color)
    {
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_TintColor")) material.SetColor("_TintColor", color);
        if (material.HasProperty("_MainColor")) material.SetColor("_MainColor", color);
        if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", color);
    }
    Transform Piece(Transform parent, string name, Material material)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false);
        go.GetComponent<MeshFilter>().sharedMesh = crystal;
        var renderer = go.GetComponent<MeshRenderer>(); renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
        return go.transform;
    }
    static LineRenderer Line(Transform parent, string name, Material material, int count, bool loop)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        var line = go.AddComponent<LineRenderer>(); line.sharedMaterial = material; line.positionCount = count;
        line.useWorldSpace = false; line.loop = loop; line.numCapVertices = 2;
        line.shadowCastingMode = ShadowCastingMode.Off; line.receiveShadows = false; return line;
    }
    void Configure(Kind type, AnimalAttackVfx owner)
    {
        ClearFlight(); kind = type;
        if (flightRoot == null)
        {
            flightRoot = new GameObject("Animal projectile visual").transform; flightRoot.SetParent(transform, false);
            core = owner.Piece(flightRoot, "Charged core", owner.white);
            shell = owner.Piece(flightRoot, "Faceted pearl", owner.water);
            orbit = Line(flightRoot, "Charge orbit", owner.electricLine, 18, true);
            trail = Line(flightRoot, "Projectile wake", owner.aquaLine, history.Length, false);
        }
        foreach (var renderer in GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.transform == flightRoot || renderer.transform.IsChildOf(flightRoot)) continue;
            if (!originalRenderers.ContainsKey(renderer)) originalRenderers.Add(renderer, renderer.enabled);
            renderer.enabled = false;
        }
        var scale = transform.lossyScale; float unit = TabletopLevel.UnitScale;
        flightRoot.localScale = new Vector3(unit / Mathf.Max(.00001f, Mathf.Abs(scale.x)), unit / Mathf.Max(.00001f, Mathf.Abs(scale.y)), unit / Mathf.Max(.00001f, Mathf.Abs(scale.z)));
        bool electric = type == Kind.Electric;
        shell.GetComponent<MeshRenderer>().sharedMaterial = electric ? owner.violet : owner.water;
        shell.localScale = electric ? new Vector3(.085f, .085f, .14f) : type == Kind.Splash ? new Vector3(.14f, .14f, .20f) : Vector3.one * .10f;
        core.localScale = Vector3.one * (electric ? .065f : .045f);
        orbit.gameObject.SetActive(electric); orbit.startWidth = orbit.endWidth = .014f;
        trail.sharedMaterial = electric ? owner.electricLine : owner.aquaLine;
        trail.startWidth = electric ? .045f : .025f; trail.endWidth = .003f;
        for (int i = 0; i < history.Length; i++) history[i] = owner.transform.InverseTransformPoint(transform.position);
        flightRoot.gameObject.SetActive(true); flying = true;
    }
    void EndFlight() { flying = false; if (flightRoot != null) flightRoot.gameObject.SetActive(false); }
    void ClearFlight()
    {
        EndFlight();
        foreach (var item in originalRenderers) if (item.Key != null) item.Key.enabled = item.Value;
        originalRenderers.Clear();
    }
    void LateUpdate()
    {
        if (isHost)
        {
            UpdateBursts(); return;
        }
        if (!flying || host == null || flightRoot == null) return;
        core.localScale = Vector3.one * ((kind == Kind.Electric ? .065f : .045f) * (1 + .12f * Mathf.Sin(Time.time * 55)));
        for (int i = history.Length - 1; i > 0; i--) history[i] = history[i - 1];
        history[0] = host.transform.InverseTransformPoint(transform.position);
        for (int i = 0; i < history.Length; i++)
        {
            Vector3 position = flightRoot.InverseTransformPoint(host.transform.TransformPoint(history[i]));
            if (kind == Kind.Electric && i > 0 && i < history.Length - 1)
                position += Vector3.right * (((i & 1) == 0 ? 1 : -1) * .045f);
            trail.SetPosition(i, position);
        }
        if (kind != Kind.Electric) return;
        for (int i = 0; i < orbit.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2 / orbit.positionCount + Time.time * 15;
            orbit.SetPosition(i, new Vector3(Mathf.Cos(angle) * .16f, Mathf.Sin(angle) * .16f, Mathf.Sin(angle * 2) * .055f));
        }
    }
    void Emit(Vector3 position, Kind type, float radius, bool secondary)
    {
        Burst burst = null;
        foreach (var candidate in bursts) if (!candidate.root.gameObject.activeSelf) { burst = candidate; break; }
        if (burst == null && bursts.Count < 24)
        {
            burst = new Burst { root = new GameObject("Attack impact").transform, pieces = new Transform[6] };
            burst.root.SetParent(transform, false);
            for (int i = 0; i < burst.pieces.Length; i++) burst.pieces[i] = Piece(burst.root, "Impact fragment", water);
            burst.ring = Line(burst.root, "Impact ripple", aquaLine, 24, true);
            burst.sparks = Line(burst.root, "Electric crown", electricLine, 13, false);
            bursts.Add(burst);
        }
        if (burst == null) burst = bursts[0];
        burst.root.position = position; burst.root.localRotation = Quaternion.identity; burst.root.localScale = Vector3.one;
        burst.kind = type; burst.radius = radius; burst.secondary = secondary; burst.began = Time.time;
        burst.duration = type == Kind.Stun ? .25f : type == Kind.Electric ? .28f : type == Kind.Splash ? .42f : .24f;
        burst.root.gameObject.SetActive(true);
        burst.ring.gameObject.SetActive(type != Kind.Stun);
        burst.sparks.gameObject.SetActive(type == Kind.Electric);
        foreach (var piece in burst.pieces) piece.GetComponent<MeshRenderer>().sharedMaterial = type == Kind.Electric ? violet : secondary ? white : water;
        UpdateBurst(burst);
    }
    void UpdateBursts()
    {
        foreach (var burst in bursts)
        {
            if (!burst.root.gameObject.activeSelf) continue;
            if (Time.time - burst.began >= burst.duration) { burst.root.gameObject.SetActive(false); continue; }
            UpdateBurst(burst);
        }
    }
    static void UpdateBurst(Burst burst)
    {
        float t = Mathf.Clamp01((Time.time - burst.began) / burst.duration);
        float radius = burst.radius * Mathf.Lerp(.12f, 1f, Mathf.Sqrt(t));
        float fade = 1 - t;
        bool electric = burst.kind == Kind.Electric;
        if (burst.kind == Kind.Stun)
        {
            for (int i = 0; i < burst.pieces.Length; i++)
            {
                float angle = i * Mathf.PI * 2 / burst.pieces.Length + t * 4;
                burst.pieces[i].localPosition = new Vector3(Mathf.Cos(angle), .15f, Mathf.Sin(angle)) * burst.radius;
                burst.pieces[i].localScale = Vector3.one * (.045f * fade);
                burst.pieces[i].localRotation = Quaternion.Euler(0, t * 90, 45);
            }
            return;
        }
        for (int i = 0; i < burst.pieces.Length; i++)
        {
            float angle = i * Mathf.PI * 2 / burst.pieces.Length + .3f;
            Vector3 radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            float lift = electric ? .08f * Mathf.Sin(t * Mathf.PI) : Mathf.Sin(t * Mathf.PI) * burst.radius * .5f;
            burst.pieces[i].localPosition = radial * radius + Vector3.up * lift;
            burst.pieces[i].localRotation = Quaternion.Euler(i * 41, i * 67 + t * 80, 20);
            float size = (electric ? .065f : .085f) * fade;
            burst.pieces[i].localScale = new Vector3(size, size * (electric ? 2.3f : 1.4f), size);
        }
        burst.ring.startWidth = burst.ring.endWidth = (electric ? .025f : .035f) * fade;
        for (int i = 0; i < burst.ring.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2 / burst.ring.positionCount;
            burst.ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, .025f, Mathf.Sin(angle) * radius));
        }
        if (!electric) return;
        burst.sparks.startWidth = burst.sparks.endWidth = .018f * fade;
        for (int i = 0; i < burst.sparks.positionCount; i++)
        {
            float angle = i * Mathf.PI * 4 / (burst.sparks.positionCount - 1);
            float reach = (i & 1) == 0 ? radius : radius * .38f;
            burst.sparks.SetPosition(i, new Vector3(Mathf.Cos(angle) * reach, Mathf.Sin(i * 1.7f) * radius * .25f, Mathf.Sin(angle) * reach));
        }
    }
    void OnDisable() { if (!isHost) ClearFlight(); }
    void OnDestroy()
    {
        if (!isHost) return;
        if (host == this) host = null;
        foreach (var material in ownedMaterials) if (material != null) Destroy(material);
        foreach (var sound in ownedSounds) if (sound != null) Destroy(sound);
        if (crystal != null) Destroy(crystal);
    }
}
