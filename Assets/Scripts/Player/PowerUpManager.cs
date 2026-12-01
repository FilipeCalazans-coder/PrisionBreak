using System;
using System.Collections.Generic;
using UnityEngine;

public enum PowerUpType
{
    Magnet, // Ima: atrai moedas
    Shield, // Escudo: absorve um golpe
    Fury    // Furia: corre mais rapido e atravessa inimigos
}

/// <summary>
/// Ajustes dos poderes, exibidos no Inspector do Player.
/// </summary>
[Serializable]
public class PowerUpSettings
{
    [Header("Aparicao na fase")]
    [Tooltip("Distancia percorrida ate o primeiro poder aparecer.")]
    public float firstSpawnDistance = 60f;
    [Tooltip("Distancia minima e maxima entre um poder e o proximo.")]
    public Vector2 spawnInterval = new Vector2(110f, 170f);

    [Header("Ima")]
    public float magnetDuration = 8f;
    [Tooltip("Alcance da atracao de moedas.")]
    public float magnetRadius = 7f;
    [Tooltip("Velocidade das moedas atraidas, alem da corrida do jogador.")]
    public float magnetPullSpeed = 16f;

    [Header("Furia")]
    public float furyDuration = 5f;
    [Tooltip("Velocidade extra durante a furia.")]
    public float furySpeedBonus = 4f;
    [Tooltip("Tempo extra sem tomar dano depois que a furia acaba.")]
    public float furyGraceTime = 0.5f;

    [Header("Sprites (opcionais; sem eles, usa o desenho padrao)")]
    public Sprite magnetSprite;
    public Sprite shieldSprite;
    public Sprite furySprite;

    [Header("Sons (opcionais)")]
    public AudioClip pickupSFX;
    public AudioClip shieldBreakSFX;
}

/// <summary>
/// Controla os poderes ativos do jogador e o visual de cada um. Adicionado pelo PlayerController.
/// </summary>
public class PowerUpManager : MonoBehaviour
{
    public static PowerUpManager Instance;

    private const float GhostInterval = 0.06f;

    private readonly List<Transform> attractedCoins = new List<Transform>();
    private readonly List<Collider2D> magnetHits = new List<Collider2D>();

    private PlayerController player;
    private SpriteRenderer playerSprite;
    private SpriteRenderer shieldRing;
    private SpriteRenderer magnetRing;

    private float magnetTimer;
    private float furyTimer;
    private float furyGraceTimer;
    private float ghostTimer;
    private int shieldCharges;
    private Color originalColor = Color.white;

    public PowerUpSettings Settings { get; private set; } = new PowerUpSettings();
    public bool IsFurious => furyTimer > 0f;
    public bool HasShield => shieldCharges > 0;

    // Valores ja com os upgrades da loja
    private float MagnetDuration => Settings.magnetDuration + GetBonus(UpgradeType.Magnet);
    private float FuryDuration => Settings.furyDuration + GetBonus(UpgradeType.Fury);
    /// <summary>Golpes que um escudo novo absorve.</summary>
    public int MaxShieldCharges => 1 + Mathf.RoundToInt(GetBonus(UpgradeType.Shield));
    /// <summary>Em furia, ou logo depois dela.</summary>
    public bool IgnoresDamage => furyTimer > 0f || furyGraceTimer > 0f;
    public float SpeedBonus => IsFurious ? Settings.furySpeedBonus : 0f;

    private void Awake()
    {
        Instance = this;
    }

    private static float GetBonus(UpgradeType type)
    {
        return UpgradeManager.Instance != null ? UpgradeManager.Instance.GetBonus(type) : 0f;
    }

