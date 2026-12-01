using System;
using System.Collections.Generic;
using UnityEngine;

public enum CosmeticSlot
{
    Outfit,
    Hat,
    Trail
}

/// <summary>
/// Um visual da loja.
/// </summary>
public class CosmeticItem
{
    public string id;
    public string name;
    public CosmeticSlot slot;
    public int cost;
    /// <summary>Patente minima para comprar.</summary>
    public int minRank;

    // Roupas
    public Color light = Color.white;
    public Color dark = new Color(0.28f, 0.28f, 0.28f);
    public int mode;

    // Chapeus
    public string[] pixels;

    // Rastros
    public Color[] colors;
    public float gravity;
    public float size = 1f;
}

/// <summary>
/// Catalogo, compras e escolha dos visuais (gravados no PlayerPrefs).
/// </summary>
public static class Cosmetics
{
    private const string OwnedKey = "CosmeticsOwned";
    public const string DefaultOutfit = "outfit_classic";

    private static HashSet<string> owned;
    private static List<CosmeticItem> catalog;
    private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
    private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

    /// <summary>Alguma peca foi trocada.</summary>
    public static event Action Changed;

    public static IReadOnlyList<CosmeticItem> Catalog => catalog ?? (catalog = BuildCatalog());

    public static CosmeticItem Find(string id)
    {
        foreach (CosmeticItem item in Catalog)
        {
            if (item.id == id) return item;
        }
        return null;
    }

    #region COMPRA E ESCOLHA

