using System.Collections.Generic;
using System.Linq;
using CuteDefense.Runtime;
using TMPro;
using UnityEngine.TextCore.LowLevel;
using UnityEngine;
using UnityEngine.UI;

// Reuses the Level4 scene-authored UI. This component only adapts new gameplay and status fonts.
public sealed class Level4DemoUI : MonoBehaviour
{
    public TMP_FontAsset font;
    public TMP_FontAsset Font => runtimeFont != null ? runtimeFont : font;
    public TowerSlotBinding SelectedTower => legacyUpgrade != null ? legacyUpgrade.SelectedTower : null;
    public Button UpgradeButton { get; private set; }
    public Button WaveButton { get; private set; }
    public Button RestartButton { get; private set; }
    public Canvas HudCanvas { get; private set; }
    public Canvas TowerCanvas { get; private set; }
    public string Notification { get; private set; } = "";

    TurretUpgrade legacyUpgrade;
    ButtonMaster legacyButtons;
    TMP_FontAsset runtimeFont;
    TMP_Text waveCaption;
    readonly Dictionary<TMP_FontAsset, TMP_FontAsset> legacyFonts = new Dictionary<TMP_FontAsset, TMP_FontAsset>();
    readonly Dictionary<Material, Material> legacyTextMaterials = new Dictionary<Material, Material>();

