using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Monta as paginas de upgrades e do Arsenal dentro da janela da loja que ja existe na cena, reaproveitando o estilo dos botoes.
/// Criado em tempo de jogo pelo GameManager.
/// </summary>
public class ShopUI : MonoBehaviour
{
    private static readonly Vector2 WindowSize = new Vector2(1500f, 760f);
    private static readonly Vector2 CardSize = new Vector2(690f, 150f);
    private static readonly Vector2 WideCardSize = new Vector2(1396f, 150f);
    private static readonly Color TextColor = new Color(0.1f, 0.1f, 0.14f);
    private static readonly Color DimColor = new Color(0.35f, 0.35f, 0.4f);
    private static readonly Color DeniedColor = new Color(0.8f, 0.12f, 0.15f);
    private static readonly Color MaxColor = new Color(0.1f, 0.45f, 0.2f);
    private static readonly Color LockedColor = new Color(0.12f, 0.12f, 0.16f, 0.75f);
    private static readonly Color PipOn = new Color(0.95f, 0.7f, 0.1f);
    private static readonly Color PipOff = new Color(0.2f, 0.2f, 0.26f, 0.45f);
    private const float CardGap = 16f;
    private const float PriceWidth = 190f;

    private class Card
    {
        public UpgradeType type;
        public RectTransform root;
        public Image icon;
        public TextMeshProUGUI description;
        public TextMeshProUGUI stats; // so nos cartoes do Arsenal
        public TextMeshProUGUI price;
        public GameObject coinIcon;
        public readonly List<Image> pips = new List<Image>();
        public Coroutine shake;
    }

    private readonly List<Card> cards = new List<Card>();
    private TMP_FontAsset font;
    private Material fontMaterial;
    private Sprite coinSprite;
    private TextMeshProUGUI balance;
    private TextMeshProUGUI title;
    private TextMeshProUGUI tabLabel;
    private RectTransform upgradesPage;
    private RectTransform arsenalPage;
    private bool showingArsenal;
    private System.Action onPurchase;

    /// <param name="window">Janela da loja.</param>
    /// <param name="buttonTemplate">Botao existente usado como modelo visual.</param>
    /// <param name="textTemplate">Texto existente usado como modelo de fonte.</param>
    /// <param name="onPurchase">Chamado depois de cada compra.</param>
    public static ShopUI Create(RectTransform window, GameObject buttonTemplate, TextMeshProUGUI textTemplate,
        Sprite coin, Sprite attackIcon, System.Action onPurchase)
    {
        ShopUI shop = window.gameObject.AddComponent<ShopUI>();
        shop.font = textTemplate.font;
        shop.fontMaterial = textTemplate.fontSharedMaterial;
        shop.coinSprite = coin;
        shop.onPurchase = onPurchase;
        shop.Build(window, buttonTemplate, attackIcon);
        shop.Refresh();
        return shop;
    }

    private void OnEnable()
    {
        FitToScreen();
        Refresh();
    }

    // Em telas muito largas a altura da UI diminui: encolhe a janela para caber com o titulo
    private void FitToScreen()
    {
        RectTransform parent = transform.parent as RectTransform;
        if (parent == null || parent.rect.height <= 0f) return;

        float needed = WindowSize.y + 130f;
        transform.localScale = Vector3.one * Mathf.Min(1f, parent.rect.height / needed);
    }

