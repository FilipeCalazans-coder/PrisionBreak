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
    private class ItemCard
    {
        public ItemType type;
        public RectTransform root;
        public Image icon;
        public TextMeshProUGUI stock;
        public TextMeshProUGUI price;
        public GameObject coinIcon;
        public Coroutine shake;
    }

    private static readonly Color TabOff = new Color(0.62f, 0.62f, 0.66f);

    private readonly List<ItemCard> itemCards = new List<ItemCard>();
    private readonly List<RectTransform> pages = new List<RectTransform>();
    private readonly List<Image> tabs = new List<Image>();
    private TextMeshProUGUI arsenalTabLabel;
    private RectTransform upgradesPage;
    private RectTransform arsenalPage;
    private CosmeticsPage cosmeticsPage;
    private int currentPage;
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
        RectTransform arsenalList = CreateScroll(arsenalPage, 6);

        AddCard(upgradesPage, buttonTemplate, 0, UpgradeType.Health, "VIDA", heart, Color.white);
        AddCard(upgradesPage, buttonTemplate, 1, UpgradeType.Damage, "DANO", attackIcon, TextColor); // o icone e branco e sumiria no botao claro
        AddCard(upgradesPage, buttonTemplate, 2, UpgradeType.Magnet, "ÍMÃ", PowerUpArt.GetIcon(PowerUpType.Magnet, powers), Color.white);
        AddCard(upgradesPage, buttonTemplate, 3, UpgradeType.Shield, "ESCUDO", PowerUpArt.GetIcon(PowerUpType.Shield, powers), Color.white);
        AddCard(upgradesPage, buttonTemplate, 4, UpgradeType.Fury, "FÚRIA", PowerUpArt.GetIcon(PowerUpType.Fury, powers), Color.white);
        AddCard(upgradesPage, buttonTemplate, 5, UpgradeType.Combo, "COMBO", null, Color.white);

        AddCard(arsenalList, buttonTemplate, 0, UpgradeType.Disguise, "DISFARCE", PowerUpArt.GetIcon(PowerUpType.Disguise, powers), Color.white,
            "Engane todos e despiste o guarda. Atacar revela!");
        AddCard(arsenalList, buttonTemplate, 2, UpgradeType.IronBall, "BOLA DE FERRO", PowerUpArt.GetIcon(PowerUpType.IronBall, powers), Color.white,
            "Destrói tudo. Cada pouso solta onda de choque");
        AddCard(arsenalList, buttonTemplate, 4, UpgradeType.Cart, "CARRINHO DA LAVANDERIA", PowerUpArt.GetIcon(PowerUpType.Cart, powers), Color.white,
            "Mais veloz, atropela inimigos e aguenta uma batida");
        AddCard(arsenalList, buttonTemplate, 1, UpgradeType.Smoke, "FUMAÇA", PowerUpArt.GetIcon(PowerUpType.Smoke, powers), Color.white,
            "Guarde e use no botão: o guarda perde você de vista");
        AddCard(arsenalList, buttonTemplate, 3, UpgradeType.Clock, "RELÓGIO PARADO", PowerUpArt.GetIcon(PowerUpType.Clock, powers), Color.white,
            "Inimigos, guarda e combo param. Você não!");
        AddCard(arsenalList, buttonTemplate, 5, UpgradeType.Riot, "MOTIM", PowerUpArt.GetIcon(PowerUpType.Riot, powers), Color.white,
            "Detentos abrem caminho e tomam golpes por você");

        RectTransform itemsPage = CreatePage("Pagina_Itens", window);
        RectTransform itemsList = CreateScroll(itemsPage, 4);
        AddItemCard(itemsList, buttonTemplate, 0, ItemType.ShieldStart);
        AddItemCard(itemsList, buttonTemplate, 1, ItemType.FuryStart);
        AddItemCard(itemsList, buttonTemplate, 2, ItemType.DoubleCoins);
        AddItemCard(itemsList, buttonTemplate, 3, ItemType.Revive);

        RectTransform looksPage = CreatePage("Pagina_Visuais", window);
        cosmeticsPage = CosmeticsPage.Create(this, looksPage, buttonTemplate, coinSprite, () =>
        {
            onPurchase?.Invoke();
            Refresh();
        });

        pages.AddRange(new[] { upgradesPage, arsenalPage, itemsPage, looksPage });
        AddTabs(window.Find("Titulo") as RectTransform);
        ShowPage(0);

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

    // Lista rolavel (arrastando ou com a roda do mouse). Um pedaco do proximo cartao aparece para indicar que ha mais
    internal static RectTransform CreateScroll(RectTransform page, int rows)
    {
        RectTransform viewport = CreateRect("Lista", page, Vector2.zero, Vector2.zero, Vector2.zero);
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(40f, 168f);
        viewport.offsetMax = new Vector2(-40f, -62f);
        viewport.gameObject.AddComponent<RectMask2D>();

        // Superficie invisivel para arrastar tambem entre os cartoes
        Image surface = viewport.gameObject.AddComponent<Image>();
        surface.color = Color.clear;

        RectTransform content = CreateRect("Conteudo", viewport, Vector2.zero, Vector2.zero, Vector2.zero);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = new Vector2(0f, rows * (CardSize.y + CardGap) + 16f);
        content.anchoredPosition = Vector2.zero;

        ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;
        return content;
    }

    internal static Button CloneButton(GameObject template, RectTransform parent, string buttonName, UnityEngine.Events.UnityAction onClick)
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

    // O titulo da janela vira tres abas
    private void AddTabs(RectTransform title)
    {
        if (title == null) return;

        string[] names = { "UPGRADES", "ARSENAL", "ITENS", "VISUAIS" };
        for (int i = 0; i < names.Length; i++)
        {
            int page = i;
            RectTransform tab = (RectTransform)Instantiate(title.gameObject, title.parent).transform;
            tab.name = "Aba_" + names[i];
            tab.sizeDelta = new Vector2(346f, 92f);
            tab.anchoredPosition = new Vector2((i - 1.5f) * 358f, 0f);

            TextMeshProUGUI label = tab.GetComponentInChildren<TextMeshProUGUI>(true);
            label.text = names[i];
            label.fontSizeMax = 28f;
            label.rectTransform.offsetMin = new Vector2(16f, 0f);
            label.rectTransform.offsetMax = new Vector2(-16f, 0f);
            if (i == 1) arsenalTabLabel = label;

            Image image = tab.GetComponent<Image>();
            image.raycastTarget = true;
            tabs.Add(image);

            Button button = tab.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() =>
            {
                UISounds.PlayClick();
                ShowPage(page);
            });
        }

        title.gameObject.SetActive(false);
    }

    private void ShowPage(int page)
    {
        currentPage = page;
        for (int i = 0; i < pages.Count; i++) pages[i].gameObject.SetActive(i == page);
        for (int i = 0; i < tabs.Count; i++) tabs[i].color = i == page ? Color.white : TabOff;
        RefreshTab();
    }

    private void AddItemCard(RectTransform page, GameObject template, int row, ItemType type)
    {
        Button button = CloneButton(template, page, "Item_" + type, () => BuyItem(type));
        ItemCard card = new ItemCard { type = type, root = (RectTransform)button.transform };
        card.root.anchorMin = card.root.anchorMax = new Vector2(0.5f, 1f);
        card.root.pivot = new Vector2(0.5f, 0.5f);
        card.root.sizeDelta = WideCardSize;
        card.root.anchoredPosition = new Vector2(0f, -8f - CardSize.y * 0.5f - row * (CardSize.y + CardGap));

        Vector2 left = new Vector2(0f, 0.5f);
        Vector2 right = new Vector2(1f, 0.5f);
        float textWidth = WideCardSize.x - 136f - PriceWidth - 70f;

        card.icon = AddImage(CreateRect("Icone", card.root, left, new Vector2(84f, 84f), new Vector2(32f, 0f)), ItemArt.GetIcon(type), Color.white);
        AddText("Nome", card.root, left, new Vector2(textWidth, 44f), new Vector2(136f, 42f), 30f, TextAlignmentOptions.Left).text = ItemArt.GetName(type);

        TextMeshProUGUI description = AddText("Efeito", card.root, left, new Vector2(textWidth, 36f), new Vector2(136f, 0f), 20f, TextAlignmentOptions.Left);
        description.text = ItemArt.GetDescription(type);
        description.color = DimColor;

        card.stock = AddText("Estoque", card.root, left, new Vector2(500f, 30f), new Vector2(136f, -40f), 20f, TextAlignmentOptions.Left);
        card.price = AddText("Preco", card.root, right, new Vector2(PriceWidth - 50f, 50f), new Vector2(-28f, 4f), 32f, TextAlignmentOptions.Right);
        if (coinSprite != null)
        {
            RectTransform coin = CreateRect("Moeda", card.root, right, new Vector2(36f, 46f), new Vector2(-28f - (PriceWidth - 50f) - 8f, 4f));
            AddImage(coin, coinSprite, Color.white);
            card.coinIcon = coin.gameObject;
        }

        itemCards.Add(card);
    }

    private void BuyItem(ItemType type)
    {
        ItemCard card = itemCards.Find(c => c.type == type);
        if (ItemManager.Instance == null || ItemManager.Instance.IsFull(type)) return;

        if (ItemManager.Instance.TryBuy(type))
        {
            GameFeel.Instance.Pulse(card.icon.transform, 0.3f, 0.25f);
            GameFeel.Instance.Pulse(balance.transform, 0.25f, 0.25f);
            onPurchase?.Invoke();
            Refresh();
        }
        else
        {
            UISounds.PlayDenied();
            if (card.shake != null) StopCoroutine(card.shake);
            card.shake = StartCoroutine(DeniedRoutine(card.price.rectTransform));
        }
    }

    private void RefreshItems(int coins)
    {
        if (ItemManager.Instance == null) return;

        foreach (ItemCard card in itemCards)
        {
            bool full = ItemManager.Instance.IsFull(card.type);
            int stock = ItemManager.Instance.GetStock(card.type);
            int cost = ItemManager.Instance.GetCost(card.type);

            card.stock.text = $"Você tem: {stock}";
            card.stock.color = stock > 0 ? MaxColor : DimColor;
            card.price.text = full ? "MÁX" : cost.ToString();
            card.price.color = full ? MaxColor : coins >= cost ? TextColor : DeniedColor;
            if (card.coinIcon != null) card.coinIcon.SetActive(!full);
        }
    }

    // Avisa quando ja da para desbloquear algo do Arsenal
    private void RefreshTab()
    {
        if (arsenalTabLabel == null || UpgradeManager.Instance == null || ScoreManager.Instance == null) return;

        bool available = false;
        foreach (Card card in cards)
        {
            if (!UpgradeManager.Instance.IsUnlocked(card.type) && UpgradeManager.Instance.GetCost(card.type) <= ScoreManager.Instance.TotalSavedCoins) available = true;
        }

        bool alert = available && currentPage != 1;
        arsenalTabLabel.text = alert ? "ARSENAL !" : "ARSENAL";
        arsenalTabLabel.color = alert ? MaxColor : TextColor;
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
            (wide ? -8f : -70f) - CardSize.y * 0.5f - row * (CardSize.y + CardGap));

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
            card.shake = StartCoroutine(DeniedRoutine(card.price.rectTransform));
        }
    }

    private static void CelebrateUnlock(Card card)
    {
        if (card.icon != null) GameFeel.Instance.Pulse(card.icon.transform, 0.5f, 0.45f);

        foreach (PowerUpType power in System.Enum.GetValues(typeof(PowerUpType)))
        {
            if (PowerUpManager.GetUpgrade(power) == card.type) PowerUpSpawner.Feature(power);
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
            string from = card.type == UpgradeType.Shield || card.type == UpgradeType.Smoke ? level.ToString() : current;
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

        RefreshItems(coins);
        if (cosmeticsPage != null) cosmeticsPage.Refresh();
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
            case UpgradeType.Clock:
            case UpgradeType.Riot:
                return $"{value:0.##}s";
            case UpgradeType.Smoke:
                return $"{value:0} carga{(value > 1f ? "s" : "")}";
            case UpgradeType.Shield:
                return $"{value:0} golpe{(value > 1f ? "s" : "")}";
            default:
                return $"{value:0}";
        }
    }

    private IEnumerator DeniedRoutine(RectTransform rect)
    {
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

    internal static RectTransform CreateRect(string rectName, RectTransform parent, Vector2 anchor, Vector2 size, Vector2 position)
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

    internal static Image AddImage(RectTransform rect, Sprite sprite, Color color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.preserveAspect = sprite != null;
        image.raycastTarget = false;
        return image;
    }

    internal TextMeshProUGUI AddText(string textName, RectTransform parent, Vector2 anchor, Vector2 size, Vector2 position,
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
