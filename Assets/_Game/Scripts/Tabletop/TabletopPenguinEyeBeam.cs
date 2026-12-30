using UnityEngine;

public sealed class TabletopPenguinEyeBeam : MonoBehaviour
{
    public Transform firstPenguin;
    public Transform secondPenguin;
    public Transform firstEmitter, secondEmitter;
    public Material beamMaterial;
    public Material waveMaterial;
    public Vector3 firstEye = new Vector3(.20f, .69f, -.12f);
    public Vector3 secondEye = new Vector3(.20f, .69f, .15f);
    public float widthInLevelUnits = .055f;
    public float waveWidthInLevelUnits = .24f;
    public float ringRadiusInLevelUnits = .3f;
    public float ringSpeed = 1.4f;

    readonly LineRenderer[] cores = new LineRenderer[2];
    readonly LineRenderer[] waves = new LineRenderer[2];
    readonly LineRenderer[] rings = new LineRenderer[2];
    TurretLazer laser;
    public Vector3 FirstEyeCenter => firstEmitter ? firstEmitter.position : firstPenguin.TransformPoint((firstEye+secondEye)*.5f);
    public Vector3 SecondEyeCenter => secondEmitter ? secondEmitter.position : secondPenguin.TransformPoint(-(firstEye+secondEye)*.5f+Vector3.up*(firstEye.y+secondEye.y));

    void Awake()
    {
        if (firstPenguin == null || secondPenguin == null || beamMaterial == null) return;
        laser = GetComponentInParent<TurretLazer>();
        for (int beam = 0; beam < 2; beam++)
        {
            cores[beam] = CreateLine("Eye beam core " + (beam + 1), beamMaterial, 2);
            waves[beam] = CreateLine("Eye beam flowing wave " + (beam + 1),
                waveMaterial != null ? waveMaterial : beamMaterial, 2);
            waves[beam].textureMode = LineTextureMode.Tile;
        }
        for (int side = 0; side < 2; side++)
            rings[side] = CreateLine("Eye beams inward ring " + side, beamMaterial, 24);
    }

    LineRenderer CreateLine(string name, Material material, int points)
    {
        var child = new GameObject(name);
        child.transform.SetParent(transform, false);
        var line = child.AddComponent<LineRenderer>();
        line.enabled = false;
        line.startWidth = line.endWidth = 0;
        line.sharedMaterial = material;
        line.useWorldSpace = true;
        line.positionCount = points;
        line.numCapVertices = points == 2 ? 2 : 0;
        line.loop = points > 2;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }

    void HideLines()
    {
        foreach (var line in cores) if (line != null) line.enabled = false;
        foreach (var line in waves) if (line != null) line.enabled = false;
        foreach (var line in rings) if (line != null) line.enabled = false;
    }
    void OnDisable() { HideLines(); }

    void LateUpdate()
    {
        if (cores[0] == null || laser == null) { HideLines(); return; }
        bool chapter=laser.IsChapterPenguin;
        Vector3 chapterStart=Vector3.zero, chapterEnd=Vector3.zero;
        if(chapter ? !laser.TryGetChapterBeam(out chapterStart,out chapterEnd) : laser.CurrentTarget==null)
        { HideLines(); return; }

        Vector3 up = TabletopLevel.Instance != null ? TabletopLevel.Instance.transform.up : Vector3.up;
        float coreWidth = TabletopLevel.Metres(widthInLevelUnits);
        float waveWidth = TabletopLevel.Metres(waveWidthInLevelUnits) *
            (1f + .12f * Mathf.Sin(Time.time * 12f));
        float ringTravel = Mathf.Repeat(Time.time * ringSpeed, 1f);
        float appear = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(ringTravel / .12f));
        float vanish = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((ringTravel - .82f) / .18f));
        float ringWidth = coreWidth * .45f * appear * vanish;
        float ringRadius = TabletopLevel.Metres(Mathf.Lerp(.16f, ringRadiusInLevelUnits, ringTravel));
        Vector3 left = Vector3.zero;
        Vector3 right = Vector3.zero;

        for (int beam = 0; beam < 2; beam++)
        {
            Vector3 start = firstPenguin.TransformPoint(beam == 0 ? firstEye : secondEye);
            Vector3 pairedEye = beam == 0 ? secondEye : firstEye;
            Vector3 end = secondPenguin.TransformPoint(new Vector3(-pairedEye.x, pairedEye.y, -pairedEye.z));
            if(firstEmitter && secondEmitter)
            {
                var offset=Vector3.Cross(up,(SecondEyeCenter-FirstEyeCenter).normalized)*(.065f*(beam==0?-1f:1f));
                start=FirstEyeCenter+offset;end=SecondEyeCenter+offset;
            }
            if(chapter)
            {
                // Both visible cores follow the exact fixed round axis used by damage.
                Vector3 side=firstPenguin.TransformVector((secondEye-firstEye)*.5f)*(beam==0?-1f:1f);
                start=chapterStart+side; end=chapterEnd+side;
            }
            left += start * .5f;
            right += end * .5f;
            cores[beam].SetPosition(0, start);
            cores[beam].SetPosition(1, end);
            waves[beam].SetPosition(0, start);
            waves[beam].SetPosition(1, end);
            cores[beam].startWidth = cores[beam].endWidth = coreWidth;
            waves[beam].startWidth = waves[beam].endWidth = waveWidth;
            cores[beam].enabled = waves[beam].enabled = true;
        }

        Vector3 axis = (right - left).normalized;
        Vector3 radialUp = Vector3.ProjectOnPlane(up, axis).normalized;
        Vector3 radialSide = Vector3.Cross(axis, radialUp);
        Vector3 middle = (left + right) * .5f;
        for (int side = 0; side < 2; side++)
        {
            var ring = rings[side];
            Vector3 center = Vector3.Lerp(side == 0 ? left : right, middle, ringTravel);
            ring.startWidth = ring.endWidth = ringWidth;
            for (int point = 0; point < ring.positionCount; point++)
            {
                float angle = point * (Mathf.PI * 2f / ring.positionCount);
                float ripple = 1f + .12f * Mathf.Sin(angle * 3f + Time.time * 12f + side) +
                    .05f * Mathf.Sin(angle * 5f - Time.time * 9f);
                ring.SetPosition(point, center + ringRadius * ripple *
                    (radialUp * Mathf.Cos(angle) + radialSide * Mathf.Sin(angle)));
            }
            ring.enabled = true;
        }
    }
}