    private void Build(RectTransform window, GameObject buttonTemplate, Sprite attackIcon)
    {
        window.sizeDelta = WindowSize;

        PowerUpSettings powers = PowerUpManager.Instance != null ? PowerUpManager.Instance.Settings : null;
        Sprite heart = HealthBarUI.Instance != null ? HealthBarUI.Instance.HeartSprite : null;

        upgradesPage = CreatePage("Pagina_Upgrades", window);
        arsenalPage = CreatePage("Pagina_Arsenal", window);

        AddCard(upgradesPage, buttonTemplate, 0, UpgradeType.Health, "VIDA", heart, Color.white);
        AddCard(upgradesPage, buttonTemplate, 1, UpgradeType.Damage, "DANO", attackIcon, TextColor); // o icone e branco e sumiria no botao claro
        AddCard(upgradesPage, buttonTemplate, 2, UpgradeType.Magnet, "ÍMÃ", PowerUpArt.GetIcon(PowerUpType.Magnet, powers), Color.white);
        AddCard(upgradesPage, buttonTemplate, 3, UpgradeType.Shield, "ESCUDO", PowerUpArt.GetIcon(PowerUpType.Shield, powers), Color.white);
        AddCard(upgradesPage, buttonTemplate, 4, UpgradeType.Fury, "FÚRIA", PowerUpArt.GetIcon(PowerUpType.Fury, powers), Color.white);
        AddCard(upgradesPage, buttonTemplate, 5, UpgradeType.Combo, "COMBO", null, Color.white);

        AddCard(arsenalPage, buttonTemplate, 0, UpgradeType.Disguise, "DISFARCE", PowerUpArt.GetIcon(PowerUpType.Disguise, powers), Color.white,
            "Engane todos e despiste o guarda. Atacar revela!");
        AddCard(arsenalPage, buttonTemplate, 1, UpgradeType.IronBall, "BOLA DE FERRO", PowerUpArt.GetIcon(PowerUpType.IronBall, powers), Color.white,
            "Destrói tudo. Cada pouso solta onda de choque");
        AddCard(arsenalPage, buttonTemplate, 2, UpgradeType.Cart, "CARRINHO DA LAVANDERIA", PowerUpArt.GetIcon(PowerUpType.Cart, powers), Color.white,
            "Mais veloz, atropela inimigos e aguenta uma batida");

        title = window.Find("Titulo") != null ? window.Find("Titulo").GetComponentInChildren<TextMeshProUGUI>(true) : null;
        AddTabButton(window, buttonTemplate);
        ShowPage(false);

        // Saldo, ao lado do botao Voltar
        if (coinSprite != null)
        {
            RectTransform icon = CreateRect("Saldo_Icone", window, new Vector2(0f, 0f), new Vector2(56f, 70f), new Vector2(60f, 95f));
            AddImage(icon, coinSprite, Color.white);
        }

        balance = AddText("Saldo", window, new Vector2(0f, 0f), new Vector2(320f, 60f), new Vector2(130f, 95f), 36f, TextAlignmentOptions.Left);
        balance.color = Color.white;
    }

    private static RectTransform CreatePage(string pageName, RectTransform window)
    {
        RectTransform page = CreateRect(pageName, window, Vector2.zero, Vector2.zero, Vector2.zero);
        page.anchorMax = Vector2.one;
        page.offsetMin = page.offsetMax = Vector2.zero;
        return page;
    }

    private static Button CloneButton(GameObject template, RectTransform parent, string buttonName, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = Instantiate(template, parent);
        go.name = buttonName;
        go.SetActive(true);

        // Remove o conteudo e os eventos herdados do botao modelo
        foreach (Transform child in go.transform) Destroy(child.gameObject);

        Button button = go.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(onClick);
        return button;
    }

    // Troca entre as duas paginas, ao lado do botao Voltar
    private void AddTabButton(RectTransform window, GameObject template)
    {
        Button button = CloneButton(template, window, "Btn_Arsenal", () =>
        {
            UISounds.PlayClick();
            ShowPage(!showingArsenal);
        });

        RectTransform rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
        rect.sizeDelta = new Vector2(440f, 110f);
        rect.anchoredPosition = new Vector2(-50f, 40f);

        tabLabel = AddText("Texto", rect, new Vector2(0.5f, 0.5f), new Vector2(400f, 70f), new Vector2(0f, 4f), 24f, TextAlignmentOptions.Center);
    }

    private void ShowPage(bool arsenal)
    {
        showingArsenal = arsenal;
        upgradesPage.gameObject.SetActive(!arsenal);
        arsenalPage.gameObject.SetActive(arsenal);
        if (title != null) title.text = arsenal ? "ARSENAL" : "LOJA";
        RefreshTab();
    }

    // Avisa quando ja da para desbloquear algo do Arsenal
    private void RefreshTab()
    {
        if (tabLabel == null || UpgradeManager.Instance == null || ScoreManager.Instance == null) return;

        bool available = false;
        foreach (Card card in cards)
        {
            if (!UpgradeManager.Instance.IsUnlocked(card.type) && UpgradeManager.Instance.GetCost(card.type) <= ScoreManager.Instance.TotalSavedCoins) available = true;
        }

        tabLabel.text = showingArsenal ? "UPGRADES" : available ? "ARSENAL !" : "ARSENAL";
        tabLabel.color = !showingArsenal && available ? MaxColor : TextColor;
    }

