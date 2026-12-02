using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Barra das algemas, abaixo dos coracoes: enche enquanto o guarda persegue.
/// Cheia, ele da o bote e tira uma vida. Criada pelo ScoreManager.
/// </summary>
public class ChaseMeterUI : MonoBehaviour
{
    private static readonly Color Calm = new Color(1f, 0.82f, 0.25f);
    private static readonly Color Danger = new Color(1f, 0.2f, 0.18f);

    private CanvasGroup group;
    private RectTransform fill;
    private Image fillImage;
    private TextMeshProUGUI label;
    private float shown;

    public static ChaseMeterUI Create(RectTransform hud, TextMeshProUGUI style)
    {
        GameObject go = new GameObject("Algemas", typeof(RectTransform), typeof(CanvasGroup));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(hud, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(60f, -118f);
        rect.sizeDelta = new Vector2(430f, 44f);

        ChaseMeterUI ui = go.AddComponent<ChaseMeterUI>();
        ui.group = go.GetComponent<CanvasGroup>();
        ui.group.alpha = 0f;
        ui.group.blocksRaycasts = false;

        ui.label = new GameObject("Texto", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        RectTransform text = ui.label.rectTransform;
        text.SetParent(rect, false);
        text.anchorMin = new Vector2(0f, 0f);
        text.anchorMax = new Vector2(0f, 1f);
        text.pivot = new Vector2(0f, 0.5f);
        text.sizeDelta = new Vector2(150f, 0f);
        ui.label.font = style.font;
        ui.label.fontSharedMaterial = style.fontSharedMaterial;
        ui.label.fontSize = 20f;
        ui.label.alignment = TextAlignmentOptions.MidlineLeft;
        ui.label.textWrappingMode = TextWrappingModes.NoWrap;
        ui.label.raycastTarget = false;
        ui.label.text = "GUARDA";

        // Moldura escura, fundo e preenchimento
        RectTransform frame = Box(rect, "Moldura", new Color(0.05f, 0.05f, 0.1f, 0.9f));
        frame.anchorMin = new Vector2(0f, 0.2f);
        frame.anchorMax = new Vector2(1f, 0.8f);
        frame.offsetMin = new Vector2(150f, 0f);
        frame.offsetMax = Vector2.zero;

        RectTransform back = Box(frame, "Fundo", new Color(0.25f, 0.25f, 0.32f, 0.9f));
        back.anchorMin = Vector2.zero;
        back.anchorMax = Vector2.one;
        back.offsetMin = new Vector2(4f, 4f);
        back.offsetMax = new Vector2(-4f, -4f);

        ui.fill = Box(back, "Algemas", Calm);
        ui.fill.anchorMin = Vector2.zero;
        ui.fill.anchorMax = new Vector2(0f, 1f);
        ui.fill.offsetMin = ui.fill.offsetMax = Vector2.zero;
        ui.fillImage = ui.fill.GetComponent<Image>();
        return ui;
    }

    private static RectTransform Box(RectTransform parent, string boxName, Color color)
    {
        GameObject go = new GameObject(boxName, typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        Image image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private void Update()
    {
        PursuerGuard guard = PursuerGuard.Instance;
        bool chasing = guard != null && guard.IsPursuing;
        float grip = guard != null ? guard.Grip : 0f;

        group.alpha = Mathf.MoveTowards(group.alpha, chasing ? 1f : 0f, Time.unscaledDeltaTime * 4f);
        if (group.alpha <= 0f) return;

        shown = Mathf.MoveTowards(shown, grip, Time.unscaledDeltaTime * 2f);
        fill.anchorMax = new Vector2(shown, 1f);

        // Perto de encher, pisca em vermelho
        bool striking = guard != null && guard.IsStriking;
        float flash = striking || shown > 0.75f ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (striking ? 30f : 12f)) : 0f;
        Color color = Color.Lerp(Calm, Danger, Mathf.Max(Mathf.InverseLerp(0.4f, 1f, shown), flash));
        fillImage.color = color;
        label.color = Color.Lerp(Color.white, Danger, flash);
        label.text = striking ? "CUIDADO!" : "GUARDA";
    }
}
