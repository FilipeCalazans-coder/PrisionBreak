using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Botoes dos itens de partida, visiveis nos primeiros segundos da corrida. Criado pelo ScoreManager.
/// </summary>
public class RunItemsUI : MonoBehaviour
{
    private const float ButtonSize = 150f;
    private const float Spacing = 166f;
    private const float FirstY = 240f; // acima do botao de fumaca
    private const float FadeTime = 0.6f;

    private readonly List<RunItemButton> buttons = new List<RunItemButton>();
    private CanvasGroup group;
    private float remaining = -1f;

    public static RunItemsUI Create(RectTransform hud, TextMeshProUGUI style)
    {
        GameObject go = new GameObject("ItensDePartida", typeof(RectTransform), typeof(CanvasGroup));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(hud, false);
        rect.SetAsFirstSibling(); // atras do menu de pausa
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(-60f, FirstY);
        rect.sizeDelta = new Vector2(ButtonSize, Spacing * 3f);

        RunItemsUI ui = go.AddComponent<RunItemsUI>();
        ui.group = go.GetComponent<CanvasGroup>();

        foreach (ItemType type in new[] { ItemType.FuryStart, ItemType.ShieldStart, ItemType.DoubleCoins })
        {
            ui.buttons.Add(RunItemButton.Create(rect, type, style, new Vector2(ButtonSize, ButtonSize)));
        }

        return ui;
    }

    private void Update()
    {
        if (ItemManager.Instance == null) return;
        if (GameManager.Instance != null && (!GameManager.Instance.IsGameStarted || GameManager.Instance.IsGameOver)) return;

        if (remaining < 0f) remaining = ItemManager.Instance.Settings.startButtonsTime;
        remaining = Mathf.Max(0f, remaining - Time.deltaTime);

        group.alpha = Mathf.Clamp01(remaining / FadeTime);
        group.blocksRaycasts = remaining > 0f;

        // So aparecem os que ainda podem ser usados, sem buracos na coluna
        int visible = 0;
        foreach (RunItemButton button in buttons)
        {
            bool usable = remaining > 0f && ItemManager.Instance.CanUse(button.Type);
            if (button.gameObject.activeSelf != usable) button.gameObject.SetActive(usable);
            if (!usable) continue;

            ((RectTransform)button.transform).anchoredPosition = new Vector2(0f, visible * Spacing);
            button.Refresh();
            visible++;
        }

        if (remaining <= 0f) enabled = false;
    }
}

/// <summary>
/// Botao de um item de partida. Reage ao toque imediatamente.
/// </summary>
public class RunItemButton : MonoBehaviour, IPointerDownHandler
{
    private TextMeshProUGUI count;

    public ItemType Type { get; private set; }

    public static RunItemButton Create(RectTransform parent, ItemType type, TextMeshProUGUI style, Vector2 size)
    {
        RectTransform rect = CreateRect("Item_" + type, parent, size, Vector2.zero);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;

        RunItemButton button = rect.gameObject.AddComponent<RunItemButton>();
        button.Type = type;

        Image background = rect.gameObject.AddComponent<Image>();
        background.sprite = PowerUpArt.Ring;
        background.color = new Color(1f, 0.9f, 0.55f, 0.95f);

        Image icon = CreateRect("Icone", rect, size * 0.55f, new Vector2(0f, 8f)).gameObject.AddComponent<Image>();
        icon.sprite = ItemArt.GetIcon(type);
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        button.count = CreateRect("Quantidade", rect, new Vector2(110f, 40f), new Vector2(30f, -50f)).gameObject.AddComponent<TextMeshProUGUI>();
        button.count.font = style.font;
        button.count.fontSharedMaterial = style.fontSharedMaterial;
        button.count.fontSize = 26f;
        button.count.alignment = TextAlignmentOptions.Center;
        button.count.textWrappingMode = TextWrappingModes.NoWrap;
        button.count.raycastTarget = false;

        rect.gameObject.SetActive(false);
        return button;
    }

    private static RectTransform CreateRect(string rectName, RectTransform parent, Vector2 size, Vector2 position)
    {
        GameObject go = new GameObject(rectName, typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    public void Refresh()
    {
        int stock = ItemManager.Instance.GetStock(Type);
        count.text = "x" + stock;
        transform.localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 6f) * 0.03f);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (Time.timeScale > 0f && ItemManager.Instance != null) ItemManager.Instance.Use(Type);
    }
}

/// <summary>
/// Icones e nomes dos itens de partida.
/// </summary>
public static class ItemArt
{
    /// <summary>Moeda usada no item de moedas em dobro (definida pelo GameManager).</summary>
    public static Sprite Coin { get; set; }