    void Start()
    {
        if (gameObject.scene.name != "Level_4") { enabled = false; return; }
        var labels = FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(x => x.gameObject.scene == gameObject.scene).ToArray();
        PrepareFonts(labels);
        legacyUpgrade = FindObjectsByType<TurretUpgrade>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(x => x.gameObject.scene == gameObject.scene);
        legacyButtons = FindObjectsByType<ButtonMaster>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(x => x.gameObject.scene == gameObject.scene);
        var buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(x => x.gameObject.scene == gameObject.scene).ToArray();
        WaveButton = buttons.FirstOrDefault(x => x.name == "NextRoundButton");
        if (WaveButton)
        {
            waveCaption = WaveButton.GetComponentInChildren<TMP_Text>(true);
            WaveActionCaption.Configure(WaveButton, waveCaption);
        }
        UpgradeButton = legacyUpgrade != null ? legacyUpgrade.UpgradeButtonUI.GetComponent<Button>() : null;
        RestartButton = buttons.FirstOrDefault(x => Calls(x, "OnRestart") && legacyButtons != null && legacyButtons.WinUI != null && x.transform.IsChildOf(legacyButtons.WinUI.transform))
            ?? buttons.FirstOrDefault(x => Calls(x, "OnRestart"));
        var display = FindObjectsByType<UIDisplay>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(x => x.gameObject.scene == gameObject.scene);
        HudCanvas = display != null ? display.roundText.canvas : null;
        TowerCanvas = UpgradeButton != null ? UpgradeButton.GetComponentInParent<Canvas>() : null;
        foreach (var button in buttons)
        {
            if (!Calls(button, "OnNextLevel")) continue;
            // This standalone demo has no following level. Reuse the original button's presentation.
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(RestartLevel);
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = "再玩一次";
            var text = button.GetComponentInChildren<Text>(true);
            if (text != null) text.text = "再玩一次";
        }
        Refresh();
    }
    static bool Calls(Button button, string method)
    {
        for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
            if (button.onClick.GetPersistentMethodName(i) == method) return true;
        return false;
    }
    void PrepareFonts(TMP_Text[] labels)
    {
        if (font == null) font = labels.Select(x => x.font).FirstOrDefault(x => x != null && x.HasCharacter('防'));
        var source = font != null ? font.sourceFontFile : null;
        if (source == null) { Debug.LogError("Level4 status font requires its included Chinese source data.", this); return; }
        runtimeFont = TMP_FontAsset.CreateFontAsset(source, 64, 8, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
        runtimeFont.name = "Level4 runtime status font";
        runtimeFont.hideFlags = HideFlags.HideAndDontSave;
        runtimeFont.fallbackFontAssetTable = new List<TMP_FontAsset>();
        string copy = "0123456789/-+.: ·×水火冰风电普通敌人属性湿润灼烧霜蚀感电急冷冻结扩散传导热裂破壳再玩一次即将来敌";
        foreach (var label in labels) copy += label.text;
        var context = GetComponent<LevelContext>();
        if (context != null && context.definition != null)
        {
            foreach (var tower in context.definition.deployment.towers)
                if (tower.tower.definition != null) copy += tower.tower.definition.displayName;
            foreach (var wave in context.definition.waves.rounds)
            {
                copy += wave.displayName + wave.purpose;
                foreach (var group in wave.groups) copy += group.enemy.Name;
            }
        }
        var supported = new string(copy.Distinct().Where(c => !char.IsControl(c) && source.HasCharacter(c)).ToArray());
        if (!runtimeFont.TryAddCharacters(supported, out string missing, false) && !string.IsNullOrEmpty(missing))
            Debug.LogError("Level4 runtime status font is missing: " + missing, this);
        runtimeFont.atlasPopulationMode = AtlasPopulationMode.Static;
        runtimeFont.material.hideFlags = HideFlags.HideAndDontSave;
        foreach (var atlas in runtimeFont.atlasTextures) if (atlas != null) atlas.hideFlags = HideFlags.HideAndDontSave;
        foreach (var label in labels)
        {
            var original = label.font;
            if (original == null) continue;
            var originalMaterial = label.fontSharedMaterial;
            if (!legacyFonts.TryGetValue(original, out var clone))
            {
                // Retain the original atlas, glyph metrics and typeface; only mutable lookup state is copied.
                clone = Instantiate(original);
                clone.name = original.name + " Level4 runtime copy";
                clone.hideFlags = HideFlags.HideAndDontSave;
                clone.material = Instantiate(original.material);
                clone.material.hideFlags = HideFlags.HideAndDontSave;
                clone.atlasPopulationMode = AtlasPopulationMode.Static;
                clone.fallbackFontAssetTable = new List<TMP_FontAsset> { runtimeFont };
                legacyFonts.Add(original, clone);
            }
            label.font = clone;
            if (originalMaterial == null || originalMaterial == original.material) continue;
            if (!legacyTextMaterials.TryGetValue(originalMaterial, out var textMaterial))
            {
                textMaterial = Instantiate(originalMaterial);
                textMaterial.hideFlags = HideFlags.HideAndDontSave;
                legacyTextMaterials.Add(originalMaterial, textMaterial);
            }
            label.fontSharedMaterial = textMaterial;
        }
    }
    public void SelectTower(TowerSlotBinding slot)
    {
        if (legacyUpgrade != null) legacyUpgrade.SelectTower(slot);
        Refresh();
    }
    public void UpgradeSelected()
    {
        if (legacyUpgrade != null) legacyUpgrade.UpgradeButton();
        Refresh();
    }
    public void StartNextWave()
    {
        if (StatusManager.Current != null && StatusManager.Current.CanStartRound && WaveButton != null)
            WaveButton.onClick.Invoke();
    }
    public void TogglePause()
    {
        if (legacyButtons == null) return;
        if (Time.timeScale > 0) legacyButtons.OnPause(); else legacyButtons.OnResume();
    }
    public void RestartLevel()
    {
        if (legacyButtons != null) legacyButtons.OnRestart();
    }
    public void ShowNotice(string message, float seconds = 2.5f)
    {
        // Status effects remain visible above enemies; no replacement HUD is created.
        Notification = message;
    }
    void Update() { Refresh(); }
    void Refresh()
    {
        if (WaveButton != null) WaveButton.interactable = StatusManager.Current != null && StatusManager.Current.CanStartRound;
        WaveActionCaption.Set(waveCaption, LevelStatus.Round);
        if (legacyUpgrade != null) legacyUpgrade.RefreshSelection();
    }
    public static Bounds MeasureBoard(TabletopLevel level)
    {
        bool found = false; Bounds bounds = new Bounds(Vector3.zero, Vector3.one);
        foreach (var mesh in level.GetComponentsInChildren<MeshFilter>())
        {
            var renderer = mesh.GetComponent<MeshRenderer>();
            if (mesh.sharedMesh == null || renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy || mesh.GetComponentInParent<Canvas>() != null || mesh.name.Contains("Hover")) continue;
            var b = mesh.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var p = level.transform.InverseTransformPoint(mesh.transform.TransformPoint(corner));
                if (!found) { bounds = new Bounds(p, Vector3.zero); found = true; } else bounds.Encapsulate(p);
            }
        }
        return bounds;
    }
    void OnDestroy()
    {
        foreach (var material in legacyTextMaterials.Values) Destroy(material);
        foreach (var clone in legacyFonts.Values)
        {
            // TMP destroys every entry in atlasTextures on font destruction. These are borrowed source atlases.
            clone.atlasTextures = System.Array.Empty<Texture2D>();
            var ownedMaterial = clone.material;
            clone.material = null;
            if (ownedMaterial != null) Destroy(ownedMaterial);
            Destroy(clone);
        }
        if (runtimeFont == null) return;
        var ownedAtlases = runtimeFont.atlasTextures;
        runtimeFont.atlasTextures = System.Array.Empty<Texture2D>();
        foreach (var atlas in ownedAtlases) if (atlas != null) Destroy(atlas);
        var statusMaterial = runtimeFont.material;
        runtimeFont.material = null;
        if (statusMaterial != null) Destroy(statusMaterial);
        Destroy(runtimeFont);
    }
}
