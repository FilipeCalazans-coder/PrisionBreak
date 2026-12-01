using System;
using UnityEngine;

public enum UpgradeType
{
    Health,
    Damage,
    Magnet, // duracao do ima
    Shield, // golpes absorvidos
    Fury,   // duracao da furia
    Combo,  // tempo do combo
    Disguise, // Arsenal: duracao do disfarce
    IronBall, // Arsenal: duracao da bola de ferro
    Cart,     // Arsenal: duracao do carrinho
    Smoke,    // Arsenal: cargas de fumaca
    Clock,    // Arsenal: duracao do relogio parado
    Riot      // Arsenal: duracao do motim
}

/// <summary>
/// Preco, limite e ganho por nivel de um upgrade.
/// </summary>
[Serializable]
public class UpgradeDefinition
{
    [Tooltip("Preco para desbloquear (0 = ja vem liberado).")]
    public int unlockCost = 0;
    [Tooltip("Nivel maximo (o nivel 1 e o inicial).")]
    public int maxLevel = 5;
    [Tooltip("Preco do primeiro nivel comprado.")]
    public int baseCost = 150;
    [Tooltip("Aumento do preco a cada nivel.")]
    public float costMultiplier = 1.6f;
    [Tooltip("Quanto cada nivel acrescenta ao valor base.")]
    public float valuePerLevel = 1f;
}

/// <summary>
/// Gerencia os niveis dos upgrades (vida, dano, poderes e combo), custos de evolucao
/// e persistencia dos upgrades usando PlayerPrefs.
/// </summary>
public class UpgradeManager : MonoBehaviour
{
    public static UpgradeManager Instance;

    // Chaves para salvar no PlayerPrefs
    private const string HEALTH_LEVEL_KEY = "PlayerHealthLevel";
    private const string DAMAGE_LEVEL_KEY = "PlayerDamageLevel";
    private const string MAGNET_LEVEL_KEY = "PlayerMagnetLevel";
    private const string SHIELD_LEVEL_KEY = "PlayerShieldLevel";
    private const string FURY_LEVEL_KEY = "PlayerFuryLevel";
    private const string COMBO_LEVEL_KEY = "PlayerComboLevel";
    private const string DISGUISE_LEVEL_KEY = "PlayerDisguiseLevel";
    private const string IRON_BALL_LEVEL_KEY = "PlayerIronBallLevel";
    private const string CART_LEVEL_KEY = "PlayerCartLevel";
    private const string SMOKE_LEVEL_KEY = "PlayerSmokeLevel";
    private const string CLOCK_LEVEL_KEY = "PlayerClockLevel";
    private const string RIOT_LEVEL_KEY = "PlayerRiotLevel";

    [Header("Configuracao de Vida")]
    [Tooltip("Vida base no nivel 1.")]
    [SerializeField] private int baseHealth = 1;
    [Tooltip("Custo base em moedas para subir o primeiro nivel de vida.")]
    [SerializeField] private int baseHealthCost = 10;
    [Tooltip("Aumento de custo a cada nivel comprado.")]
    [SerializeField] private float healthCostMultiplier = 1.5f;
    [Tooltip("Nivel maximo de vida.")]
    [SerializeField] private int maxHealthLevel = 10;

    [Header("Configuracao de Dano")]
    [Tooltip("Dano base no nivel 1.")]
    [SerializeField] private int baseDamage = 1;
    [Tooltip("Custo base em moedas para subir o primeiro nivel de dano.")]
    [SerializeField] private int baseDamageCost = 15;
    [Tooltip("Aumento de custo a cada nivel comprado.")]
    [SerializeField] private float damageCostMultiplier = 1.5f;
    [Tooltip("Nivel maximo de dano (hoje nenhum inimigo tem mais de 2 de vida).")]
    [SerializeField] private int maxDamageLevel = 2;

    [Header("Poderes e Combo")]
    [SerializeField] private UpgradeDefinition magnet = new UpgradeDefinition { valuePerLevel = 1.5f };
    [SerializeField] private UpgradeDefinition shield = new UpgradeDefinition { maxLevel = 3, baseCost = 400, costMultiplier = 2.5f, valuePerLevel = 1f };
    [SerializeField] private UpgradeDefinition fury = new UpgradeDefinition { valuePerLevel = 0.75f };
    [SerializeField] private UpgradeDefinition combo = new UpgradeDefinition { valuePerLevel = 0.5f };