    private static HashSet<string> Owned
    {
        get
        {
            if (owned == null) owned = new HashSet<string>(PlayerPrefs.GetString(OwnedKey, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            return owned;
        }
    }

    // O estado estatico sobrevive ao Play se o recarregamento de dominio estiver desligado
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        owned = null;
        Changed = null;
        materials.Clear();
        sprites.Clear();
    }

    public static bool IsOwned(CosmeticItem item)
    {
        return item.cost <= 0 || Owned.Contains(item.id);
    }

    public static bool IsRankLocked(CosmeticItem item)
    {
        return !IsOwned(item) && MissionManager.Instance != null && MissionManager.Instance.Rank < item.minRank;
    }

    public static bool TryBuy(CosmeticItem item)
    {
        if (IsOwned(item) || IsRankLocked(item) || ScoreManager.Instance == null) return false;
        if (ScoreManager.Instance.TotalSavedCoins < item.cost) return false;

        ScoreManager.Instance.SpendSavedCoins(item.cost);
        Owned.Add(item.id);
        PlayerPrefs.SetString(OwnedKey, string.Join(",", Owned));
        Equip(item);
        if (UpgradeManager.Instance != null) UpgradeManager.Instance.PlayPurchaseSound();
        return true;
    }

    private static string GetKey(CosmeticSlot slot)
    {
        return "Cosmetic" + slot;
    }

    /// <summary>Peca em uso (null = nenhuma; a roupa sempre tem uma).</summary>
    public static CosmeticItem GetEquipped(CosmeticSlot slot)
    {
        CosmeticItem item = Find(PlayerPrefs.GetString(GetKey(slot), ""));
        if (item != null && item.slot == slot && IsOwned(item)) return item;
        return slot == CosmeticSlot.Outfit ? Find(DefaultOutfit) : null;
    }

    public static void Equip(CosmeticItem item)
    {
        if (!IsOwned(item)) return;

        PlayerPrefs.SetString(GetKey(item.slot), item.id);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    /// <summary>Tira chapeu ou rastro (a roupa volta a original).</summary>
    public static void Unequip(CosmeticSlot slot)
    {
        PlayerPrefs.DeleteKey(GetKey(slot));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    #endregion

    #region DESENHO

    /// <summary>Material que tinge o uniforme, em jogo ou na interface (null = roupa original).</summary>
    public static Material GetMaterial(CosmeticItem item, bool forUI = false)
    {
        if (item == null || item.id == DefaultOutfit) return null;

        string key = forUI ? item.id + "_ui" : item.id;
        if (materials.TryGetValue(key, out Material material) && material != null) return material;

        Shader shader = Resources.Load<Shader>(forUI ? "PlayerOutfitUI" : "PlayerOutfit");
        if (shader == null) return null;

        material = new Material(shader) { name = key };
        material.SetColor("_ColorA", item.light);
        material.SetColor("_ColorB", item.dark);
        material.SetFloat("_Mode", item.mode);
        materials[key] = material;
        return material;
    }

    /// <summary>Chapeu (preso pela base) ou particula do rastro.</summary>
    public static Sprite GetSprite(CosmeticItem item)
    {
        if (sprites.TryGetValue(item.id, out Sprite sprite) && sprite != null) return sprite;

        // Desenho proprio do projeto, se existir: Resources/Cosmetics/<id>
        sprite = Resources.Load<Sprite>("Cosmetics/" + item.id);
        if (sprite == null && item.pixels != null)
        {
            Vector2 pivot = item.slot == CosmeticSlot.Hat ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 0.5f);
            sprite = Build(item.pixels, pivot);
        }

        sprites[item.id] = sprite;
        return sprite;
    }

    private static Sprite Build(string[] rows, Vector2 pivot)
    {
        int width = rows[0].Length;
        int height = rows.Length;
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++) texture.SetPixel(x, height - 1 - y, ToColor(rows[y][x]));
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, width, height), pivot, 16f);
    }

    private static Color ToColor(char pixel)
    {
        switch (pixel)
        {
            case 'K': return new Color(0.06f, 0.05f, 0.09f);
            case 'W': return new Color(0.97f, 0.97f, 1f);
            case 'L': return new Color(0.78f, 0.8f, 0.88f);
            case 'G': return new Color(0.42f, 0.43f, 0.5f);
            case 'D': return new Color(0.22f, 0.22f, 0.28f);
            case 'R': return new Color(0.88f, 0.18f, 0.22f);
            case 'M': return new Color(0.6f, 0.1f, 0.16f);
            case 'Y': return new Color(1f, 0.82f, 0.22f);
            case 'O': return new Color(0.9f, 0.6f, 0.12f);
            case 'B': return new Color(0.25f, 0.5f, 0.95f);
            case 'N': return new Color(0.14f, 0.25f, 0.6f);
            case 'T': return new Color(0.75f, 0.6f, 0.35f);
            case 'U': return new Color(0.5f, 0.36f, 0.2f);
            default: return Color.clear;
        }
    }

    #endregion

    #region CATALOGO

    private static CosmeticItem Outfit(string id, string name, int cost, int rank, Color light, Color dark, int mode = 0)
    {
        return new CosmeticItem { id = id, name = name, slot = CosmeticSlot.Outfit, cost = cost, minRank = rank, light = light, dark = dark, mode = mode };
    }

    private static CosmeticItem Hat(string id, string name, int cost, int rank, params string[] pixels)
    {
        return new CosmeticItem { id = id, name = name, slot = CosmeticSlot.Hat, cost = cost, minRank = rank, pixels = pixels };
    }

    private static CosmeticItem Trail(string id, string name, int cost, int rank, float gravity, float size, Color[] colors, params string[] pixels)
    {
        return new CosmeticItem
        {
            id = id, name = name, slot = CosmeticSlot.Trail, cost = cost, minRank = rank,
            gravity = gravity, size = size, colors = colors, pixels = pixels
        };
    }

    private static List<CosmeticItem> BuildCatalog()
    {
        return new List<CosmeticItem>
        {
            // Roupas: cor das listras claras e escuras
            Outfit(DefaultOutfit, "UNIFORME", 0, 0, Color.white, new Color(0.28f, 0.28f, 0.28f)),
            Outfit("outfit_orange", "LARANJA", 400, 0, new Color(1f, 0.55f, 0.12f), new Color(0.75f, 0.28f, 0.04f)),
            Outfit("outfit_blue", "AZUL PRISÃO", 400, 0, new Color(0.42f, 0.66f, 1f), new Color(0.12f, 0.26f, 0.62f)),
            Outfit("outfit_camo", "CAMUFLADO", 700, 0, new Color(0.5f, 0.6f, 0.28f), new Color(0.17f, 0.26f, 0.12f)),
            Outfit("outfit_pink", "ROSA CHOQUE", 700, 0, new Color(1f, 0.55f, 0.8f), new Color(0.75f, 0.14f, 0.45f)),
            Outfit("outfit_shadow", "SOMBRA", 1200, 1, new Color(0.2f, 0.2f, 0.26f), new Color(0.4f, 0.04f, 0.08f)),
            Outfit("outfit_gold", "OURO", 3000, 3, new Color(1f, 0.8f, 0.2f), new Color(0.62f, 0.36f, 0.04f), 1),
            Outfit("outfit_rainbow", "ARCO-ÍRIS", 5000, 4, Color.white, Color.gray, 2),

            Hat("hat_cap", "BONÉ", 500, 0,
                "...KKKKKKK.....",
                "..KRRRRRRRK....",
                ".KRRWRRRRRRK...",
                ".KRRRRRRRRRK...",
                ".KMMMMMMMMMKKK.",
                "..KKKKKKKKMMMMK",
                "..........KKKK."),
            Hat("hat_beanie", "TOUCA", 600, 0,
                "......KK.......",
                ".....KWWK......",
                "....KKWWKK.....",
                "...KBBBBBBK....",
                "..KBBBBBBBBK...",
                "..KNNNNNNNNK...",
                "..KBBBBBBBBK...",
                ".KWLWLWLWLWLK..",
                ".KKKKKKKKKKKK.."),
            Hat("hat_chef", "CHEF", 900, 0,
                "...KKKK.KKKK...",
                "..KWWWWKWWWWK..",
                ".KWWWWWWWWWWWK.",
                ".KWWWWWWWWWLWK.",
                "..KWWLWWWLWWK..",
                "..KWWWWWWWWWK..",
                "..KLLLLLLLLLK..",
                "..KKKKKKKKKKK.."),
            Hat("hat_cowboy", "CAUBÓI", 1200, 0,
                "......KK.KK......",
                ".....KTTKTTK.....",
                "....KTTTTTTTK....",
                "....KTTTTTTTK....",
                "KK..KUUUUUUUK..KK",
                "KTKKKTTTTTTTKKKTK",
                ".KTTTTTTTTTTTTTK.",
                "..KKKKKKKKKKKKK.."),
            Hat("hat_top", "CARTOLA", 1500, 1,
                "...KKKKKKKKK...",
                "...KDGDDDDDK...",
                "...KDGDDDDDK...",
                "...KDGDDDDDK...",
                "...KDGDDDDDK...",
                "...KRRRRRRRK...",
                "...KMMMMMMMK...",
                ".KKKDDDDDDDKKK.",
                "KDDDDDDDDDDDDDK",
                ".KKKKKKKKKKKKK."),
            Hat("hat_halo", "AURÉOLA", 2500, 3,
                "...KKKKKKKK....",
                "..KYYWWYYYYK...",
                ".KYYKKKKKKYYK..",
                "..KYYYYYYYYK...",
                "...KKKKKKKK....",
                "...............",
                "...............",
                "...............",
                "..............."),
            Hat("hat_crown", "COROA", 4000, 5,
                "..K....K....K..",
                ".KYK..KYK..KYK.",
                ".KYYKKYYYKKYYK.",
                ".KYWYYYYYYYYYK.",
                ".KYYRYYBYYRYYK.",
                ".KOOOOOOOOOOOK.",
                ".KKKKKKKKKKKKK."),

            Trail("trail_stars", "ESTRELAS", 500, 0, 0.5f, 1f, new[] { new Color(1f, 0.92f, 0.4f), Color.white },
                "...W...", "...W...", ".WWWWW.", "..WWW..", ".WW.WW.", "......."),
            Trail("trail_hearts", "CORAÇÕES", 800, 0, -0.8f, 1f, new[] { new Color(1f, 0.35f, 0.5f), new Color(1f, 0.6f, 0.75f) },
                ".WW.WW.", "WWWWWWW", "WWWWWWW", ".WWWWW.", "..WWW..", "...W..."),
            Trail("trail_fire", "FOGO", 1200, 0, -2.4f, 1.3f, new[] { new Color(1f, 0.85f, 0.25f), new Color(1f, 0.5f, 0.1f), new Color(0.9f, 0.2f, 0.1f) },
                "...W..", "..WW..", ".WWWW.", "WWWWWW", "WWWWWW", ".WWWW."),
            Trail("trail_notes", "MÚSICA", 1000, 0, -1.2f, 1.1f, new[] { new Color(0.5f, 0.9f, 1f), new Color(0.8f, 0.6f, 1f), new Color(0.6f, 1f, 0.6f) },
                "..WWWW", "..W..W", "..W..W", "..W..W", "WWWWWW", "WW.WW."),
            Trail("trail_coins", "RIQUEZA", 2000, 2, 3f, 1f, new[] { new Color(1f, 0.82f, 0.22f), new Color(1f, 0.95f, 0.6f) },
                "..WW..", ".WLLW.", "WLWWLW", "WLWWLW", ".WLLW.", "..WW.."),
            Trail("trail_rainbow", "ARCO-ÍRIS", 3500, 3, 0f, 1.5f, null,
                "WWWW", "WWWW", "WWWW", "WWWW")
        };
    }

    #endregion
}

