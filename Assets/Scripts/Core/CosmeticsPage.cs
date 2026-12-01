using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pagina VISUAIS da loja: provador a esquerda e lista de roupas, chapeus e rastros a direita.
/// Montada pelo ShopUI.
/// </summary>
public class CosmeticsPage : MonoBehaviour
{
    private const float RowHeight = 104f;
    private const float RowGap = 12f;
    private const float HeaderHeight = 54f;
    private const float PreviewScale = 7f; // pixels de tela por pixel do desenho

    private static readonly Color TextColor = new Color(0.1f, 0.1f, 0.14f);
    private static readonly Color UsedColor = new Color(0.1f, 0.45f, 0.2f);
    private static readonly Color DeniedColor = new Color(0.8f, 0.12f, 0.15f);
    private static readonly Color DimColor = new Color(0.35f, 0.35f, 0.4f);
    private static readonly Color LockedColor = new Color(0.12f, 0.12f, 0.16f, 0.75f);

    private class Card
    {
        public CosmeticItem item;
        public RectTransform root;
        public Image icon;
        public TextMeshProUGUI status;
        public GameObject coin;
    }

    private readonly List<Card> cards = new List<Card>();
    private readonly List<Image> previewTrail = new List<Image>();
    private ShopUI shop;
    private Sprite playerSprite;
    private Image previewBody;
    private Image previewHat;
    private System.Action onChange;

    public static CosmeticsPage Create(ShopUI shop, RectTransform page, GameObject buttonTemplate, Sprite coin, System.Action onChange)
    {
        CosmeticsPage ui = page.gameObject.AddComponent<CosmeticsPage>();
        ui.shop = shop;
        ui.onChange = onChange;

        PlayerController player = FindFirstObjectByType<PlayerController>();
        if (player != null) ui.playerSprite = player.GetComponent<SpriteRenderer>().sprite;

        ui.BuildPreview(page);
        ui.BuildList(page, buttonTemplate, coin);
        ui.Refresh();
        return ui;
    }

