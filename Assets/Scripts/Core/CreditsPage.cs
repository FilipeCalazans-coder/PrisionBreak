using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Aba CREDITOS do menu inicial: lista rolavel com os autores dos recursos usados. Montada pelo MissionsUI.
/// </summary>
public static class CreditsPage
{
    private const string Title = "#FFD14D";
    private const string Source = "#26263A";

    private static readonly string Text =
        Section("JOGO")
        + Entry("Prison Break", "Grupo 4", "projeto da faculdade")
        + Section("ARTE")
        + Entry("Warehouse / Factory", "ACTG", "actg.itch.io  (CC0)")
        + Entry("Rough Industrial Combat Props", "Reactorcore", "opengameart.org  (CC0)")
        + Entry("2D Pixel Art Destructible Objects", "Elthen's Pixel Art Shop", "elthen.itch.io")
        + Entry("Free Rat Pack", "Phewcumber", "phewcumber.itch.io")
        + Entry("Night City", "stext25", "stext25.itch.io")
        + Section("EFEITOS VISUAIS")
        + Entry("PVFX Foundry", "nerijs, Pixel VFX Studio", "nerijs.itch.io  (CC0)")
        + Section("SONS E MÚSICA")
        + Entry("512 Retro Sound Effects", "Juhani Junkala", "opengameart.org  (CC0)")
        + Entry("retro-action-game-loop", "prodbyrey", "freesound.org, 715707")
        + Entry("coin_c_09", "cabled_mess", "freesound.org, 350876")
        + Entry("cyber-punch-03", "johnloser", "freesound.org, 573378")
        + Entry("lamp-slides-across-table", "dspeight", "freesound.org, 352361")
        + Section("FONTE")
        + Entry("Press Start 2P", "CodeMan38", "SIL Open Font License")
        + "\nObrigado a todos os autores!";

    private static string Section(string name)
    {
        return $"<color={Title}>{name}</color>\n";
    }

    private static string Entry(string work, string author, string source)
    {
        return $"{work}\n<size=80%>por {author}   <color={Source}>{source}</color></size>\n\n";
    }

    /// <param name="panel">Painel do menu.</param>
    /// <param name="template">Caixa do menu usada como modelo visual.</param>
    /// <param name="style">Texto usado como modelo de fonte.</param>
    /// <param name="bottom">Base da area, em fracao da altura do painel.</param>
    /// <param name="top">Topo da area, em fracao da altura do painel.</param>
    public static GameObject Create(RectTransform panel, GameObject template, TextMeshProUGUI style, float bottom, float top)
    {
        RectTransform box = (RectTransform)Object.Instantiate(template, panel).transform;
        box.name = "Creditos";
        box.SetSiblingIndex(template.transform.GetSiblingIndex() + 1);
        foreach (Transform child in box) Object.Destroy(child.gameObject);
        box.anchorMin = new Vector2(box.anchorMin.x, bottom);
        box.anchorMax = new Vector2(box.anchorMax.x, top);

        RectTransform viewport = Child("Lista", box);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(28f, 16f);
        viewport.offsetMax = new Vector2(-44f, -16f);
        viewport.gameObject.AddComponent<RectMask2D>();

        // Superficie invisivel para arrastar em qualquer ponto
        Image surface = viewport.gameObject.AddComponent<Image>();
        surface.color = Color.clear;

        RectTransform content = Child("Texto", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = Vector2.zero;
        content.anchoredPosition = Vector2.zero;

        TextMeshProUGUI label = content.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = style.font;
        label.fontSharedMaterial = style.fontSharedMaterial;
        label.fontSize = 22f;
        label.lineSpacing = 18f;
        label.color = Color.white;
        label.alignment = TextAlignmentOptions.TopLeft;
        label.raycastTarget = false;
        label.text = Text;

        // A caixa cresce com o texto
        ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;
        scroll.verticalScrollbar = AddScrollbar(box);
        return box.gameObject;
    }

    // Indica que ha mais para baixo
    private static Scrollbar AddScrollbar(RectTransform box)
    {
        RectTransform track = Child("Barra", box);
        track.anchorMin = new Vector2(1f, 0f);
        track.anchorMax = Vector2.one;
        track.pivot = new Vector2(1f, 0.5f);
        track.offsetMin = new Vector2(-28f, 16f);
        track.offsetMax = new Vector2(-16f, -16f);
        track.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);

        RectTransform handle = Child("Puxador", track);
        handle.offsetMin = handle.offsetMax = Vector2.zero;
        Image image = handle.gameObject.AddComponent<Image>();
        image.color = new Color(0.95f, 0.7f, 0.1f);

        Scrollbar bar = track.gameObject.AddComponent<Scrollbar>();
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.handleRect = handle;
        bar.targetGraphic = image;
        bar.transition = Selectable.Transition.None;
        bar.navigation = new Navigation { mode = Navigation.Mode.None };
        return bar;
    }

    private static RectTransform Child(string childName, RectTransform parent)
    {
        GameObject go = new GameObject(childName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }
}