/// <summary>
/// Posicao da cabeca em cada quadro das animacoes do personagem, para prender chapeus.
/// Medida a partir do pivo do sprite, em pixels; o angulo e o giro da cabeca em graus.
/// </summary>
public static class PlayerHead
{
    private static readonly Dictionary<string, Vector3> Frames = new Dictionary<string, Vector3>
    {
        { "PrisonerRunning_0", new Vector3(8.7f, 10f, -6f) },
        { "PrisonerRunning_1", new Vector3(8.3f, 11f, -6f) },
        { "PrisonerRunning_2", new Vector3(8.3f, 12f, -6f) },
        { "PrisonerRunning_3", new Vector3(8.3f, 10f, -6f) },
        { "PrisonerRunning_4", new Vector3(8.3f, 11f, -6f) },
        { "PrisonerRunning_5", new Vector3(8.3f, 12f, -6f) },
        { "PrisonerRunning (1)_0", new Vector3(-3.3f, 8f, 4f) },
        { "PrisonerRunning (1)_1", new Vector3(-9.7f, 1.3f, 8f) },
        { "PrisonerRunning (1)_2", new Vector3(-9.7f, 1.3f, 8f) },
        { "PrisonerRunning (1)_3", new Vector3(-9f, 1.3f, 8f) },
        { "PrisonerRunning (1)_4", new Vector3(-9.3f, 2f, 8f) },
        { "PrisonerWallJump_0", new Vector3(3.7f, 16.7f, 0f) },
        { "PrisonerWallJump_1", new Vector3(4.7f, 16f, -14f) },
        { "PrisonerWallJump_2", new Vector3(4f, 17.3f, 0f) },
        { "PrisonerWallJump_3", new Vector3(5f, 16.7f, 0f) },
        { "PrisonerWallJump_4", new Vector3(6.7f, 16.7f, -6f) },
        { "PrisonerGroundPound_0", new Vector3(12.3f, 1.7f, -60f) },
        { "PrisonerGroundPound_1", new Vector3(12.3f, -7.7f, -95f) },
        { "PrisonerGroundPound_2", new Vector3(1.3f, -14f, 180f) },
        { "PrisonerGroundPound_3", new Vector3(-4.7f, -14f, 151f) },
        { "PrisonerGroundPound_4", new Vector3(-8f, -3.3f, 90f) },
        { "PrisonerGroundPound_5", new Vector3(3.3f, 4f, 0f) },
        { "PrisonerGroundPound_6", new Vector3(3f, 4.7f, 0f) },
        { "PrisonerGroundPound_7", new Vector3(3f, 4.3f, 0f) },
        { "PrisonerGroundPound_8", new Vector3(1.7f, 4.7f, 0f) },
        { "PrisonerGroundPound_9", new Vector3(2.3f, 1.3f, 6f) },
        { "PrisonerGroundPound_11", new Vector3(2.3f, 1.3f, 6f) },
        { "PrisonerGroundPound_12", new Vector3(4.7f, 3.3f, 0f) },
        { "PrisonerGroundPound_13", new Vector3(6.3f, 5f, -4f) },
        { "PrisonerAttackFist_0", new Vector3(3.3f, 10.7f, -4f) },
        { "PrisonerAttackFist_1", new Vector3(-0.7f, 11.7f, 0f) },
        { "PrisonerAttackFist_2", new Vector3(-4.7f, 11.7f, 0f) },
        { "PrisonerAttackFist_3", new Vector3(-5f, 10.7f, 0f) },
        { "PrisonerAttackFist_4", new Vector3(-2f, 12.7f, 0f) },
        { "PrisonerAttackFist_5", new Vector3(1.3f, 11.7f, -4f) },
        { "PrisonerAttackFist_6", new Vector3(5f, 10.7f, -6f) },
        { "PrisonerAttackFist_7", new Vector3(6f, 10.7f, -6f) },
        { "PrisonerAttackFist 1_0", new Vector3(1.7f, 11.7f, -4f) },
        { "PrisonerAttackFist 1_1", new Vector3(-1.3f, 11.7f, 0f) },
        { "PrisonerAttackFist 1_2", new Vector3(1.7f, 11.7f, -4f) },
        { "PrisonerAttackFist 1_3", new Vector3(4.3f, 11f, -6f) },
        { "PrisonerAttackFist 1_4", new Vector3(5.3f, 10f, -8f) },
        { "PrisonerAttackFist 1_5", new Vector3(6f, 10.7f, -6f) }
    };

    /// <returns>False se o quadro nao tem cabeca marcada (o chapeu deve sumir).</returns>
    public static bool TryGet(Sprite sprite, out Vector2 position, out float angle)
    {
        position = Vector2.zero;
        angle = 0f;
        if (sprite == null || !Frames.TryGetValue(sprite.name, out Vector3 frame)) return false;

        position = new Vector2(frame.x, frame.y) / sprite.pixelsPerUnit;
        angle = frame.z;
        return true;
    }
}
