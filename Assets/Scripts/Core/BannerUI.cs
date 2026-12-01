using System.Collections;
using System.Collections.Generic;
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
    private readonly Queue<(string text, Color color, float scale)> queue = new Queue<(string, Color, float)>();

    public static BannerUI Create(RectTransform hud, TextMeshProUGUI style, float y = -230f, float maxFontSize = 64f)
    {
        GameObject go = new GameObject("Aviso", typeof(RectTransform), typeof(CanvasGroup));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(hud, false);
        rect.SetAsFirstSibling(); // atras do menu de pausa
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(1100f, 110f);

        BannerUI banner = go.AddComponent<BannerUI>();
        banner.group = go.GetComponent<CanvasGroup>();
        banner.group.alpha = 0f;
        banner.group.blocksRaycasts = false;
        banner.group.interactable = false;

        banner.label = go.AddComponent<TextMeshProUGUI>();
        banner.label.font = style.font;
        banner.label.fontSharedMaterial = style.fontSharedMaterial;
        banner.label.fontSize = maxFontSize;
        banner.label.enableAutoSizing = true;
        banner.label.fontSizeMin = 20f;
        banner.label.fontSizeMax = maxFontSize;
        banner.label.alignment = TextAlignmentOptions.Center;
        banner.label.textWrappingMode = TextWrappingModes.NoWrap;
        banner.label.raycastTarget = false;
        return banner;
    }

    /// <summary>Mostra depois dos avisos que ja estao na fila.</summary>
    public void Enqueue(string text, Color color, float scale)
    {
        if (routine == null) Show(text, color, scale);
        else queue.Enqueue((text, color, scale));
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
        if (queue.Count > 0)
        {
            var next = queue.Dequeue();
            Show(next.text, next.color, next.scale);
        }
    }

    private void OnDisable()
    {
        // A HUD some no Game Over e interrompe a animacao
        routine = null;
        queue.Clear();
        if (group != null) group.alpha = 0f;
    }
}
