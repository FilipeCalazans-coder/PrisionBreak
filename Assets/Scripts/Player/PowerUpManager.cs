using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum PowerUpType
{
    Magnet, // Ima: atrai moedas
    Shield, // Escudo: absorve um golpe
    Fury,   // Furia: corre mais rapido e atravessa inimigos
    Disguise, // Disfarce: inimigos ignoram o jogador e o guarda o perde de vista
    IronBall, // Bola de ferro: destroi o que tocar e solta ondas de choque ao pousar
    Cart,     // Carrinho: corre mais, atropela inimigos e aguenta uma batida
    Smoke,    // Fumaca: fica guardada; ao usar, o guarda perde o jogador de vista
    Clock,    // Relogio parado: inimigos, guarda e combo param no tempo
    Riot      // Motim: detentos derrubam o que encontram e tomam golpes pelo jogador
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

    [Header("Coracoes")]
    [Tooltip("Distancia ate o primeiro coracao (so aparece com vida faltando).")]
    public float heartFirstDistance = 120f;
    [Tooltip("Distancia entre coracoes: o primeiro valor com quase nenhuma vida, o segundo faltando so uma.")]
    public Vector2 heartInterval = new Vector2(110f, 260f);
    public AudioClip heartSFX;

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
    [Tooltip("Tempo extra sem tomar dano depois que a furia (ou outro poder que protege) acaba.")]
    public float furyGraceTime = 0.5f;

    [Header("Disfarce (Arsenal)")]
    public float disguiseDuration = 8f;

    [Header("Bola de ferro (Arsenal)")]
    public float ironBallDuration = 7f;
    [Tooltip("Raio da onda de choque ao pousar.")]
    public float ironBallRadius = 4f;
    [Tooltip("Aceleracao extra na queda.")]
    public float ironBallFallGravity = 45f;

    [Header("Carrinho (Arsenal)")]
    public float cartDuration = 9f;
    [Tooltip("Velocidade extra no carrinho.")]
    public float cartSpeedBonus = 3f;
    [Tooltip("Tempo sem tomar dano depois de bater o carrinho.")]
    public float cartCrashGrace = 1.2f;

    [Header("Fumaca (Arsenal)")]
    [Tooltip("Tempo sem tomar dano depois de usar a fumaca.")]
    public float smokeGrace = 1.5f;

    [Header("Relogio parado (Arsenal)")]
    public float clockDuration = 5f;
    [Tooltip("Tom da musica com o tempo parado (1 = normal).")]
    [Range(0.3f, 1f)]
    public float clockMusicPitch = 0.6f;

    [Header("Motim (Arsenal)")]
    public float riotDuration = 8f;
    [Tooltip("Detentos que acompanham o jogador (maximo 5).")]
    [Range(1, 5)]
    public int riotMembers = 3;

    [Header("Sprites (opcionais; sem eles, usa o desenho padrao)")]
    public Sprite magnetSprite;
    public Sprite shieldSprite;
    public Sprite furySprite;
    public Sprite disguiseSprite;
    public Sprite ironBallSprite;
    public Sprite cartSprite;
    public Sprite smokeSprite;
    public Sprite clockSprite;
    public Sprite riotSprite;
    [Tooltip("Quepe sobre a cabeca, bola presa ao pe e carrinho (vistos em jogo).")]
    public Sprite disguiseWorldSprite;
    public Sprite ironBallWorldSprite;
    public Sprite cartWorldSprite;

    [Header("Sons (opcionais)")]
    public AudioClip pickupSFX;
    public AudioClip shieldBreakSFX;
    [Tooltip("Som continuo enquanto o ima esta ativo.")]
    public AudioClip magnetLoopSFX;
    [Range(0f, 1f)]
    public float magnetLoopVolume = 0.3f;
    [Tooltip("Som continuo de vento durante a furia.")]
    public AudioClip furyLoopSFX;
    [Range(0f, 1f)]
    public float furyLoopVolume = 0.6f;
    [Tooltip("Disfarce revelado ao atacar.")]
    public AudioClip disguiseRevealSFX;
    [Tooltip("Carrinho quebrando.")]
    public AudioClip cartCrashSFX;
    public AudioClip smokeSFX;
    [Tooltip("Detento tomando o golpe pelo jogador.")]
    public AudioClip riotHitSFX;
    [Tooltip("Som continuo do relogio parado.")]
    public AudioClip clockLoopSFX;
    [Range(0f, 1f)]
    public float clockLoopVolume = 0.45f;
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
    // Furia, disfarce, bola de ferro e carrinho transformam o jogador: so um por vez
    private PowerUpType form;
    private float formTimer;
    private float graceTimer;
    private PowerUpFormVisuals formVisuals;
    private Collider2D playerCollider;
    private readonly List<Collider2D> ignoredEnemies = new List<Collider2D>();
    private float ghostTimer;
    private int shieldCharges;
    private Color originalColor = Color.white;
    private LoopingSFX magnetSound;
    private LoopingSFX furySound;
    private LoopingSFX clockSound;
    private RiotCrew riotCrew;
    private float clockTimer;
    private float riotTimer;
    private int smokeCharges;

    public PowerUpSettings Settings { get; private set; } = new PowerUpSettings();
    public bool IsFurious => IsForm(PowerUpType.Fury);
    public bool IsDisguised => IsForm(PowerUpType.Disguise);
    public bool IsIronBall => IsForm(PowerUpType.IronBall);
    public bool IsInCart => IsForm(PowerUpType.Cart);
    public bool IsTimeStopped => clockTimer > 0f;
    /// <summary>Versao segura para quem pode existir antes do jogador.</summary>
    public static bool TimeIsStopped => Instance != null && Instance.IsTimeStopped;
    public int SmokeCharges => smokeCharges;
    public int MaxSmokeCharges => 1 + Mathf.RoundToInt(GetBonus(UpgradeType.Smoke));
    private float ClockDuration => Settings.clockDuration + GetBonus(UpgradeType.Clock);
    private float RiotDuration => Settings.riotDuration + GetBonus(UpgradeType.Riot);
    public bool HasShield => shieldCharges > 0;

    // Valores ja com os upgrades da loja
    private float MagnetDuration => Settings.magnetDuration + GetBonus(UpgradeType.Magnet);
    private float FuryDuration => Settings.furyDuration + GetBonus(UpgradeType.Fury);
    /// <summary>Golpes que um escudo novo absorve.</summary>
    public int MaxShieldCharges => 1 + Mathf.RoundToInt(GetBonus(UpgradeType.Shield));
    /// <summary>Em furia, ou logo depois dela.</summary>
    public bool IgnoresDamage => formTimer > 0f || graceTimer > 0f;
    public float SpeedBonus => IsFurious ? Settings.furySpeedBonus : IsInCart ? Settings.cartSpeedBonus : 0f;
    /// <summary>Aceleracao extra na queda (bola de ferro).</summary>
    public float ExtraFallGravity => IsIronBall ? Settings.ironBallFallGravity : 0f;

    private bool IsForm(PowerUpType type)
    {
        return formTimer > 0f && form == type;
    }

    private static bool IsFormType(PowerUpType type)
    {
        return type == PowerUpType.Fury || type == PowerUpType.Disguise || type == PowerUpType.IronBall || type == PowerUpType.Cart;
    }

    private float GetFormDuration(PowerUpType type)
    {
        switch (type)
        {
            case PowerUpType.Fury: return FuryDuration;
            case PowerUpType.Disguise: return Settings.disguiseDuration + GetBonus(UpgradeType.Disguise);
            case PowerUpType.IronBall: return Settings.ironBallDuration + GetBonus(UpgradeType.IronBall);
            default: return Settings.cartDuration + GetBonus(UpgradeType.Cart);
        }
    }

    /// <summary>Se o poder ja pode aparecer nas fases (os do Arsenal precisam ser desbloqueados).</summary>
    public static bool IsAvailable(PowerUpType type)
    {
        UpgradeType upgrade = GetUpgrade(type);
        return UpgradeManager.Instance != null ? UpgradeManager.Instance.IsUnlocked(upgrade) : upgrade <= UpgradeType.Combo;
    }

    /// <summary>Upgrade da loja que corresponde ao poder.</summary>
    public static UpgradeType GetUpgrade(PowerUpType type)
    {
        switch (type)
        {
            case PowerUpType.Magnet: return UpgradeType.Magnet;
            case PowerUpType.Shield: return UpgradeType.Shield;
            case PowerUpType.Disguise: return UpgradeType.Disguise;
            case PowerUpType.IronBall: return UpgradeType.IronBall;
            case PowerUpType.Cart: return UpgradeType.Cart;
            case PowerUpType.Smoke: return UpgradeType.Smoke;
            case PowerUpType.Clock: return UpgradeType.Clock;
            case PowerUpType.Riot: return UpgradeType.Riot;
            default: return UpgradeType.Fury;
        }
    }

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
        playerCollider = owner.GetComponent<Collider2D>();
        riotCrew = gameObject.AddComponent<RiotCrew>();
        riotCrew.Setup(owner, sprite);
        formVisuals = gameObject.AddComponent<PowerUpFormVisuals>();
        formVisuals.Setup(this, sprite, Settings);

        shieldRing = CreateRing("Escudo", new Color(0.45f, 0.85f, 1f, 0.8f), 1);
        magnetRing = CreateRing("Ima", new Color(1f, 0.45f, 0.45f, 0.5f), -1);

        magnetSound = LoopingSFX.Create(gameObject, Settings.magnetLoopSFX, Settings.magnetLoopVolume);
        furySound = LoopingSFX.Create(gameObject, Settings.furyLoopSFX, Settings.furyLoopVolume);

        clockSound = LoopingSFX.Create(gameObject, Settings.clockLoopSFX, Settings.clockLoopVolume);

        gameObject.AddComponent<PowerUpSpawner>();
    }

    /// <summary>Fracao restante (0 = inativo): de tempo ou, no escudo, de golpes.</summary>
    public float GetRemaining(PowerUpType type)
    {
        switch (type)
        {
            case PowerUpType.Magnet: return Mathf.Clamp01(magnetTimer / Mathf.Max(0.01f, MagnetDuration));
            case PowerUpType.Shield: return Mathf.Clamp01((float)shieldCharges / Mathf.Max(1, MaxShieldCharges));
            case PowerUpType.Smoke: return Mathf.Clamp01((float)smokeCharges / Mathf.Max(1, MaxSmokeCharges));
            case PowerUpType.Clock: return Mathf.Clamp01(clockTimer / Mathf.Max(0.01f, ClockDuration));
            case PowerUpType.Riot: return Mathf.Clamp01(riotTimer / Mathf.Max(0.01f, RiotDuration));
            default: return IsForm(type) ? Mathf.Clamp01(formTimer / Mathf.Max(0.01f, GetFormDuration(type))) : 0f;
        }
    }

    public void Activate(PowerUpType type)
    {
        if (player == null || player.IsCaptured) return;

        MissionManager.Report(MissionType.PowerUps);

        switch (type)
        {
            case PowerUpType.Magnet:
                magnetTimer = MagnetDuration;
                break;
            case PowerUpType.Shield:
                shieldCharges = MaxShieldCharges;
                break;
            case PowerUpType.Smoke:
                smokeCharges = Mathf.Min(smokeCharges + 1, MaxSmokeCharges);
                break;
            case PowerUpType.Clock:
                clockTimer = ClockDuration;
                Obstacle.SetAllFrozen(true);
                break;
            case PowerUpType.Riot:
                riotTimer = RiotDuration;
                riotCrew.Begin(Settings.riotMembers);
                break;
            default:
                EndForm(0f);
                form = type;
                formTimer = GetFormDuration(type);
                break;
        }

        // Disfarcado, o perseguidor perde o jogador de vista
        if (type == PowerUpType.Disguise && PursuerGuard.Instance != null) PursuerGuard.Instance.StopPursuit();

        PlaySound(Settings.pickupSFX);
        GameFeel.Instance.HitStop(0.04f);
        GameFeel.Instance.Burst(transform.position, 14, 7f, PowerUpArt.GetColor(type), playerSprite);
        Vfx.Attach("star-burst-pickup", transform, Vector3.zero, 1.3f, false, 6);
        PlayStartEffect(type);

        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.ShowWorldText(transform.position, PowerUpArt.GetName(type), PowerUpArt.GetColor(type));
        }
    }

    private void PlayStartEffect(PowerUpType type)
    {
        switch (type)
        {
            case PowerUpType.Fury:
            case PowerUpType.Cart:
                Vfx.Play("sonic-boom", transform.position, 0.8f, false, -1);
                break;
            case PowerUpType.Disguise:
                Vfx.Attach("death-poof", transform, Vector3.zero, 1.3f, false, 6);
                break;
            case PowerUpType.Clock:
                Vfx.Attach("time-stop", transform, new Vector3(1f, 0.8f, 0f), 1f, false, -2);
                break;
        }
    }

    /// <summary>Furia com duracao propria (largada furiosa).</summary>
    public void ActivateFury(float duration)
    {
        Activate(PowerUpType.Fury);
        if (IsFurious) formTimer = Mathf.Max(formTimer, duration);
    }

    /// <summary>Gasta uma carga do escudo para absorver um golpe.</summary>
    /// <returns>True se o golpe foi absorvido.</returns>
    public bool TryAbsorbHit()
    {
        // No motim, um detento toma o golpe
        if (riotTimer > 0f && riotCrew.Sacrifice())
        {
            if (riotCrew.Count == 0) riotTimer = 0f;
            PlaySound(Settings.riotHitSFX);
            GameFeel.Instance.HitStop(0.05f);
            if (ScreenDamageFX.Instance != null) ScreenDamageFX.Instance.TriggerShake(0.15f, 0.2f);
            return true;
        }

        if (shieldCharges <= 0) return false;

        shieldCharges--;
        PlaySound(Settings.shieldBreakSFX);
        Vfx.Attach("guard-break", transform, Vector3.zero, 1f, false, 6);
        GameFeel.Instance.HitStop(0.06f);
        GameFeel.Instance.Burst(transform.position, 20, 9f, PowerUpArt.GetColor(PowerUpType.Shield), playerSprite);
        if (ScreenDamageFX.Instance != null) ScreenDamageFX.Instance.TriggerShake(0.2f, 0.25f);
        return true;
    }

    private void EndForm(float grace)
    {
        formTimer = 0f;
        graceTimer = Mathf.Max(graceTimer, grace);

        RestoreCollisions();
    }

    // Inimigos que o jogador estava atravessando (disfarce ou tempo parado) voltam a colidir
    private void RestoreCollisions()
    {
        foreach (Collider2D enemy in ignoredEnemies)
        {
            if (enemy != null && playerCollider != null) Physics2D.IgnoreCollision(playerCollider, enemy, false);
        }
        ignoredEnemies.Clear();
    }

    /// <summary>Disfarce: o jogador passa pelo inimigo sem ser barrado.</summary>
    public void PassThrough(Collider2D enemy)
    {
        if (enemy == null || playerCollider == null || ignoredEnemies.Contains(enemy)) return;

        Physics2D.IgnoreCollision(playerCollider, enemy, true);
        ignoredEnemies.Add(enemy);
    }

    /// <summary>Atacar entrega o disfarce.</summary>
    public void RegisterAttackHit()
    {
        if (!IsDisguised) return;

        EndForm(Settings.furyGraceTime);
        PlaySound(Settings.disguiseRevealSFX);
        Vfx.Attach("alert-exclaim", transform, new Vector3(0.4f, 1.4f, 0f), 1f, false, 8);
        GameFeel.Instance.Burst(transform.position, 14, 6f, PowerUpArt.GetColor(PowerUpType.Disguise), playerSprite);
        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.ShowWorldText(transform.position, "REVELADO!", PowerUpArt.GetColor(PowerUpType.Disguise));
        }
    }

    /// <summary>Bateu o carrinho: ele absorve o golpe e quebra.</summary>
    public void CrashCart()
    {
        if (!IsInCart) return;

        EndForm(Settings.cartCrashGrace);
        PlaySound(Settings.cartCrashSFX);
        Vfx.Play("small-explosion", transform.position + new Vector3(0.3f, -0.9f, 0f), 1.1f, false, 6);
        GameFeel.Instance.HitStop(0.06f);
        GameFeel.Instance.Burst(transform.position, 24, 10f, PowerUpArt.GetColor(PowerUpType.Cart), playerSprite);
        if (ScreenDamageFX.Instance != null) ScreenDamageFX.Instance.TriggerShake(0.25f, 0.3f);
    }

    /// <summary>Solta a fumaca guardada: o guarda perde o jogador de vista.</summary>
    public void UseSmoke()
    {
        if (smokeCharges <= 0 || player == null || player.IsCaptured || Time.timeScale <= 0f) return;
        if (GameManager.Instance != null && (!GameManager.Instance.IsGameStarted || GameManager.Instance.IsGameOver)) return;

        smokeCharges--;
        graceTimer = Mathf.Max(graceTimer, Settings.smokeGrace);
        if (PursuerGuard.Instance != null) PursuerGuard.Instance.StopPursuit();

        PlaySound(Settings.smokeSFX);
        Vfx.Play("smoke-screen", transform.position + new Vector3(0f, -0.95f, 0f), 0.9f, false, 5);
        SmokePuff.SpawnCloud(transform.position, playerSprite, 6);
        GameFeel.Instance.HitStop(0.04f);
        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.ShowWorldText(transform.position, "SUMIU!", PowerUpArt.GetColor(PowerUpType.Smoke));
        }
    }

    private void EndClock(float grace)
    {
        clockTimer = 0f;
        graceTimer = Mathf.Max(graceTimer, grace);
        Obstacle.SetAllFrozen(false);
        RestoreCollisions();
    }

    /// <summary>Encerra todos os poderes (captura).</summary>
    public void EndAll()
    {
        magnetTimer = 0f;
        EndForm(0f);
        EndClock(0f);
        riotTimer = 0f;
        riotCrew.Clear(true);
        smokeCharges = 0;
        graceTimer = 0f;
        shieldCharges = 0;
        attractedCoins.Clear();
        UpdateVisuals();
    }

    private void Update()
    {
        if (player == null || Time.deltaTime <= 0f) return;

        magnetTimer = Mathf.Max(0f, magnetTimer - Time.deltaTime);

        if (clockTimer > 0f)
        {
            clockTimer -= Time.deltaTime;
            if (clockTimer <= 0f) EndClock(Settings.furyGraceTime);
        }

        if (riotTimer > 0f)
        {
            riotTimer -= Time.deltaTime;
            if (riotTimer <= 0f) riotCrew.Clear(true);
        }

        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) UseSmoke();
        if (AudioManager.Instance != null) AudioManager.Instance.SetMusicPitch(IsTimeStopped ? Settings.clockMusicPitch : 1f);

        if (formTimer > 0f)
        {
            formTimer -= Time.deltaTime;
            if (formTimer <= 0f) EndForm(Settings.furyGraceTime);
        }
        else
        {
            graceTimer = Mathf.Max(0f, graceTimer - Time.deltaTime);
        }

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
        if ((!IsFurious && !IsInCart) || playerSprite == null) return;

        ghostTimer -= Time.deltaTime;
        if (ghostTimer > 0f) return;

        ghostTimer = GhostInterval;
        FadingGhost.Spawn(playerSprite, IsFurious ? new Color(1f, 0.6f, 0.2f, 0.35f) : new Color(1f, 1f, 1f, 0.3f), 0.25f);
    }

    private void UpdateVisuals()
    {
        if (clockSound != null) clockSound.Level = IsTimeStopped ? 1f : 0f;
        if (magnetSound != null) magnetSound.Level = magnetTimer > 0f ? 1f : 0f;
        if (furySound != null) furySound.Level = IsFurious ? 1f : IsInCart ? 0.6f : 0f;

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
            playerSprite.color = FormVisible ? GetFormTint() : originalColor;
        }
    }

    /// <summary>Pisca quando o poder esta acabando.</summary>
    public bool FormVisible => formTimer > 0f && (formTimer > 1.2f || Mathf.Repeat(Time.time, 0.2f) < 0.1f);

    private Color GetFormTint()
    {
        switch (form)
        {
            // Um calor leve: o personagem continua reconhecivel, quem mostra a furia e a aura
            case PowerUpType.Fury: return Color.Lerp(new Color(1f, 0.9f, 0.75f), new Color(1f, 0.72f, 0.5f), Mathf.PingPong(Time.time * 6f, 1f));
            case PowerUpType.Disguise: return new Color(0.45f, 0.58f, 1f);
            case PowerUpType.IronBall: return new Color(0.62f, 0.64f, 0.72f);
            default: return originalColor;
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
