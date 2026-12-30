using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal static class WaveActionCaption
{
    public static void Configure(Button button, TMP_Text label)
    {
        if (!button || !label) return;
        var colors = button.colors;
        colors.disabledColor = new Color32(220, 209, 171, 255);
        button.colors = colors;
        label.color = new Color32(21, 33, 49, 255);
        label.fontStyle |= FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.enableAutoSizing = true;
        Set(label, LevelStatus.Round);
    }

    public static void Set(TMP_Text label, int round, string preparationHint = null)
    {
        if (!label) return;
        bool firstWave = round == 0 && preparationHint == null;
        string caption = preparationHint ?? (firstWave ? "开始" : "开始下一波");
        float size = firstWave ? 56f : 36f;
        if (label.text == caption && label.fontSizeMax == size) return;
        label.fontSizeMin = firstWave ? 46f : 25f;
        label.fontSizeMax = size;
        label.fontSize = size;
        label.text = caption;
    }
}