    [Header("Arsenal (poderes desbloqueaveis)")]
    [SerializeField] private UpgradeDefinition disguise = new UpgradeDefinition { unlockCost = 800, maxLevel = 4, baseCost = 300, valuePerLevel = 1f };
    [SerializeField] private UpgradeDefinition ironBall = new UpgradeDefinition { unlockCost = 1500, maxLevel = 4, baseCost = 450, valuePerLevel = 1f };
    [SerializeField] private UpgradeDefinition cart = new UpgradeDefinition { unlockCost = 2500, maxLevel = 4, baseCost = 600, valuePerLevel = 1.5f };
    [SerializeField] private UpgradeDefinition smoke = new UpgradeDefinition { unlockCost = 1200, maxLevel = 3, baseCost = 600, costMultiplier = 2f, valuePerLevel = 1f };
    [SerializeField] private UpgradeDefinition clock = new UpgradeDefinition { unlockCost = 2000, maxLevel = 4, baseCost = 500, valuePerLevel = 0.75f };
    [SerializeField] private UpgradeDefinition riot = new UpgradeDefinition { unlockCost = 4000, maxLevel = 4, baseCost = 800, valuePerLevel = 1.5f };

    [Header("Som (opcional)")]
    [SerializeField] private AudioClip purchaseSFX;
    [SerializeField] private AudioClip unlockSFX;

    // Niveis atuais (um por UpgradeType). No Arsenal, 0 = bloqueado
    private readonly int[] levels = new int[Enum.GetValues(typeof(UpgradeType)).Length];

