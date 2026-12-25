using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class TabletopUIHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    Selectable selectable;
    Outline outline;
    ColorBlock originalColors;
    Vector3 originalScale;

    void Awake()
    {
        selectable = GetComponent<Selectable>();
        if (selectable == null || selectable.targetGraphic == null) return;
        originalColors = selectable.colors;
        originalScale = transform.localScale;
        var colors = originalColors;
        colors.highlightedColor = new Color(1f, .92f, .62f);
        colors.selectedColor = colors.highlightedColor;
        colors.colorMultiplier = Mathf.Max(1f, colors.colorMultiplier);
        selectable.colors = colors;
        outline = selectable.targetGraphic.GetComponent<Outline>();
        if (outline == null) outline = selectable.targetGraphic.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(.1f, .95f, 1f, 1f);
        outline.effectDistance = new Vector2(5f, -5f);
        outline.useGraphicAlpha = false;
        outline.enabled = false;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (selectable == null || !selectable.IsInteractable()) return;
        if (outline != null) outline.enabled = true;
        transform.localScale = originalScale * 1.06f;
    }

    public void OnPointerExit(PointerEventData eventData) { ResetHover(); }

    void OnDisable() { ResetHover(); }

    void ResetHover()
    {
        if (outline != null) outline.enabled = false;
        if (originalScale != Vector3.zero) transform.localScale = originalScale;
    }
}