    private void BuildPreview(RectTransform page)
    {
        RectTransform box = ShopUI.CreateRect("Provador", page, Vector2.zero, Vector2.zero, Vector2.zero);
        box.anchorMax = new Vector2(0f, 1f);
        box.offsetMin = new Vector2(50f, 168f);
        box.offsetMax = new Vector2(440f, -70f);
        ShopUI.AddImage(box, null, new Color(0.1f, 0.11f, 0.2f, 0.85f));

        // Chao
        RectTransform floor = ShopUI.CreateRect("Chao", box, new Vector2(0.5f, 0f), new Vector2(390f, 10f), new Vector2(0f, 120f));
        ShopUI.AddImage(floor, null, new Color(0.75f, 0.75f, 0.85f));

        Vector2 center = new Vector2(0.5f, 0f);
        for (int i = 0; i < 6; i++)
        {
            RectTransform bit = ShopUI.CreateRect("Rastro_" + i, box, center, new Vector2(40f, 40f), new Vector2(-165f + (i % 3) * 42f, 165f + (i / 3) * 95f + (i % 2) * 26f));
            Image image = ShopUI.AddImage(bit, null, Color.white);
            image.preserveAspect = true;
            previewTrail.Add(image);
        }

        Vector2 size = playerSprite != null ? playerSprite.rect.size * PreviewScale : new Vector2(266f, 238f);
        RectTransform body = ShopUI.CreateRect("Personagem", box, center, size, new Vector2(20f, 242f));
        previewBody = ShopUI.AddImage(body, playerSprite, Color.white);
        previewBody.useSpriteMesh = true; // o retangulo inteiro pegaria pixels vizinhos da folha

        RectTransform hat = ShopUI.CreateRect("Chapeu", body, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        hat.pivot = new Vector2(0.5f, 0f);
        previewHat = ShopUI.AddImage(hat, null, Color.white);

        TextMeshProUGUI label = shop.AddText("Legenda", box, center, new Vector2(350f, 60f), new Vector2(0f, 60f), 22f, TextAlignmentOptions.Center);
        label.text = MissionManager.Instance != null ? MissionManager.Instance.RankName : "FUGITIVO";
        label.color = new Color(1f, 0.82f, 0.3f);
    }

    private void BuildList(RectTransform page, GameObject template, Sprite coin)
    {
        float height = 16f;
        foreach (CosmeticSlot slot in new[] { CosmeticSlot.Outfit, CosmeticSlot.Hat, CosmeticSlot.Trail })
        {
            height += HeaderHeight;
            foreach (CosmeticItem item in Cosmetics.Catalog)
            {
                if (item.slot == slot) height += RowHeight + RowGap;
            }
        }

        RectTransform list = ShopUI.CreateScroll(page, 1);
        list.sizeDelta = new Vector2(0f, height);
        ((RectTransform)list.parent).offsetMin = new Vector2(456f, 168f);

        float y = -8f;
        foreach (CosmeticSlot slot in new[] { CosmeticSlot.Outfit, CosmeticSlot.Hat, CosmeticSlot.Trail })
        {
            RectTransform header = shop.AddText("Titulo_" + slot, list, new Vector2(0.5f, 1f), new Vector2(960f, 40f), new Vector2(0f, y - HeaderHeight * 0.5f), 26f, TextAlignmentOptions.Left).rectTransform;
            TextMeshProUGUI headerText = header.GetComponent<TextMeshProUGUI>();
            headerText.text = slot == CosmeticSlot.Outfit ? "ROUPAS" : slot == CosmeticSlot.Hat ? "CHAPÉUS" : "RASTROS";
            headerText.color = Color.white;
            y -= HeaderHeight;

            foreach (CosmeticItem item in Cosmetics.Catalog)
            {
                if (item.slot != slot) continue;

                AddCard(list, template, coin, item, y - RowHeight * 0.5f);
                y -= RowHeight + RowGap;
            }
        }
    }

    private void AddCard(RectTransform list, GameObject template, Sprite coin, CosmeticItem item, float y)
    {
        Button button = ShopUI.CloneButton(template, list, "Visual_" + item.id, () => Select(item));
        Card card = new Card { item = item, root = (RectTransform)button.transform };
        card.root.anchorMin = card.root.anchorMax = new Vector2(0.5f, 1f);
        card.root.pivot = new Vector2(0.5f, 0.5f);
        card.root.sizeDelta = new Vector2(980f, RowHeight);
        card.root.anchoredPosition = new Vector2(0f, y);

        Vector2 left = new Vector2(0f, 0.5f);
        Vector2 right = new Vector2(1f, 0.5f);
        card.icon = ShopUI.AddImage(ShopUI.CreateRect("Icone", card.root, left, new Vector2(92f, 76f), new Vector2(28f, 2f)),
            item.slot == CosmeticSlot.Outfit ? playerSprite : Cosmetics.GetSprite(item), Color.white);
        card.icon.preserveAspect = true;
        card.icon.useSpriteMesh = item.slot == CosmeticSlot.Outfit;
        if (item.slot == CosmeticSlot.Outfit) card.icon.material = Cosmetics.GetMaterial(item, true);

        shop.AddText("Nome", card.root, left, new Vector2(450f, 44f), new Vector2(142f, 2f), 26f, TextAlignmentOptions.Left).text = item.name;
        card.status = shop.AddText("Estado", card.root, right, new Vector2(300f, 44f), new Vector2(-28f, 2f), 26f, TextAlignmentOptions.Right);

        if (coin != null)
        {
            RectTransform coinRect = ShopUI.CreateRect("Moeda", card.root, right, new Vector2(34f, 44f), new Vector2(-212f, 2f));
            ShopUI.AddImage(coinRect, coin, Color.white);
            card.coin = coinRect.gameObject;
        }

        cards.Add(card);
    }

    private void Select(CosmeticItem item)
    {
        Card card = cards.Find(c => c.item == item);

        if (Cosmetics.IsOwned(item))
        {
            UISounds.PlayClick();
            bool using_ = Cosmetics.GetEquipped(item.slot) == item;
            if (using_) Cosmetics.Unequip(item.slot);
            else Cosmetics.Equip(item);
        }
        else if (Cosmetics.TryBuy(item))
        {
            GameFeel.Instance.Pulse(card.icon.transform, 0.4f, 0.35f);
        }
        else
        {
            UISounds.PlayDenied();
            GameFeel.Instance.Pulse(card.status.transform, 0.15f, 0.2f);
            return;
        }

        GameFeel.Instance.Pulse(previewBody.transform, 0.12f, 0.25f);
        onChange?.Invoke();
    }

    public void Refresh()
    {
        if (ScoreManager.Instance == null) return;

        int coins = ScoreManager.Instance.TotalSavedCoins;
        foreach (Card card in cards) RefreshCard(card, coins);

        RefreshPreview();
    }

    private static void RefreshCard(Card card, int coins)
    {
        CosmeticItem item = card.item;
        bool owned = Cosmetics.IsOwned(item);
        bool rankLocked = Cosmetics.IsRankLocked(item);
        bool equipped = owned && Cosmetics.GetEquipped(item.slot) == item;

        if (card.coin != null) card.coin.SetActive(!owned && !rankLocked);

        if (equipped) SetStatus(card, "USANDO", UsedColor);
        else if (owned) SetStatus(card, "USAR", TextColor);
        else if (rankLocked) SetStatus(card, MissionManager.GetRankName(item.minRank), DimColor);
        else SetStatus(card, item.cost.ToString(), coins >= item.cost ? TextColor : DeniedColor);

        // Os bloqueados por patente aparecem em silhueta
        card.icon.color = rankLocked ? LockedColor : GetIconColor(item);
    }

    private static Color GetIconColor(CosmeticItem item)
    {
        if (item.slot != CosmeticSlot.Trail) return Color.white;
        return item.colors != null ? item.colors[0] : new Color(0.6f, 0.8f, 1f);
    }

    private static void SetStatus(Card card, string text, Color color)
    {
        card.status.text = text;
        card.status.color = color;
    }

    private void RefreshPreview()
    {
        previewBody.material = Cosmetics.GetMaterial(Cosmetics.GetEquipped(CosmeticSlot.Outfit), true);

        CosmeticItem hat = Cosmetics.GetEquipped(CosmeticSlot.Hat);
        Sprite hatSprite = hat != null ? Cosmetics.GetSprite(hat) : null;
        previewHat.enabled = hatSprite != null && PlayerHead.TryGet(playerSprite, out _, out _);
        if (previewHat.enabled)
        {
            PlayerHead.TryGet(playerSprite, out Vector2 head, out float angle);
            RectTransform rect = previewHat.rectTransform;
            previewHat.sprite = hatSprite;

            // O desenho pode ter outra resolucao: usa o tamanho em unidades do jogo
            float unit = playerSprite.pixelsPerUnit * PreviewScale;
            rect.sizeDelta = (Vector2)hatSprite.bounds.size * unit;
            rect.anchoredPosition = head * unit;
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        CosmeticItem trail = Cosmetics.GetEquipped(CosmeticSlot.Trail);
        Sprite trailSprite = trail != null ? Cosmetics.GetSprite(trail) : null;
        for (int i = 0; i < previewTrail.Count; i++)
        {
            previewTrail[i].enabled = trailSprite != null;
            previewTrail[i].sprite = trailSprite;
            if (trailSprite == null) continue;

            Color color = trail.colors != null ? trail.colors[i % trail.colors.Length] : Color.HSVToRGB(i / 6f, 0.75f, 1f);
            color.a = 0.4f + 0.6f * (i % 3) / 2f;
            previewTrail[i].color = color;
        }
    }
}