    public void Setup(PlayerController owner, SpriteRenderer sprite, PowerUpSettings settings)
    {
        player = owner;
        playerSprite = sprite;
        if (settings != null) Settings = settings;
        if (sprite != null) originalColor = sprite.color;

        shieldRing = CreateRing("Escudo", new Color(0.45f, 0.85f, 1f, 0.8f), 1);
        magnetRing = CreateRing("Ima", new Color(1f, 0.45f, 0.45f, 0.5f), -1);

        gameObject.AddComponent<PowerUpSpawner>();
    }

    /// <summary>Fracao restante (0 = inativo): de tempo ou, no escudo, de golpes.</summary>
    public float GetRemaining(PowerUpType type)
    {
        switch (type)
        {
            case PowerUpType.Magnet: return Mathf.Clamp01(magnetTimer / Mathf.Max(0.01f, MagnetDuration));
            case PowerUpType.Fury: return Mathf.Clamp01(furyTimer / Mathf.Max(0.01f, FuryDuration));
            default: return Mathf.Clamp01((float)shieldCharges / Mathf.Max(1, MaxShieldCharges));
        }
    }

    public void Activate(PowerUpType type)
    {
        if (player == null || player.IsCaptured) return;

        switch (type)
        {
            case PowerUpType.Magnet:
                magnetTimer = MagnetDuration;
                break;
            case PowerUpType.Shield:
                shieldCharges = MaxShieldCharges;
                break;
            case PowerUpType.Fury:
                furyTimer = FuryDuration;
                furyGraceTimer = Settings.furyGraceTime;
                break;
        }

        PlaySound(Settings.pickupSFX);
        GameFeel.Instance.HitStop(0.04f);
        GameFeel.Instance.Burst(transform.position, 14, 7f, PowerUpArt.GetColor(type), playerSprite);

        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.ShowWorldText(transform.position, PowerUpArt.GetName(type), PowerUpArt.GetColor(type));
        }
    }

    /// <summary>Gasta uma carga do escudo para absorver um golpe.</summary>
    /// <returns>True se o golpe foi absorvido.</returns>
    public bool TryAbsorbHit()
    {
        if (shieldCharges <= 0) return false;

        shieldCharges--;
        PlaySound(Settings.shieldBreakSFX);
        GameFeel.Instance.HitStop(0.06f);
        GameFeel.Instance.Burst(transform.position, 20, 9f, PowerUpArt.GetColor(PowerUpType.Shield), playerSprite);
        if (ScreenDamageFX.Instance != null) ScreenDamageFX.Instance.TriggerShake(0.2f, 0.25f);
        return true;
    }

    /// <summary>Encerra todos os poderes (captura).</summary>
    public void EndAll()
    {
        magnetTimer = 0f;
        furyTimer = 0f;
        furyGraceTimer = 0f;
        shieldCharges = 0;
        attractedCoins.Clear();
        UpdateVisuals();
    }

    private void Update()
    {
        if (player == null || Time.deltaTime <= 0f) return;

        magnetTimer = Mathf.Max(0f, magnetTimer - Time.deltaTime);

        if (furyTimer > 0f) furyTimer = Mathf.Max(0f, furyTimer - Time.deltaTime);
        else furyGraceTimer = Mathf.Max(0f, furyGraceTimer - Time.deltaTime);

        UpdateMagnet();
        UpdateGhosts();
        UpdateVisuals();
    }

    private void UpdateMagnet()
    {
        if (magnetTimer > 0f)
        {
            Physics2D.OverlapCircle(transform.position, Settings.magnetRadius, ContactFilter2D.noFilter, magnetHits);
            foreach (Collider2D hit in magnetHits)
            {
                if (hit.TryGetComponent(out Coin coin) && !attractedCoins.Contains(coin.transform)) attractedCoins.Add(coin.transform);
            }
        }

        // As moedas ja atraidas terminam o trajeto mesmo que o ima acabe
        float step = (player.CurrentMoveSpeed + Settings.magnetPullSpeed) * Time.deltaTime;
        for (int i = attractedCoins.Count - 1; i >= 0; i--)
        {
            Transform coin = attractedCoins[i];
            if (coin == null || !coin.gameObject.activeInHierarchy)
            {
                attractedCoins.RemoveAt(i);
                continue;
            }

            coin.position = Vector3.MoveTowards(coin.position, new Vector3(transform.position.x, transform.position.y, coin.position.z), step);
        }
    }

    private void UpdateGhosts()
    {
        if (!IsFurious || playerSprite == null) return;

        ghostTimer -= Time.deltaTime;
        if (ghostTimer > 0f) return;

        ghostTimer = GhostInterval;
        FadingGhost.Spawn(playerSprite, new Color(1f, 0.55f, 0.15f, 0.55f), 0.25f);
    }

    private void UpdateVisuals()
    {
        if (shieldRing != null)
        {
            shieldRing.enabled = HasShield;
            float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.05f;
            shieldRing.transform.localScale = new Vector3(pulse, pulse, 1f);
        }

        if (magnetRing != null)
        {
            // Aneis que se fecham sobre o jogador; piscam quando o ima esta acabando
            magnetRing.enabled = magnetTimer > 0f && (magnetTimer > 1.5f || Mathf.Repeat(Time.time, 0.2f) < 0.1f);
            float phase = Mathf.Repeat(Time.time * 1.5f, 1f);
            float size = Mathf.Lerp(2.4f, 0.6f, phase);
            magnetRing.transform.localScale = new Vector3(size, size, 1f);
            Color color = magnetRing.color;
            color.a = 0.5f * phase;
            magnetRing.color = color;
        }

        if (playerSprite != null)
        {
            bool tinted = IsFurious && (furyTimer > 1.2f || Mathf.Repeat(Time.time, 0.2f) < 0.1f);
            playerSprite.color = tinted
                ? Color.Lerp(new Color(1f, 0.75f, 0.3f), new Color(1f, 0.4f, 0.25f), Mathf.PingPong(Time.time * 8f, 1f))
                : originalColor;
        }
    }

    private SpriteRenderer CreateRing(string ringName, Color color, int orderOffset)
    {
        GameObject go = new GameObject(ringName);
        go.transform.SetParent(transform, false);

        SpriteRenderer ring = go.AddComponent<SpriteRenderer>();
        ring.sprite = PowerUpArt.Ring;
        ring.color = color;
        ring.enabled = false;

        if (playerSprite != null)
        {
            ring.sharedMaterial = playerSprite.sharedMaterial;
            ring.sortingLayerID = playerSprite.sortingLayerID;
            ring.sortingOrder = playerSprite.sortingOrder + orderOffset;
        }

        return ring;
    }

    private static void PlaySound(AudioClip clip)
    {
        if (AudioManager.Instance != null && clip != null) AudioManager.Instance.PlaySFX(clip);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}

/// <summary>
/// Copia do sprite que some aos poucos (rastro da furia).
/// </summary>
public class FadingGhost : MonoBehaviour
{
    private SpriteRenderer sprite;
    private Color color;
    private float duration;
    private float elapsed;

    public static void Spawn(SpriteRenderer source, Color color, float duration)
    {
        GameObject go = new GameObject("Rastro");
        go.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
        go.transform.localScale = source.transform.lossyScale;

        FadingGhost ghost = go.AddComponent<FadingGhost>();
        ghost.sprite = go.AddComponent<SpriteRenderer>();
        ghost.sprite.sprite = source.sprite;
        ghost.sprite.flipX = source.flipX;
        ghost.sprite.sharedMaterial = source.sharedMaterial;
        ghost.sprite.sortingLayerID = source.sortingLayerID;
        ghost.sprite.sortingOrder = source.sortingOrder - 1;
        ghost.sprite.color = color;
        ghost.color = color;
        ghost.duration = duration;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed >= duration)
        {
            Destroy(gameObject);
            return;
        }

        Color faded = color;
        faded.a *= 1f - elapsed / duration;
        sprite.color = faded;
    }
}
