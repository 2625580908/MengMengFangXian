using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEditor.SceneManagement;
using System.Linq;

// One-time reference capture, called explicitly with -executeMethod; no daily menu.
public static class NativeVfxReferenceCapture
{
    public static void CaptureBeam()
    {
        var output = Path.GetFullPath("../Spatial Game/NativeSpatialLevel4/Verification/VfxMigration/UnityReference");
        Directory.CreateDirectory(output);
        var core = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/LazerOrange.mat");
        var wave = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/VFX/Shader/Penguin/laser.mat");
        var preview = new PreviewRenderUtility();
        try
        {
            var root = new GameObject("BeamReference");
            preview.AddSingleGO(root);
            for (int beam = 0; beam < 2; beam++)
            {
                for (int layer = 0; layer < 2; layer++)
                {
                    var child = new GameObject("Beam" + beam + "Layer" + layer);
                    child.transform.SetParent(root.transform, false);
                    var line = child.AddComponent<LineRenderer>();
                    line.sharedMaterial = layer == 0 ? core : wave;
                    line.useWorldSpace = true;
                    line.positionCount = 2;
                    line.numCapVertices = 2;
                    line.textureMode = layer == 0 ? LineTextureMode.Stretch : LineTextureMode.Tile;
                    line.startWidth = line.endWidth = (layer == 0 ? .055f : .24f) * .064f;
                    line.SetPosition(0, new Vector3(-.12f, beam * .0192f, 0));
                    line.SetPosition(1, new Vector3(.12f, beam * .0192f, 0));
                    line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    line.receiveShadows = false;
                }
            }
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            preview.camera.backgroundColor = new Color(.18f, .18f, .18f, 1);
            preview.camera.fieldOfView = 35;
            preview.camera.nearClipPlane = .001f;
            preview.camera.farClipPlane = 5;
            preview.camera.transform.position = new Vector3(0, .0096f, -.5f);
            preview.camera.transform.LookAt(new Vector3(0, .0096f, 0));
            Shader.SetGlobalVector("_Time", new Vector4(.025f, .5f, 1f, 1.5f));
            foreach (var line in root.GetComponentsInChildren<LineRenderer>())
            {
                var mesh = new Mesh();
                line.BakeMesh(mesh, preview.camera, true);
                Debug.Log("Beam UV " + line.name + ": min=" + mesh.uv.Min(uv => uv.x) + "; max=" + mesh.uv.Max(uv => uv.x));
                Object.DestroyImmediate(mesh);
            }
            preview.BeginStaticPreview(new Rect(0, 0, 1024, 768));
            preview.Render(true);
            var texture = preview.EndStaticPreview();
            File.WriteAllBytes(Path.Combine(output, "PenguinBeam_original_materials.png"), texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }
        finally { preview.Cleanup(); }
        Debug.Log("NativeVfxReferenceCapture: original beam materials complete");
    }

    [System.Serializable] class Anchor { public string slot; public Vector3 pivot, offset; public float speed; }
    [System.Serializable] class Anchors { public Anchor[] towers; }
    public static void CaptureAnchors()
    {
        var scene = EditorSceneManager.OpenScene("Assets/_Game/Scenes/PlayableLevels/Level_4.unity", OpenSceneMode.Single);
        var root = scene.GetRootGameObjects().Single(x => x.name == "TabletopRoot");
        var result = new Anchors { towers = root.GetComponentsInChildren<CuteDefense.Runtime.TowerSlotBinding>(true)
            .Where(slot => slot.GetComponentInChildren<TurretShoot>(true) != null).Select(slot => {
                var shoot = slot.GetComponentInChildren<TurretShoot>(true);
                return new Anchor { slot = slot.slotId,
                    pivot = root.transform.InverseTransformPoint(shoot.partToRotate.position),
                    offset = shoot.partToRotate.InverseTransformDirection(shoot.firePoint.position - shoot.partToRotate.position) / root.transform.lossyScale.x,
                    speed = shoot.bulletPrefab.GetComponent<Projectile>().speed };
            }).ToArray() };
        File.WriteAllText("../Spatial Game/NativeSpatialLevel4/Verification/VfxMigration/unity-projectile-anchors.json", JsonUtility.ToJson(result, true));
        Debug.Log("NativeVfxReferenceCapture: anchors complete");
    }
    public static void Capture()
    {
        var output = Path.GetFullPath("../Spatial Game/NativeSpatialLevel4/Verification/VfxMigration/UnityReference");
        Directory.CreateDirectory(output);
        var prefabs = new[] {
            "VFX_Crocodile_Attack_Hit", "VFX_Crocodile_Attack_Shoot",
            "VFX_Octopus_Attack_Bullet", "VFX_Octopus_Attack_Hit",
            "VFX_Rooster_Attack_Bullet", "VFX_Penguin_Attack_Hit_Fire", "VFX_Monster_Death"
        };
        var audit = new System.Text.StringBuilder();
        foreach (var name in prefabs)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Resources/Pool/" + name + ".prefab");
            if (prefab == null) throw new System.Exception("Missing reference " + name);
            var preview = new PreviewRenderUtility();
            try
            {
                var instance = Object.Instantiate(prefab);
                instance.transform.position = Vector3.zero;
                instance.transform.rotation = name == "VFX_Octopus_Attack_Hit" ? prefab.transform.rotation : Quaternion.identity;
                var multiplier = name == "VFX_Octopus_Attack_Hit" ? .65f : name == "VFX_Rooster_Attack_Bullet" ? .45f : name == "VFX_Penguin_Attack_Hit_Fire" ? .55f : 1f;
                instance.transform.localScale = prefab.transform.localScale * multiplier * .064f;
                preview.AddSingleGO(instance);
                var systems = instance.GetComponentsInChildren<ParticleSystem>(true);
                foreach (var ps in systems)
                {
                    ps.useAutoRandomSeed = false;
                    ps.randomSeed = 20261008;
                    if (name == "VFX_Octopus_Attack_Hit" && ps.name == "water")
                    {
                        var main = ps.main;
                        main.gravityModifier = 0;
                        main.startSpeed = 9;
                    }
                    audit.AppendLine(name + "/" + ps.name + ": lifetime=" + ps.main.startLifetime.constantMax + "; duration=" + ps.main.duration + "; loop=" + ps.main.loop);
                }
                preview.camera.clearFlags = CameraClearFlags.SolidColor;
                preview.camera.backgroundColor = new Color(.035f, .035f, .035f, 1);
                preview.camera.fieldOfView = 35;
                preview.camera.nearClipPlane = .001f;
                preview.camera.farClipPlane = 5;
                preview.camera.transform.position = new Vector3(.09f, .10f, -.19f);
                preview.camera.transform.LookAt(new Vector3(0, .018f, 0));
                foreach (var seconds in new[] { .1f, .3f, .6f, 1f })
                {
                    foreach (var ps in systems) ps.Simulate(seconds, false, true, false);
                    Shader.SetGlobalVector("_Time", new Vector4(seconds / 20, seconds, seconds * 2, seconds * 3));
                    preview.BeginStaticPreview(new Rect(0, 0, 768, 768));
                    preview.Render(true);
                    var texture = preview.EndStaticPreview();
                    File.WriteAllBytes(Path.Combine(output, name + "_" + seconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ".png"), texture.EncodeToPNG());
                    Object.DestroyImmediate(texture);
                }
            }
            finally { preview.Cleanup(); }
        }
        File.WriteAllText(Path.Combine(output, "source-playback.txt"), audit.ToString());
        Debug.Log("NativeVfxReferenceCapture: complete " + output);
    }
}