    public static Sprite GetIcon(ItemType type)
    {
        PowerUpSettings powers = PowerUpManager.Instance != null ? PowerUpManager.Instance.Settings : null;
        switch (type)
        {
            case ItemType.FuryStart: return PowerUpArt.GetIcon(PowerUpType.Fury, powers);
            case ItemType.ShieldStart: return PowerUpArt.GetIcon(PowerUpType.Shield, powers);
            case ItemType.DoubleCoins: return Coin;
            default: return HealthBarUI.Instance != null ? HealthBarUI.Instance.HeartSprite : null;
        }
    }

    public static string GetName(ItemType type)
    {
        switch (type)
        {
            case ItemType.FuryStart: return "LARGADA FURIOSA";
            case ItemType.ShieldStart: return "ESCUDO INICIAL";
            case ItemType.DoubleCoins: return "MOEDAS EM DOBRO";
            default: return "REVIVER";
        }
    }

    public static string GetDescription(ItemType type)
    {
        switch (type)
        {
            case ItemType.FuryStart: return "Comece a corrida em fúria, atropelando tudo";
            case ItemType.ShieldStart: return "Comece a corrida protegido de golpes";
            case ItemType.DoubleCoins: return "Todas as moedas da corrida valem o dobro";
            default: return "Escape da captura, uma vez por corrida";
        }
    }
}

/// <summary>
/// Janela que oferece reviver antes do Game Over, com contagem regressiva. Copia o visual da pausa.
/// </summary>
public class RevivePrompt : MonoBehaviour
{
    private TextMeshProUGUI reviveLabel;
    private TextMeshProUGUI titleLabel;
    private RectTransform bar;
    private Action onRevive;
    private Action onGiveUp;
    private float duration;
    private float remaining;

    public static RevivePrompt Create(GameObject pausePanel)
    {
        if (pausePanel == null) return null;

        Transform source = pausePanel.transform.Find("Janela");
        if (source == null || source.Find("Continuar") == null || source.Find("Reiniciar") == null) return null;

        GameObject panel = Instantiate(pausePanel, pausePanel.transform.parent);
        panel.name = "RevivePanel";
        panel.SetActive(false);

        RevivePrompt prompt = panel.AddComponent<RevivePrompt>();
        Transform window = panel.transform.Find("Janela");
        Transform title = window.Find("Titulo");
        if (title != null)
        {
            prompt.titleLabel = title.GetComponentInChildren<TextMeshProUGUI>(true);
            ((RectTransform)title).sizeDelta = new Vector2(720f, 100f);
        }

        prompt.reviveLabel = prompt.BindButton(window, "Continuar", prompt.Accept);
        TextMeshProUGUI giveUp = prompt.BindButton(window, "Reiniciar", prompt.Decline);
        if (giveUp != null) giveUp.text = "DESISTIR";

        Transform menu = window.Find("Btn_Menu");
        if (menu != null) Destroy(menu.gameObject);

        // Barra da contagem regressiva, no lugar do terceiro botao
        RectTransform back = CreateBar("Tempo", window as RectTransform, new Color(0f, 0f, 0f, 0.45f));
        back.sizeDelta = new Vector2(560f, 26f);
        back.anchoredPosition = new Vector2(0f, -135f);
        prompt.bar = CreateBar("Restante", back, new Color(0.95f, 0.7f, 0.1f));
        prompt.bar.anchorMin = Vector2.zero;
        prompt.bar.anchorMax = Vector2.one;
        prompt.bar.offsetMin = prompt.bar.offsetMax = Vector2.zero;
        return prompt;
    }

    private static RectTransform CreateBar(string barName, RectTransform parent, Color color)
    {
        GameObject go = new GameObject(barName, typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        Image image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private TextMeshProUGUI BindButton(Transform window, string buttonName, UnityEngine.Events.UnityAction action)
    {
        Button button = window.Find(buttonName).GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(UISounds.PlayClick);
        button.onClick.AddListener(action);
        return button.GetComponentInChildren<TextMeshProUGUI>(true);
    }

    public void Open(int stock, float time, Action revive, Action giveUp)
    {
        onRevive = revive;
        onGiveUp = giveUp;
        duration = Mathf.Max(0.5f, time);
        remaining = duration;

        if (titleLabel != null) titleLabel.text = "ÚLTIMA CHANCE!";
        if (reviveLabel != null) reviveLabel.text = $"REVIVER (x{stock})";

        transform.SetAsLastSibling();
        gameObject.SetActive(true);
    }

    private void Update()
    {
        // O jogo esta congelado: a contagem usa o tempo real
        remaining -= Time.unscaledDeltaTime;
        bar.anchorMax = new Vector2(Mathf.Clamp01(remaining / duration), 1f);
        if (remaining <= 0f) Decline();
    }

    private void Accept()
    {
        if (!gameObject.activeSelf) return;

        gameObject.SetActive(false);
        onRevive?.Invoke();
    }

    private void Decline()
    {
        if (!gameObject.activeSelf) return;

        gameObject.SetActive(false);
        onGiveUp?.Invoke();
    }
}