    private void AddCard(RectTransform page, GameObject template, int index, UpgradeType type, string title, Sprite iconSprite, Color iconColor,
        string effect = null)
    {
        // Com descricao do efeito (Arsenal), o cartao ocupa a linha inteira
        bool wide = effect != null;
        Vector2 size = wide ? WideCardSize : CardSize;

        Button button = CloneButton(template, page, "Upgrade_" + type, () => Buy(type));
        Card card = new Card { type = type, root = (RectTransform)button.transform };
        int column = wide ? 0 : index % 2;
        int row = wide ? index : index / 2;
        card.root.anchorMin = card.root.anchorMax = new Vector2(0.5f, 1f);
        card.root.pivot = new Vector2(0.5f, 0.5f);
        card.root.sizeDelta = size;
        card.root.anchoredPosition = new Vector2(
            wide ? 0f : (column == 0 ? -0.5f : 0.5f) * (CardSize.x + CardGap),
            -70f - CardSize.y * 0.5f - row * (CardSize.y + CardGap));

        Vector2 left = new Vector2(0f, 0.5f);
        if (iconSprite != null)
        {
            card.icon = AddImage(CreateRect("Icone", card.root, left, new Vector2(84f, 84f), new Vector2(32f, 0f)), iconSprite, iconColor);
        }
        else
        {
            TextMeshProUGUI iconText = AddText("Icone", card.root, left, new Vector2(96f, 84f), new Vector2(26f, 4f), 40f, TextAlignmentOptions.Center);
            iconText.text = "x5";
            iconText.color = new Color(0.75f, 0.3f, 0.85f);
        }

        float textWidth = size.x - 136f - PriceWidth - (wide ? 70f : 30f);
        AddText("Nome", card.root, left, new Vector2(textWidth, 44f), new Vector2(136f, 42f), 30f, TextAlignmentOptions.Left).text = title;
        card.description = AddText("Efeito", card.root, left, new Vector2(textWidth, 36f), new Vector2(136f, 0f), 20f, TextAlignmentOptions.Left);
        card.description.color = DimColor;
        if (wide) card.description.text = effect;

        int levels = UpgradeManager.Instance.GetMaxLevel(type);
        for (int i = 0; i < levels; i++)
        {
            RectTransform pip = CreateRect("Nivel_" + i, card.root, left, new Vector2(22f, 14f), new Vector2(136f + i * 28f, -40f));
            card.pips.Add(AddImage(pip, null, PipOff));
        }

        if (wide)
        {
            card.stats = AddText("Nivel_Texto", card.root, left, new Vector2(500f, 30f), new Vector2(136f + levels * 28f + 14f, -40f), 20f, TextAlignmentOptions.Left);
            card.stats.color = DimColor;
        }

        Vector2 right = new Vector2(1f, 0.5f);
        card.price = AddText("Preco", card.root, right, new Vector2(PriceWidth - 50f, 50f), new Vector2(-28f, 4f), 32f, TextAlignmentOptions.Right);
        if (coinSprite != null)
        {
            RectTransform coin = CreateRect("Moeda", card.root, right, new Vector2(36f, 46f), new Vector2(-28f - (PriceWidth - 50f) - 8f, 4f));
            AddImage(coin, coinSprite, Color.white);
            card.coinIcon = coin.gameObject;
        }

        cards.Add(card);
    }

    private void Buy(UpgradeType type)
    {
        Card card = cards.Find(c => c.type == type);
        if (UpgradeManager.Instance.IsMaxed(type)) return;

        bool wasLocked = !UpgradeManager.Instance.IsUnlocked(type);
        if (UpgradeManager.Instance.TryBuy(type))
        {
            if (wasLocked) CelebrateUnlock(card);
            GameFeel.Instance.Pulse(card.root, 0.08f, 0.2f);
            GameFeel.Instance.Pulse(balance.transform, 0.25f, 0.25f);
            onPurchase?.Invoke();
            Refresh();
        }
        else
        {
            UISounds.PlayDenied();
            if (card.shake != null) StopCoroutine(card.shake);
            card.shake = StartCoroutine(DeniedRoutine(card));
        }
    }

