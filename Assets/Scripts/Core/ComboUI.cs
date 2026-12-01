using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Mostra o multiplicador e a barra de tempo no topo da HUD, e os textos de moedas sobre os inimigos.
/// Criado em tempo de jogo pelo ScoreManager, com a mesma fonte da HUD.
/// </summary>
public class ComboUI : MonoBehaviour
{
    private static readonly Color[] LevelColors =
    {
        Color.white,
        new Color(1f, 0.86f, 0.25f),
        new Color(1f, 0.6f, 0.2f),
        new Color(1f, 0.35f, 0.3f),
        new Color(0.95f, 0.4f, 1f)
    };

    private const float BarWidth = 220f;

    private RectTransform root;
    private TextMeshProUGUI label;
    private Image barFill;
    private CanvasGroup group;
    private TMP_FontAsset worldFont;
    private Coroutine animationRoutine;

    /// <summary>Cria o visual dentro da HUD, usando o texto de moedas como modelo de fonte.</summary>
    public static ComboUI Create(RectTransform hud, TextMeshProUGUI style)
    {
        GameObject go = new GameObject("Combo", typeof(RectTransform), typeof(CanvasGroup));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(hud, false);
        rect.SetAsFirstSibling(); // atras do menu de pausa
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(120f, -90f);
        rect.sizeDelta = new Vector2(400f, 100f);

        ComboUI ui = go.AddComponent<ComboUI>();
        ui.Build(rect, style);
        return ui;
    }

    private void Build(RectTransform rect, TextMeshProUGUI style)
    {
        root = rect;
        worldFont = style.font;
        group = GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        group.alpha = 0f;

        GameObject textObject = new GameObject("Texto", typeof(RectTransform));
        textObject.transform.SetParent(rect, false);
        label = textObject.AddComponent<TextMeshProUGUI>();
        label.font = style.font;
        label.fontSharedMaterial = style.fontSharedMaterial;
        label.fontSize = 56f;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.rectTransform.sizeDelta = new Vector2(400f, 70f);
        label.rectTransform.anchoredPosition = new Vector2(0f, 14f);

        Image background = CreateBar("Barra", rect, new Color(0.1f, 0.1f, 0.16f, 0.85f), new Vector2(BarWidth + 8f, 18f));
        background.rectTransform.anchoredPosition = new Vector2(0f, -36f);

        barFill = CreateBar("Tempo", background.rectTransform, Color.white, new Vector2(BarWidth, 10f));
        barFill.rectTransform.anchorMin = barFill.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        barFill.rectTransform.pivot = new Vector2(0f, 0.5f);
        barFill.rectTransform.anchoredPosition = new Vector2(4f, 0f);
    }

    private static Image CreateBar(string barName, RectTransform parent, Color color, Vector2 size)
    {
        GameObject go = new GameObject(barName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        image.rectTransform.sizeDelta = size;
        return image;
    }

    private void Update()
    {
        if (ComboManager.Instance == null) return;

        float ratio = ComboManager.Instance.Multiplier > 1 ? ComboManager.Instance.TimeRatio : 0f;
        barFill.rectTransform.sizeDelta = new Vector2(BarWidth * ratio, 10f);
    }

    public void OnMultiplierChanged(int previous, int current)
    {
        // HUD escondida (Game Over): coroutines nao rodam
        if (!isActiveAndEnabled) return;

        if (animationRoutine != null) StopCoroutine(animationRoutine);

        if (current > 1)
        {
            Color color = LevelColors[Mathf.Min(current - 1, LevelColors.Length - 1)];
            label.text = $"x{current}";
            label.color = color;
            barFill.color = color;
            group.alpha = 1f;
            animationRoutine = StartCoroutine(PopRoutine(current > previous ? 0.7f : -0.2f));
        }
        else
        {
            animationRoutine = StartCoroutine(VanishRoutine());
        }
    }

    private IEnumerator PopRoutine(float amount)
    {
        root.localRotation = Quaternion.identity;
        float t = 0f;
        while (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / 0.3f);
            float rest = (1f - t) * (1f - t);
            root.localScale = Vector3.one * (1f + amount * rest);
            root.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 20f) * 8f * rest);
            yield return null;
        }
    }

    private IEnumerator VanishRoutine()
    {
        float t = 0f;
        while (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / 0.25f);
            group.alpha = 1f - t;
            root.localScale = Vector3.one * (1f - 0.4f * t);
            yield return null;
        }

        root.localRotation = Quaternion.identity;
    }

    /// <summary>Texto "+N" na cor do multiplicador.</summary>
    public void ShowGain(Vector3 worldPosition, int amount, int multiplier)
    {
        ShowText(worldPosition, $"+{amount}", LevelColors[Mathf.Min(multiplier - 1, LevelColors.Length - 1)]);
    }

    /// <summary>Texto que sobe a partir de um ponto do mundo.</summary>
    public void ShowText(Vector3 worldPosition, string content, Color color)
    {
        if (!isActiveAndEnabled) return;

        GameObject go = new GameObject("Ganho");
        go.transform.position = worldPosition + Vector3.up * 1.2f;

        TextMeshPro text = go.AddComponent<TextMeshPro>();
        text.font = worldFont;
        text.fontSize = 7f;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.text = content;
        text.color = color;
        text.sortingLayerID = SortingLayer.NameToID("Player");
        text.sortingOrder = 10;

        StartCoroutine(GainRoutine(text));
    }

    private static IEnumerator GainRoutine(TextMeshPro text)
    {
        Vector3 start = text.transform.position;
        float runSpeed = CameraFollowTarget.Instance != null ? Mathf.Max(0f, CameraFollowTarget.Instance.ScrollSpeed) : 0f;
        float t = 0f;

        while (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / 0.7f);

            // Acompanha parte da corrida para dar tempo de ler
            text.transform.position = start + new Vector3(runSpeed * 0.7f * t * 0.7f, 2f * (1f - (1f - t) * (1f - t)), 0f);
            Color color = text.color;
            color.a = 1f - Mathf.InverseLerp(0.6f, 1f, t);
            text.color = color;
            yield return null;
        }

        Destroy(text.gameObject);
    }
}
