using System;
using UnityEngine;

public enum ItemType
{
    FuryStart,   // comeca a corrida em furia
    ShieldStart, // comeca com escudo
    DoubleCoins, // dobra as moedas da corrida
    Revive       // volta da captura, uma vez por corrida
}

/// <summary>
/// Ajustes dos itens de partida, exibidos no Inspector do ScoreManager.
/// </summary>
[Serializable]
public class ItemSettings
{
    [Header("Precos")]
    public int furyStartCost = 150;
    public int shieldStartCost = 120;
    public int doubleCoinsCost = 250;
    public int reviveCost = 500;
    [Tooltip("Quantidade maxima guardada de cada item.")]
    public int maxStock = 9;

    [Header("Efeitos")]
    [Tooltip("Duracao da furia da largada (segundos).")]
    public float furyStartDuration = 10f;
    [Tooltip("Vidas ao reviver.")]
    public int reviveHealth = 3;
    [Tooltip("Tempo sem tomar dano depois de reviver.")]
    public float reviveInvulnerability = 3f;

    [Header("Interface")]
    [Tooltip("Tempo em que os botoes ficam na tela no comeco da corrida.")]
    public float startButtonsTime = 6f;
    [Tooltip("Tempo para decidir se revive.")]
    public float revivePromptTime = 5f;
    public AudioClip reviveSFX;
}

/// <summary>
/// Estoque dos itens de partida: comprados na loja e gastos ao usar. Adicionado pelo ScoreManager.
/// </summary>
public class ItemManager : MonoBehaviour
{
    public static ItemManager Instance;

    private readonly int[] stock = new int[Enum.GetValues(typeof(ItemType)).Length];
    private readonly bool[] usedThisRun = new bool[Enum.GetValues(typeof(ItemType)).Length];

    public ItemSettings Settings { get; private set; } = new ItemSettings();

    private void Awake()
    {
        Instance = this;
        for (int i = 0; i < stock.Length; i++) stock[i] = Mathf.Max(0, PlayerPrefs.GetInt(GetKey((ItemType)i), 0));
    }

    public void Setup(ItemSettings settings)
    {
        if (settings != null) Settings = settings;
    }

    private static string GetKey(ItemType type)
    {
        return "Item_" + type;
    }

    public int GetStock(ItemType type)
    {
        return stock[(int)type];
    }

    public bool IsFull(ItemType type)
    {
        return GetStock(type) >= Settings.maxStock;
    }

    /// <summary>Tem no estoque e ainda nao foi usado nesta corrida.</summary>
    public bool CanUse(ItemType type)
    {
        return stock[(int)type] > 0 && !usedThisRun[(int)type];
    }

    public int GetCost(ItemType type)
    {
        switch (type)
        {
            case ItemType.FuryStart: return Settings.furyStartCost;
            case ItemType.ShieldStart: return Settings.shieldStartCost;
            case ItemType.DoubleCoins: return Settings.doubleCoinsCost;
            default: return Settings.reviveCost;
        }
    }

    public bool TryBuy(ItemType type)
    {
        if (IsFull(type) || ScoreManager.Instance == null || ScoreManager.Instance.TotalSavedCoins < GetCost(type)) return false;

        ScoreManager.Instance.SpendSavedCoins(GetCost(type));
        ChangeStock(type, 1);
        if (UpgradeManager.Instance != null) UpgradeManager.Instance.PlayPurchaseSound();
        return true;
    }

    /// <summary>Gasta o item e aplica o efeito (o de reviver e aplicado pelo GameManager).</summary>
    public bool Use(ItemType type)
    {
        if (!CanUse(type)) return false;

        usedThisRun[(int)type] = true;
        ChangeStock(type, -1);

        switch (type)
        {
            case ItemType.FuryStart:
                if (PowerUpManager.Instance != null) PowerUpManager.Instance.ActivateFury(Settings.furyStartDuration);
                break;
            case ItemType.ShieldStart:
                if (PowerUpManager.Instance != null) PowerUpManager.Instance.Activate(PowerUpType.Shield);
                break;
            case ItemType.DoubleCoins:
                if (ScoreManager.Instance != null) ScoreManager.Instance.DoubleCoins();
                break;
        }

        return true;
    }

    private void ChangeStock(ItemType type, int amount)
    {
        stock[(int)type] += amount;
        PlayerPrefs.SetInt(GetKey(type), stock[(int)type]);
        PlayerPrefs.Save();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