    public int CurrentHealth => baseHealth + (CurrentHealthLevel - 1);
    public int CurrentDamage => baseDamage + (CurrentDamageLevel - 1);
    public int CurrentHealthLevel => GetLevel(UpgradeType.Health);
    public int CurrentDamageLevel => GetLevel(UpgradeType.Damage);

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        LoadUpgrades();
    }

    private void LoadUpgrades()
    {
        for (int i = 0; i < levels.Length; i++)
        {
            UpgradeType type = (UpgradeType)i;
            int initial = GetUnlockCost(type) > 0 ? 0 : 1;
            levels[i] = Mathf.Max(initial, PlayerPrefs.GetInt(GetKey(type), initial));
        }
    }

    private static string GetKey(UpgradeType type)
    {
        switch (type)
        {
            case UpgradeType.Health: return HEALTH_LEVEL_KEY;
            case UpgradeType.Damage: return DAMAGE_LEVEL_KEY;
            case UpgradeType.Magnet: return MAGNET_LEVEL_KEY;
            case UpgradeType.Shield: return SHIELD_LEVEL_KEY;
            case UpgradeType.Fury: return FURY_LEVEL_KEY;
            case UpgradeType.Disguise: return DISGUISE_LEVEL_KEY;
            case UpgradeType.IronBall: return IRON_BALL_LEVEL_KEY;
            case UpgradeType.Cart: return CART_LEVEL_KEY;
            case UpgradeType.Smoke: return SMOKE_LEVEL_KEY;
            case UpgradeType.Clock: return CLOCK_LEVEL_KEY;
            case UpgradeType.Riot: return RIOT_LEVEL_KEY;
            default: return COMBO_LEVEL_KEY;
        }
    }

    private UpgradeDefinition GetDefinition(UpgradeType type)
    {
        switch (type)
        {
            case UpgradeType.Magnet: return magnet;
            case UpgradeType.Shield: return shield;
            case UpgradeType.Fury: return fury;
            case UpgradeType.Combo: return combo;
            case UpgradeType.Disguise: return disguise;
            case UpgradeType.IronBall: return ironBall;
            case UpgradeType.Cart: return cart;
            case UpgradeType.Smoke: return smoke;
            case UpgradeType.Clock: return clock;
            case UpgradeType.Riot: return riot;
            default: return null; // vida e dano tem campos proprios
        }
    }

    public int GetLevel(UpgradeType type)
    {
        return levels[(int)type];
    }

    /// <summary>Preco para desbloquear (0 se ja vem liberado).</summary>
    public int GetUnlockCost(UpgradeType type)
    {
        UpgradeDefinition definition = GetDefinition(type);
        return definition != null ? definition.unlockCost : 0;
    }

    public bool IsUnlocked(UpgradeType type)
    {
        return GetLevel(type) > 0;
    }

    public int GetMaxLevel(UpgradeType type)
    {
        switch (type)
        {
            case UpgradeType.Health: return maxHealthLevel;
            case UpgradeType.Damage: return maxDamageLevel;
            default: return GetDefinition(type).maxLevel;
        }
    }

    public bool IsMaxed(UpgradeType type)
    {
        return GetLevel(type) >= GetMaxLevel(type);
    }

    /// <summary>
    /// Quanto o nivel atual acrescenta ao valor base do poder ou do combo.
    /// </summary>
    public float GetBonus(UpgradeType type)
    {
        return GetBonus(type, GetLevel(type));
    }

    private float GetBonus(UpgradeType type, int level)
    {
        UpgradeDefinition definition = GetDefinition(type);
        level = Mathf.Max(1, level);
        return definition != null ? definition.valuePerLevel * (level - 1) : level - 1;
    }

    /// <summary>
    /// Valor final do upgrade em um nivel (base + bonus), para exibir na loja.
    /// </summary>
    public float GetValue(UpgradeType type, int level)
    {
        PowerUpSettings powers = PowerUpManager.Instance != null ? PowerUpManager.Instance.Settings : null;
        float baseValue = 0f;
        switch (type)
        {
            case UpgradeType.Health: baseValue = baseHealth; break;
            case UpgradeType.Damage: baseValue = baseDamage; break;
            case UpgradeType.Magnet: baseValue = powers != null ? powers.magnetDuration : 0f; break;
            case UpgradeType.Fury: baseValue = powers != null ? powers.furyDuration : 0f; break;
            case UpgradeType.Shield: baseValue = 1f; break;
            case UpgradeType.Disguise: baseValue = powers != null ? powers.disguiseDuration : 0f; break;
            case UpgradeType.IronBall: baseValue = powers != null ? powers.ironBallDuration : 0f; break;
            case UpgradeType.Cart: baseValue = powers != null ? powers.cartDuration : 0f; break;
            case UpgradeType.Smoke: baseValue = 1f; break;
            case UpgradeType.Clock: baseValue = powers != null ? powers.clockDuration : 0f; break;
            case UpgradeType.Riot: baseValue = powers != null ? powers.riotDuration : 0f; break;
            case UpgradeType.Combo: baseValue = ComboManager.Instance != null ? ComboManager.Instance.BaseWindow : 0f; break;
        }

        return baseValue + GetBonus(type, level);
    }

    /// <summary>
    /// Calcula o preco do proximo nivel.
    /// </summary>
    public int GetCost(UpgradeType type)
    {
        if (!IsUnlocked(type)) return GetUnlockCost(type);

        int cost = baseHealthCost;
        float multiplier = healthCostMultiplier;

        if (type == UpgradeType.Damage)
        {
            cost = baseDamageCost;
            multiplier = damageCostMultiplier;
        }
        else if (type != UpgradeType.Health)
        {
            UpgradeDefinition definition = GetDefinition(type);
            cost = definition.baseCost;
            multiplier = definition.costMultiplier;
        }

        return Mathf.RoundToInt(cost * Mathf.Pow(multiplier, GetLevel(type) - 1));
    }

    /// <summary>
    /// Tenta comprar o proximo nivel se houver moedas e o limite nao tiver sido atingido.
    /// </summary>
    public bool TryBuy(UpgradeType type)
    {
        if (IsMaxed(type) || ScoreManager.Instance == null) return false;

        int cost = GetCost(type);
        if (ScoreManager.Instance.TotalSavedCoins < cost) return false;

        bool unlocking = !IsUnlocked(type);
        ScoreManager.Instance.SpendSavedCoins(cost);
        levels[(int)type]++;
        PlayerPrefs.SetInt(GetKey(type), GetLevel(type));
        PlayerPrefs.Save();

        AudioClip sound = unlocking && unlockSFX != null ? unlockSFX : purchaseSFX;
        if (AudioManager.Instance != null && sound != null) AudioManager.Instance.PlaySFX(sound);
        return true;
    }

    public void PlayPurchaseSound()
    {
        if (AudioManager.Instance != null && purchaseSFX != null) AudioManager.Instance.PlaySFX(purchaseSFX);
    }

    // Mantidos para os botoes e textos ja ligados na cena
    public int GetHealthUpgradeCost() => GetCost(UpgradeType.Health);
    public int GetDamageUpgradeCost() => GetCost(UpgradeType.Damage);
    public bool TryUpgradeHealth() => TryBuy(UpgradeType.Health);
    public bool TryUpgradeDamage() => TryBuy(UpgradeType.Damage);
}
