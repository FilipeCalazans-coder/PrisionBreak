using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Aviso grande no topo da HUD (marcos de distancia e recorde). Criado em tempo de jogo pelo ScoreManager.
/// </summary>
public class BannerUI : MonoBehaviour
{
    private const float EnterTime = 0.25f;
    private const float HoldTime = 1.1f;
    private const float ExitTime = 0.3f;

    private TextMeshProUGUI label;
    private CanvasGroup group;
    private Coroutine routine;

    public static BannerUI Create(RectTransform hud, TextMeshProUGUI style)
    {
        GameObject go = new GameObject("Aviso", typeof(RectTransform), typeof(CanvasGroup));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(hud, false);
        rect.SetAsFirstSibling(); // atras do menu de pausa
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -230f);
        rect.sizeDelta = new Vector2(1100f, 110f);

        BannerUI banner = go.AddComponent<BannerUI>();
        banner.group = go.GetComponent<CanvasGroup>();
        banner.group.alpha = 0f;
        banner.group.blocksRaycasts = false;
        banner.group.interactable = false;

        banner.label = go.AddComponent<TextMeshProUGUI>();
        banner.label.font = style.font;
        banner.label.fontSharedMaterial = style.fontSharedMaterial;
        banner.label.enableAutoSizing = true;
        banner.label.fontSizeMin = 24f;
        banner.label.fontSizeMax = 64f;
        banner.label.alignment = TextAlignmentOptions.Center;
        banner.label.textWrappingMode = TextWrappingModes.NoWrap;
        banner.label.raycastTarget = false;
        return banner;
    }

    public void Show(string text, Color color, float scale)
    {
        if (!isActiveAndEnabled) return;

        label.text = text;
        label.color = color;

        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(ShowRoutine(scale));
    }

    private IEnumerator ShowRoutine(float scale)
    {
        // Entra grande e assenta no tamanho final
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / EnterTime);
            float rest = (1f - t) * (1f - t);
            group.alpha = t;
            transform.localScale = Vector3.one * (scale * (1f + 0.8f * rest));
            yield return null;
        }

        for (float t = 0f; t < HoldTime; t += Time.deltaTime)
        {
            transform.localScale = Vector3.one * (scale * (1f + Mathf.Sin(t * 10f) * 0.02f));
            yield return null;
        }

        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / ExitTime);
            group.alpha = 1f - t;
            transform.localScale = Vector3.one * (scale * (1f + 0.3f * t));
            yield return null;
        }

        routine = null;
    }
}