    private static void CelebrateUnlock(Card card)
    {
        if (card.icon != null) GameFeel.Instance.Pulse(card.icon.transform, 0.5f, 0.45f);

        switch (card.type)
        {
            case UpgradeType.Disguise: PowerUpSpawner.Feature(PowerUpType.Disguise); break;
            case UpgradeType.IronBall: PowerUpSpawner.Feature(PowerUpType.IronBall); break;
            case UpgradeType.Cart: PowerUpSpawner.Feature(PowerUpType.Cart); break;
        }
    }

    public void Refresh()
    {
        if (UpgradeManager.Instance == null || ScoreManager.Instance == null) return;

        int coins = ScoreManager.Instance.TotalSavedCoins;
        if (balance != null) balance.text = $"x {coins}";

        foreach (Card card in cards)
        {
            int level = UpgradeManager.Instance.GetLevel(card.type);
            bool maxed = UpgradeManager.Instance.IsMaxed(card.type);

            bool locked = !UpgradeManager.Instance.IsUnlocked(card.type);

            for (int i = 0; i < card.pips.Count; i++) card.pips[i].color = i < level ? PipOn : PipOff;

            string current = Describe(card.type, level);
            // "1 > 2 golpes" em vez de repetir a unidade
            string from = card.type == UpgradeType.Shield ? level.ToString() : current;
            string change = maxed ? current : $"{from} > {Describe(card.type, level + 1)}";

            if (card.stats != null)
            {
                card.stats.text = locked ? "BLOQUEADO" : change;
                if (card.icon != null) card.icon.color = locked ? LockedColor : Color.white;
            }
            else
            {
                card.description.text = change;
            }

            if (card.coinIcon != null) card.coinIcon.SetActive(!maxed);
            int cost = UpgradeManager.Instance.GetCost(card.type);
            card.price.text = maxed ? "MÁX" : cost.ToString();
            card.price.color = maxed ? MaxColor : coins >= cost ? TextColor : DeniedColor;
        }

        RefreshTab();
    }

    private static string Describe(UpgradeType type, int level)
    {
        float value = UpgradeManager.Instance.GetValue(type, level);
        switch (type)
        {
            case UpgradeType.Magnet:
            case UpgradeType.Fury:
            case UpgradeType.Combo:
            case UpgradeType.Disguise:
            case UpgradeType.IronBall:
            case UpgradeType.Cart:
                return $"{value:0.##}s";
            case UpgradeType.Shield:
                return $"{value:0} golpe{(value > 1f ? "s" : "")}";
            default:
                return $"{value:0}";
        }
    }

    private IEnumerator DeniedRoutine(Card card)
    {
        RectTransform rect = card.price.rectTransform;
        Vector2 home = new Vector2(-28f, 4f);
        float t = 0f;
        while (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / 0.3f);
            rect.anchoredPosition = home + new Vector2(Mathf.Sin(t * 30f) * 10f * (1f - t), 0f);
            yield return null;
        }

        rect.anchoredPosition = home;
    }

    #region CRIACAO DE ELEMENTOS

    private static RectTransform CreateRect(string rectName, RectTransform parent, Vector2 anchor, Vector2 size, Vector2 position)
    {
        GameObject go = new GameObject(rectName, typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(anchor.x, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    private static Image AddImage(RectTransform rect, Sprite sprite, Color color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.preserveAspect = sprite != null;
        image.raycastTarget = false;
        return image;
    }

    private TextMeshProUGUI AddText(string textName, RectTransform parent, Vector2 anchor, Vector2 size, Vector2 position,
        float fontSize, TextAlignmentOptions alignment)
    {
        RectTransform rect = CreateRect(textName, parent, anchor, size, position);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.fontSharedMaterial = fontMaterial;
        text.enableAutoSizing = true;
        text.fontSizeMin = 12f;
        text.fontSizeMax = fontSize;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.color = TextColor;
        text.raycastTarget = false;
        return text;
    }

    #endregion
}
