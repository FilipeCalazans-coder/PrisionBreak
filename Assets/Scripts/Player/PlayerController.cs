using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.EventSystems;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

/// <summary>
/// Controla movimentacao, fisica cinematica, combate e sons de acao do jogador.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(CapsuleCollider2D))]
public class PlayerController : MonoBehaviour
{
    [Header("Configuracoes de Velocidade Progressiva")]
    [SerializeField] private float initialRunSpeed = 4f;
    [SerializeField] private float maxRunSpeed = 12f;
    [SerializeField] private float speedIncreaseRate = 0.05f;

    [Header("Configuracoes de Salto Independente")]
    [SerializeField] private float jumpHeight = 3.5f;
    [SerializeField] private float timeToJumpApex = 0.3f;
    [SerializeField] private float fallMultiplier = 2.5f;

    [Header("Configuracoes de Quique Cinematico (Bounce)")]
    [SerializeField] private float bounceHeight = 3.5f;

    [Header("Buffer de Entrada")]
    [SerializeField] private float jumpBufferDuration = 0.15f;

    [Header("Configuracoes de Ground Pound")]
    [SerializeField] private float groundPoundForce = 25f;

    [Header("Configuracoes de Wall Jump")]
    [SerializeField] private Transform wallCheck;
    [SerializeField] private float wallCheckRadius = 0.2f;
    [SerializeField] private LayerMask wallLayer;
    [SerializeField] private float wallSlideSpeed = 2f;
    [SerializeField] private Vector2 wallJumpForce = new Vector2(-4f, 11f);
    [SerializeField] private float wallJumpDuration = 0.25f;

    [Header("Configuracoes de Ataque e Combo")]
    [SerializeField] private GameObject attackHitboxObject;
    [SerializeField] private float attackStepDuration = 0.25f;
    [SerializeField] private float comboWindowGraceTime = 0.15f;
    [SerializeField] private bool canAttackInAir = true;

    [Header("Configuracoes de Slide & Dash")]
    [SerializeField] private float slideDuration = 0.8f;
    [SerializeField] private float dashBonusSpeed = 5f;

    [Header("Efeitos Sonoros do Jogador (SFX)")]
    [Tooltip("Som executado ao desferir um soco (toca na acao do golpe).")]
    [SerializeField] private AudioClip punchSFX;
    [Tooltip("Som executado durante o slide (termina junto com a duracao do slide).")]
    [SerializeField] private AudioClip slideSFX;

    [Tooltip("Som do pulo (opcional).")]
    [SerializeField] private AudioClip jumpSFX;
    [Tooltip("Som ao pousar de uma queda (opcional).")]
    [SerializeField] private AudioClip landSFX;
    [Tooltip("Som do impacto do ground pound (opcional).")]
    [SerializeField] private AudioClip groundPoundSFX;
    [Tooltip("Som ao sofrer dano (opcional).")]
    [SerializeField] private AudioClip damageSFX;

    [Header("Impacto (Game Feel)")]
    [Tooltip("Quanto o corpo estica ao pular (0 desliga).")]
    [SerializeField] private float jumpStretch = 0.25f;
    [Tooltip("Quanto o corpo achata ao pousar (0 desliga).")]
    [SerializeField] private float landSquash = 0.28f;
    [Tooltip("Velocidade minima de queda para o pouso ter efeito.")]
    [SerializeField] private float minLandSpeed = 6f;
    [Tooltip("Forca do tremor do ground pound.")]
    [SerializeField] private float groundPoundShake = 0.45f;
    [Tooltip("Congelamento no impacto do ground pound (segundos).")]
    [SerializeField] private float groundPoundHitStop = 0.05f;
    [Tooltip("Raio da onda de choque que derrota inimigos proximos (0 desliga).")]
    [SerializeField] private float groundPoundRadius = 2.5f;
    [Tooltip("Congelamento ao sofrer dano (segundos).")]
    [SerializeField] private float damageHitStop = 0.07f;
    [Tooltip("Velocidade do jogo na camera lenta do dano (1 desliga).")]
    [Range(0.1f, 1f)]
    [SerializeField] private float damageSlowScale = 0.4f;
    [Tooltip("Duracao da camera lenta do dano (segundos).")]
    [SerializeField] private float damageSlowDuration = 0.3f;

    [Header("Configuracoes de Invulnerabilidade ao Tomar Dano")]
    [SerializeField] private float invulnerabilityDuration = 1.2f;

    [Header("Sensibilidade de Toque")]
    [SerializeField] private float minSwipeDistance = 15f;

    [Header("Verificacao de Chao")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundCheckRadius = 0.2f;
    [SerializeField] private LayerMask groundLayer;

    [Header("Poderes Temporarios")]
    [SerializeField] private PowerUpSettings powerUps = new PowerUpSettings();

    // Componentes internos
    private Rigidbody2D rb;
    private CapsuleCollider2D capsuleCollider;
    private Animator animator;
    private SpriteRenderer spriteRenderer;
    private SquashStretch squash;
    private PowerUpManager powerUpManager;
    private float fallSpeedBeforeLanding;
    private AudioSource slideAudioSource; // AudioSource dedicado para permitir corte exato no fim do slide

    // Vida e Invulnerabilidade
    private int currentHealth;
    private int maxHealth;
    private bool isInvulnerable = false;

    // Variaveis de fisica
    private float calculatedGravity;
    private float calculatedInitialJumpVelocity;
    private float calculatedBounceVelocity;
    private float jumpBufferTimer = 0f;
    private float stumbleTimer = 0f;
    private float stumbleFactor = 1f;

    // Cache do Animator
    private HashSet<int> existingAnimatorParams = new HashSet<int>();
    private readonly int isGroundedHash = Animator.StringToHash("isGrounded");
    private readonly int isSlidingHash = Animator.StringToHash("isSliding");
    private readonly int isGroundPoundingHash = Animator.StringToHash("isGroundPounding");
    private readonly int groundPoundImpactHash = Animator.StringToHash("GroundPoundImpact");
    private readonly int isWallSlidingHash = Animator.StringToHash("isWallSliding");
    private readonly int wallJumpTriggerHash = Animator.StringToHash("WallJump");
    private readonly int attack1TriggerHash = Animator.StringToHash("Attack1");
    private readonly int attack2TriggerHash = Animator.StringToHash("Attack2");
    private readonly int animSpeedHash = Animator.StringToHash("animSpeed");

    // Estados
    private float currentRunSpeed;
    private bool isGrounded;
    private bool isTouchingWall;
    private bool isWallSliding;
    private bool isWallJumping;
    private bool isSliding;
    private bool isGroundPounding;
    private bool isCaptured;

    // Combate
    private int comboStep = 0;
    private bool canCombo = false;
    private bool bufferNextAttack = false;
    private Coroutine currentComboCoroutine;

    public bool IsGroundPounding => isGroundPounding;
    public float CurrentRunSpeed => currentRunSpeed;
    /// <summary>Velocidade de corrida somada ao bonus da furia.</summary>
    public float CurrentMoveSpeed => currentRunSpeed + powerUpManager.SpeedBonus;
    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;
    public bool IsCaptured => isCaptured;
    public bool IsWallJumping => isWallJumping;
    public bool IsSliding => isSliding;
    public bool IsGrounded => isGrounded;
    public bool IsWallSliding => isWallSliding;

    private Vector2 originalColliderSize;
    private Vector2 originalColliderOffset;
    private Vector2 startTouchPos;
    private bool isTouching;
    private bool gestureConsumed;
    private bool touchBeganOverUI;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        // Em quedas rapidas sobre a emenda entre blocos, o modo Discrete atravessa o chao
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        capsuleCollider = GetComponent<CapsuleCollider2D>();
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();

        // Configura o AudioSource dedicado para o Slide
        slideAudioSource = gameObject.AddComponent<AudioSource>();
        slideAudioSource.playOnAwake = false;
        slideAudioSource.loop = false;

        if (capsuleCollider != null)
        {
            originalColliderSize = capsuleCollider.size;
            originalColliderOffset = capsuleCollider.offset;
        }

        squash = gameObject.AddComponent<SquashStretch>();
        squash.Setup(originalColliderOffset.y - originalColliderSize.y * 0.5f);

        gameObject.AddComponent<PlayerCosmetics>().Setup(this, spriteRenderer, squash, originalColliderOffset.y - originalColliderSize.y * 0.5f);

        gameObject.AddComponent<PlayerVfx>().Setup(this, originalColliderOffset.y - originalColliderSize.y * 0.5f);

        powerUpManager = gameObject.AddComponent<PowerUpManager>();
        powerUpManager.Setup(this, spriteRenderer, powerUps);

        if (attackHitboxObject == null)
        {
            Transform foundHitbox = transform.Find("AttackHitbox");
            if (foundHitbox != null) attackHitboxObject = foundHitbox.gameObject;
        }

        if (attackHitboxObject != null) attackHitboxObject.SetActive(false);

        RecalculateJumpPhysics();
        CacheAnimatorParameters();
    }

    private void Start()
    {
        // Aplica os atributos atualizados do UpgradeManager no início
        ApplyUpgrades();
    }

    /// <summary>
    /// Recarrega a vida máxima e restaura os pontos de vida com base nos upgrades comprados.
    /// </summary>
    public void ApplyUpgrades()
    {
        maxHealth = (UpgradeManager.Instance != null) ? UpgradeManager.Instance.CurrentHealth : 1;
        currentHealth = maxHealth;

        if (HealthBarUI.Instance != null)
        {
            HealthBarUI.Instance.UpdateHealth(currentHealth, maxHealth);
        }
    }

    private void OnValidate()
    {
        RecalculateJumpPhysics();
    }

    private void RecalculateJumpPhysics()
    {
        if (timeToJumpApex <= 0.01f) timeToJumpApex = 0.01f;
        calculatedGravity = (2f * jumpHeight) / Mathf.Pow(timeToJumpApex, 2f);
        calculatedInitialJumpVelocity = calculatedGravity * timeToJumpApex;
        calculatedBounceVelocity = Mathf.Sqrt(2f * calculatedGravity * bounceHeight);

        if (rb != null)
        {
            float standardGravityMagnitude = Mathf.Abs(Physics2D.gravity.y);
            if (standardGravityMagnitude > 0.01f)
            {
                rb.gravityScale = calculatedGravity / standardGravityMagnitude;
            }
        }
    }

    private void OnEnable()
    {
        EnhancedTouchSupport.Enable();
        currentRunSpeed = initialRunSpeed;
    }

    private void OnDisable()
    {
        EnhancedTouchSupport.Disable();
    }

    private void Update()
    {
        if (isCaptured) return;

        UpdateProgressiveSpeed();
        HandleInputLifecycle();
        CheckSurroundings();
        ProcessBufferedJump();
        UpdateAnimator();
    }

    private void FixedUpdate()
    {
        // Desliga a fisica aqui (e nao no callback de colisao que originou a captura)
        if (isCaptured)
        {
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
            return;
        }

        if (!isWallJumping)
        {
            float activeSpeed = CurrentMoveSpeed;
            if (isSliding && !isGroundPounding)
            {
                activeSpeed += dashBonusSpeed;
            }
            if (stumbleTimer > 0f)
            {
                stumbleTimer -= Time.fixedDeltaTime;
                activeSpeed *= stumbleFactor;
            }
            rb.linearVelocity = new Vector2(activeSpeed, rb.linearVelocity.y);
        }

        if (isWallSliding)
        {
            if (rb.linearVelocity.y < -wallSlideSpeed)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, -wallSlideSpeed);
            }
        }
        else
        {
            ApplyFallGravity();
        }
    }

    private void CheckSurroundings()
    {
        if (groundCheck != null)
        {
            bool wasGrounded = isGrounded;
            isGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);

            if (isGrounded && !wasGrounded)
            {
                isWallJumping = false;
                if (isGroundPounding)
                {
                    TriggerGroundPoundImpact();
                }
                else if (powerUpManager.IsIronBall && fallSpeedBeforeLanding >= minLandSpeed)
                {
                    PlayIronBallLanding();
                }
                else if (fallSpeedBeforeLanding >= minLandSpeed)
                {
                    PlayLandFeedback();
                }
            }

            // Guarda a queda do frame anterior: ao detectar o chao, a fisica ja zerou a velocidade
            fallSpeedBeforeLanding = isGrounded ? 0f : Mathf.Max(0f, -rb.linearVelocity.y);
        }

        if (wallCheck != null)
        {
            isTouchingWall = Physics2D.OverlapCircle(wallCheck.position, wallCheckRadius, wallLayer);
        }

        isWallSliding = isTouchingWall && !isGrounded && rb.linearVelocity.y < 0.1f && !isGroundPounding;
    }

    public void TakeDamage(int damageAmount)
    {
        if (isInvulnerable || isCaptured || powerUpManager.IgnoresDamage) return;

        // Escudo: absorve o golpe sem perder vida nem combo
        if (powerUpManager.TryAbsorbHit())
        {
            squash.Punch(-landSquash);
            StartCoroutine(InvulnerabilityRoutine());
            return;
        }

        // 1. Mecanica de perseguicao estilo Subway Surfers: num golpe fatal, quem decide e o guarda
        PursuerGuard guard = PursuerGuard.Instance;
        if (guard != null && currentHealth - damageAmount <= 0)
        {
            // Opcional (desligado por padrao): com o guarda despistado, o jogador e poupado e ele volta para a cola
            if (guard.TryGiveSecondChance())
            {
                currentHealth = 1;
                PlayDamageFeedback();
                StartCoroutine(InvulnerabilityRoutine());
                return;
            }

            // Capturado! Mesmo fora da tela, o guarda corre ate o jogador e chama o Game Over ao final
            if (guard.isActiveAndEnabled)
            {
                guard.CatchPlayer();
                PlayDamageFeedback();
                return;
            }
        }

        // 2. Aplica o dano normal a barra de vida
        currentHealth -= damageAmount;
        MissionManager.ReportDamage();
        Debug.Log($"Jogador tomou dano! Vida restante: {currentHealth}");

        PlayDamageFeedback();

        // 3. Checa derrota por esgotamento de vida
        if (currentHealth <= 0)
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.GameOver();
            }
        }
        else
        {
            // Errou: o guarda entra em cena ou ganha terreno
            if (guard != null) guard.RegisterMistake();

            StartCoroutine(InvulnerabilityRoutine());
        }
    }

    /// <summary>
    /// Tropeco: perde velocidade por um instante, sem tirar vida.
    /// </summary>
    public void Stumble(float duration, float speedFactor)
    {
        stumbleTimer = duration;
        stumbleFactor = speedFactor;
        squash.Punch(-landSquash);
    }

    /// <summary>
    /// Recupera vida, sem passar do maximo.
    /// </summary>
    public void Heal(int amount)
    {
        if (isCaptured || currentHealth >= maxHealth) return;

        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        if (HealthBarUI.Instance != null) HealthBarUI.Instance.UpdateHealth(currentHealth, maxHealth);
        squash.Punch(jumpStretch);
    }

    private void PlayDamageFeedback()
    {
        if (ComboManager.Instance != null) ComboManager.Instance.Break();

        if (HealthBarUI.Instance != null)
        {
            HealthBarUI.Instance.UpdateHealth(currentHealth, maxHealth);
        }

        if (ScreenDamageFX.Instance != null)
        {
            ScreenDamageFX.Instance.TriggerShake(0.3f, 0.35f);
            ScreenDamageFX.Instance.TriggerRedFlash();
        }

        PrisonPostFX.Hit(1f);
        PlaySound(damageSFX);
        squash.Punch(-landSquash);
        GameFeel.Instance.HitStop(damageHitStop);
        if (damageSlowScale < 1f) GameFeel.Instance.SlowMotion(damageSlowScale, damageSlowDuration);
    }

    private void PlayJumpFeedback()
    {
        PlaySound(jumpSFX);
        squash.Punch(jumpStretch);
        GameFeel.Instance.Dust(GetFeetPosition(), 6, 2.5f, spriteRenderer);

        // No wall jump o chute na parede tem efeito proprio
        if (isWallJumping) Vfx.Play("wall-jump-kick", transform.position + new Vector3(0.6f, -0.3f, 0f), 1f, true);
        else Vfx.Play("dust-puff", GetGroundPosition(), 0.6f, false, -1);
    }

    private void PlayLandFeedback()
    {
        // Quedas mais fortes achatam mais e levantam mais poeira
        float strength = Mathf.InverseLerp(minLandSpeed, minLandSpeed * 4f, fallSpeedBeforeLanding);

        PlaySound(landSFX);
        squash.Punch(-landSquash * Mathf.Lerp(0.5f, 1f, strength));
        GameFeel.Instance.Dust(GetFeetPosition(), Mathf.RoundToInt(Mathf.Lerp(4f, 12f, strength)), Mathf.Lerp(2.5f, 4.5f, strength), spriteRenderer);
        Vfx.Play("landing-dust", GetGroundPosition(), Mathf.Lerp(0.55f, 0.95f, strength), false, -1);
    }

    /// <summary>Bola de ferro: cada pouso solta uma onda de choque.</summary>
    private void PlayIronBallLanding()
    {
        PlaySound(groundPoundSFX);
        PrisonPostFX.Impact(0.6f);
        Vfx.Play("shockwave-ring", GetGroundPosition());
        Vfx.Play("landing-dust", GetGroundPosition(), 1f, false, -1);
        squash.Punch(-landSquash);
        GameFeel.Instance.Dust(GetFeetPosition(), 18, 6f, spriteRenderer);
        if (ScreenDamageFX.Instance != null) ScreenDamageFX.Instance.TriggerShake(0.15f, groundPoundShake * 0.8f);

        foreach (Collider2D hit in Physics2D.OverlapCircleAll(GetFeetPosition(), powerUpManager.Settings.ironBallRadius))
        {
            if (hit.TryGetComponent(out Obstacle obstacle)) obstacle.Crush(CurrentMoveSpeed);
        }
    }

    private void PlaySound(AudioClip clip)
    {
        if (AudioManager.Instance != null && clip != null) AudioManager.Instance.PlaySFX(clip);
    }

    /// <summary>
    /// Ponto do piso sob os pes: o pouso e detectado um pouco antes do contato, e o efeito pareceria flutuar.
    /// </summary>
    private Vector3 GetGroundPosition()
    {
        const float sink = 0.1f; // a base do desenho entra um pouco no piso

        Vector3 feet = GetFeetPosition();
        RaycastHit2D hit = Physics2D.Raycast(new Vector2(feet.x, transform.position.y), Vector2.down, 3f, groundLayer);
        if (hit.collider != null) feet.y = hit.point.y;
        feet.y -= sink;
        return feet;
    }

    private Vector3 GetFeetPosition()
    {
        float feetY = originalColliderOffset.y - originalColliderSize.y * 0.5f;
        return transform.position + new Vector3(originalColliderOffset.x, feetY, 0f);
    }

    /// <summary>
    /// Imobiliza o jogador enquanto o guarda executa a captura.
    /// </summary>
    public void BeginCaptured()
    {
        if (isCaptured) return;
        isCaptured = true;
        powerUpManager.EndAll();

        // Encerra ataque, slide, wall jump e piscar de invulnerabilidade em andamento
        StopAllCoroutines();
        ResetComboState();
        StopSlideImmediate();
        isInvulnerable = false;
        isWallJumping = false;
        isGroundPounding = false;

        if (spriteRenderer != null) spriteRenderer.enabled = true;
        if (animator != null) animator.speed = 0f;

        currentHealth = 0;
        if (HealthBarUI.Instance != null)
        {
            HealthBarUI.Instance.UpdateHealth(currentHealth, maxHealth);
        }
    }

    /// <summary>
    /// Volta a corrida depois da captura (item Reviver), num ponto seguro a partir de fromX.
    /// </summary>
    public void Revive(int health, float invulnerability, float fromX)
    {
        StopAllCoroutines();
        isCaptured = false;
        isInvulnerable = false;
        isWallJumping = false;
        isGroundPounding = false;
        isTouching = false;
        jumpBufferTimer = 0f;
        StopSlideImmediate();
        ResetComboState();

        Vector3 spot = FindSafeSpot(fromX);
        transform.position = spot;
        rb.simulated = true;
        rb.position = spot;
        rb.linearVelocity = Vector2.zero;

        if (animator != null) animator.speed = 1f;
        if (spriteRenderer != null) spriteRenderer.enabled = true;

        currentHealth = Mathf.Clamp(health, 1, maxHealth);
        if (HealthBarUI.Instance != null) HealthBarUI.Instance.UpdateHealth(currentHealth, maxHealth);
        MissionManager.ReportDamage();
        Vfx.Play("respawn-shimmer", GetFeetPosition(), 1.2f);

        StartCoroutine(InvulnerabilityRoutine(invulnerability));
    }

    /// <summary>
    /// Primeiro ponto a frente com piso, espaco para o corpo e caminho livre.
    /// </summary>
    private Vector3 FindSafeSpot(float fromX)
    {
        const float searchDistance = 70f;
        const float clearAhead = 8f;
        int solid = groundLayer.value | wallLayer.value;
        float feetOffset = originalColliderSize.y * 0.5f - originalColliderOffset.y;
        Vector3? fallback = null;

        for (float x = fromX; x < fromX + searchDistance; x += 1f)
        {
            // De dentro do piso para cima: o primeiro contorno e o topo do chao, o seguinte e o teto
            RaycastHit2D floor = Physics2D.Raycast(new Vector2(x, -1f), Vector2.up, 10f, solid);
            if (floor.collider == null) continue;

            float floorY = floor.point.y;
            RaycastHit2D ceiling = Physics2D.Raycast(new Vector2(x, floorY + 0.1f), Vector2.up, 3.4f, solid);
            if (ceiling.collider != null) continue;

            Vector2 low = new Vector2(x - 1f, floorY + 0.4f);
            Vector2 high = new Vector2(x - 1f, floorY + 1.6f);
            if (Physics2D.Raycast(low, Vector2.right, clearAhead + 1f, solid).collider != null) continue;
            if (Physics2D.Raycast(high, Vector2.right, clearAhead + 1f, solid).collider != null) continue;

            Vector3 spot = new Vector3(x, floorY + feetOffset + 0.05f, transform.position.z);
            if (fallback == null) fallback = spot;

            bool blocked = false;
            foreach (Collider2D hit in Physics2D.OverlapAreaAll(new Vector2(x - 1.5f, floorY + 0.1f), new Vector2(x + clearAhead, floorY + 3f)))
            {
                if (hit.GetComponent<Obstacle>() != null) blocked = true;
            }

            if (!blocked) return spot;
        }

        // Nenhum ponto sem inimigos: a invulnerabilidade protege
        return fallback ?? transform.position;
    }

    /// <summary>
    /// Distancia dos pes ate o chao logo abaixo (0 se ja estiver no chao ou sobre um buraco).
    /// </summary>
    public float GetDistanceToGround()
    {
        if (isGrounded) return 0f;

        // Parte do centro do corpo: o groundCheck pode estar dentro do piso e o raio nao o detectaria
        RaycastHit2D hit = Physics2D.Raycast(transform.position, Vector2.down, 20f, groundLayer);
        if (hit.collider == null) return 0f;

        float feetOffset = (originalColliderSize.y * 0.5f - originalColliderOffset.y) * transform.lossyScale.y;
        return Mathf.Max(0f, hit.distance - feetOffset);
    }

    /// <summary>
    /// Derrota imediata quando a tela engole o jogador (ignora vidas e invulnerabilidade).
    /// </summary>
    public void DieSwallowedByScreen()
    {
        currentHealth = 0;

        if (HealthBarUI.Instance != null)
        {
            HealthBarUI.Instance.UpdateHealth(currentHealth, maxHealth);
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.GameOver();
        }
    }

    private IEnumerator InvulnerabilityRoutine(float duration = -1f)
    {
        if (duration < 0f) duration = invulnerabilityDuration;
        isInvulnerable = true;
        float elapsed = 0f;
        float flashInterval = 0.1f;

        while (elapsed < duration)
        {
            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = !spriteRenderer.enabled;
            }
            yield return new WaitForSeconds(flashInterval);
            elapsed += flashInterval;
        }

        if (spriteRenderer != null) spriteRenderer.enabled = true;
        isInvulnerable = false;
    }

    private void RequestJump()
    {
        if (isGroundPounding) return;
        jumpBufferTimer = jumpBufferDuration;
    }

    private void ProcessBufferedJump()
    {
        if (jumpBufferTimer > 0f)
        {
            jumpBufferTimer -= Time.deltaTime;

            if (isWallSliding || (isTouchingWall && !isGrounded))
            {
                jumpBufferTimer = 0f;
                StartCoroutine(WallJumpRoutine());
                return;
            }

            if (isGrounded)
            {
                jumpBufferTimer = 0f;
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, calculatedInitialJumpVelocity);
                PlayJumpFeedback();
            }
        }
    }

    private IEnumerator WallJumpRoutine()
    {
        isWallJumping = true;
        isWallSliding = false;
        MissionManager.Report(MissionType.WallJumps);

        if (animator != null && existingAnimatorParams.Contains(wallJumpTriggerHash))
        {
            animator.SetTrigger(wallJumpTriggerHash);
        }

        rb.linearVelocity = wallJumpForce;
        PlayJumpFeedback();
        yield return new WaitForSeconds(wallJumpDuration);
        isWallJumping = false;
    }

    public void TriggerGroundPoundImpact()
    {
        isGroundPounding = false;
        if (animator != null && existingAnimatorParams.Contains(groundPoundImpactHash))
        {
            animator.SetTrigger(groundPoundImpactHash);
        }

        PlaySound(groundPoundSFX);
        PrisonPostFX.Impact(1f);
        Vfx.Play("ground-slam", GetGroundPosition());
        squash.Punch(-0.4f);
        GameFeel.Instance.Dust(GetFeetPosition(), 18, 6f, spriteRenderer);
        GameFeel.Instance.HitStop(groundPoundHitStop);
        if (ScreenDamageFX.Instance != null) ScreenDamageFX.Instance.TriggerShake(0.2f, groundPoundShake);

        DefeatEnemiesAround();
    }

    /// <summary>
    /// Onda de choque do ground pound: derrota os inimigos que estao perto do ponto de impacto.
    /// </summary>
    private void DefeatEnemiesAround()
    {
        if (groundPoundRadius <= 0f) return;

        foreach (Collider2D hit in Physics2D.OverlapCircleAll(GetFeetPosition(), groundPoundRadius))
        {
            if (!hit.CompareTag("Enemy")) continue;

            Health enemyHealth = hit.GetComponent<Health>();
            if (enemyHealth != null) enemyHealth.TakeDamage(999, DeathType.Stomp);
        }
    }

    public void Bounce()
    {
        isGroundPounding = false;
        squash.Punch(jumpStretch);
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, calculatedBounceVelocity);
    }

    private void UpdateProgressiveSpeed()
    {
        if (GameManager.Instance != null)
        {
            if (!GameManager.Instance.IsGameStarted || GameManager.Instance.IsGameOver) return;
        }

        if (currentRunSpeed < maxRunSpeed)
        {
            currentRunSpeed = Mathf.MoveTowards(currentRunSpeed, maxRunSpeed, speedIncreaseRate * Time.deltaTime);
        }
    }

    private void ApplyFallGravity()
    {
        if (isGroundPounding || isGrounded || isWallSliding) return;

        if (rb.linearVelocity.y < 0f)
        {
            rb.linearVelocity += Vector2.up * Physics2D.gravity.y * (fallMultiplier - 1f) * Time.fixedDeltaTime;
            rb.linearVelocity += Vector2.down * powerUpManager.ExtraFallGravity * Time.fixedDeltaTime;
        }
    }

    private bool IsPointerOverUI(int touchFingerId = -1)
    {
        if (EventSystem.current == null) return false;

        if (touchFingerId >= 0)
        {
            return EventSystem.current.IsPointerOverGameObject(touchFingerId);
        }

        return EventSystem.current.IsPointerOverGameObject();
    }

    private void HandleInputLifecycle()
    {
        if (GameManager.Instance != null && (!GameManager.Instance.IsGameStarted || GameManager.Instance.IsGameOver))
        {
            return;
        }

        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            RequestJump();
        }

        if (Touch.activeTouches.Count > 0)
        {
            Touch touch = Touch.activeTouches[0];

            if (touch.phase == UnityEngine.InputSystem.TouchPhase.Began)
            {
                if (IsPointerOverUI(touch.touchId))
                {
                    touchBeganOverUI = true;
                    return;
                }

                touchBeganOverUI = false;
                startTouchPos = touch.screenPosition;
                isTouching = true;
                gestureConsumed = false;
            }
            else if (!touchBeganOverUI)
            {
                if (touch.phase == UnityEngine.InputSystem.TouchPhase.Moved || touch.phase == UnityEngine.InputSystem.TouchPhase.Stationary)
                {
                    CheckInstantGesture(touch.screenPosition);
                }
                else if (touch.phase == UnityEngine.InputSystem.TouchPhase.Ended || touch.phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                {
                    FinalizeTouch(touch.screenPosition);
                }
            }

            return;
        }

        if (Mouse.current != null)
        {
            if (Mouse.current.leftButton.wasPressedThisFrame)
            {
                if (IsPointerOverUI())
                {
                    touchBeganOverUI = true;
                    return;
                }

                touchBeganOverUI = false;
                startTouchPos = Mouse.current.position.ReadValue();
                isTouching = true;
                gestureConsumed = false;
            }
            else if (!touchBeganOverUI)
            {
                if (Mouse.current.leftButton.isPressed && isTouching)
                {
                    CheckInstantGesture(Mouse.current.position.ReadValue());
                }
                else if (Mouse.current.leftButton.wasReleasedThisFrame && isTouching)
                {
                    FinalizeTouch(Mouse.current.position.ReadValue());
                }
            }
        }
    }

    private void CheckInstantGesture(Vector2 currentPos)
    {
        if (gestureConsumed || isGroundPounding) return;

        float deltaY = currentPos.y - startTouchPos.y;

        if (deltaY >= minSwipeDistance)
        {
            gestureConsumed = true;
            RequestJump();
        }
        else if (deltaY <= -minSwipeDistance)
        {
            gestureConsumed = true;
            if (isGrounded)
            {
                StartSlide();
            }
            else
            {
                ExecuteGroundPound();
            }
        }
    }

    private void FinalizeTouch(Vector2 endPos)
    {
        isTouching = false;

        if (!gestureConsumed)
        {
            float deltaY = endPos.y - startTouchPos.y;
            if (Mathf.Abs(deltaY) < minSwipeDistance)
            {
                RegisterAttackInput();
            }
        }
    }

    public void RegisterAttackInput()
    {
        if (isGroundPounding || isCaptured) return;
        if (!isGrounded && !canAttackInAir) return;

        if (comboStep == 0)
        {
            currentComboCoroutine = StartCoroutine(ComboSequenceRoutine());
        }
        else if (comboStep == 1 && canCombo)
        {
            bufferNextAttack = true;
        }
    }

    private void PlayPunchSound()
    {
        if (AudioManager.Instance != null && punchSFX != null)
        {
            AudioManager.Instance.PlaySFX(punchSFX, Random.Range(0.95f, 1.08f));
        }
    }

    private IEnumerator ComboSequenceRoutine()
    {
        comboStep = 1;
        bufferNextAttack = false;
        canCombo = true;

        // Dispara o som no momento em que o 1º golpe é iniciado
        PlayPunchSound();

        if (animator != null && existingAnimatorParams.Contains(attack1TriggerHash))
        {
            animator.ResetTrigger(attack2TriggerHash);
            animator.SetTrigger(attack1TriggerHash);
        }

        if (attackHitboxObject != null) attackHitboxObject.SetActive(true);

        float timer = 0f;
        while (timer < attackStepDuration)
        {
            timer += Time.deltaTime;
            yield return null;
        }

        if (!bufferNextAttack && comboWindowGraceTime > 0f)
        {
            if (attackHitboxObject != null) attackHitboxObject.SetActive(false);

            float graceTimer = 0f;
            while (graceTimer < comboWindowGraceTime && !bufferNextAttack)
            {
                graceTimer += Time.deltaTime;
                yield return null;
            }
        }

        if (bufferNextAttack)
        {
            comboStep = 2;
            canCombo = false;
            bufferNextAttack = false;

            // Dispara o som no momento em que o 2º golpe é iniciado
            PlayPunchSound();

            if (animator != null && existingAnimatorParams.Contains(attack2TriggerHash))
            {
                animator.ResetTrigger(attack1TriggerHash);
                animator.SetTrigger(attack2TriggerHash);
            }

            if (attackHitboxObject != null)
            {
                // Religa a hitbox: se continuasse ativa, nao acertaria de novo quem ja estava dentro dela
                attackHitboxObject.SetActive(false);
                attackHitboxObject.SetActive(true);
            }

            timer = 0f;
            while (timer < attackStepDuration)
            {
                timer += Time.deltaTime;
                yield return null;
            }
        }

        ResetComboState();
    }

    private void ResetComboState()
    {
        if (attackHitboxObject != null) attackHitboxObject.SetActive(false);
        comboStep = 0;
        canCombo = false;
        bufferNextAttack = false;
        currentComboCoroutine = null;
    }

    private void ExecuteGroundPound()
    {
        if (isGroundPounding) return;

        isGroundPounding = true;

        if (currentComboCoroutine != null)
        {
            StopCoroutine(currentComboCoroutine);
        }
        ResetComboState();

        if (isSliding)
        {
            StopSlideImmediate();
        }

        rb.linearVelocity = new Vector2(currentRunSpeed, -groundPoundForce);
    }

    private void StartSlide()
    {
        if (isSliding || isGroundPounding) return;
        StartCoroutine(SlideRoutine());
    }

    private IEnumerator SlideRoutine()
    {
        isSliding = true;

        // Inicia o áudio do slide usando o volume do SFX configurado no AudioManager
        if (slideAudioSource != null && slideSFX != null)
        {
            float sfxVol = (AudioManager.Instance != null) ? AudioManager.Instance.SFXVolume : 1f;
            slideAudioSource.clip = slideSFX;
            slideAudioSource.volume = sfxVol;
            slideAudioSource.Play();
        }

        if (capsuleCollider != null)
        {
            capsuleCollider.size = new Vector2(originalColliderSize.x, originalColliderSize.y * 0.5f);
            capsuleCollider.offset = new Vector2(originalColliderOffset.x, originalColliderOffset.y - (originalColliderSize.y * 0.25f));
        }

        // Aguarda exatamente o tempo configurado para o slide
        yield return new WaitForSeconds(slideDuration);

        // Interrompe o som do slide sincronizado com o fim do slide
        StopSlideImmediate();
    }

    private void StopSlideImmediate()
    {
        if (slideAudioSource != null && slideAudioSource.isPlaying)
        {
            slideAudioSource.Stop();
        }

        ResetCollider();
        isSliding = false;
    }

    private void ResetCollider()
    {
        if (capsuleCollider != null)
        {
            capsuleCollider.size = originalColliderSize;
            capsuleCollider.offset = originalColliderOffset;
        }
    }

    private void CacheAnimatorParameters()
    {
        existingAnimatorParams.Clear();
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter param in animator.parameters)
            {
                existingAnimatorParams.Add(param.nameHash);
            }
        }
    }

    private void UpdateAnimator()
    {
        if (animator == null) return;

        if (existingAnimatorParams.Contains(isGroundedHash))
            animator.SetBool(isGroundedHash, isGrounded);

        if (existingAnimatorParams.Contains(isSlidingHash))
            animator.SetBool(isSlidingHash, isSliding);

        if (existingAnimatorParams.Contains(isGroundPoundingHash))
            animator.SetBool(isGroundPoundingHash, isGroundPounding);

        if (existingAnimatorParams.Contains(isWallSlidingHash))
            animator.SetBool(isWallSlidingHash, isWallSliding);

        if (existingAnimatorParams.Contains(animSpeedHash) && initialRunSpeed > 0f)
        {
            float normalizedSpeedRatio = currentRunSpeed / initialRunSpeed;
            animator.SetFloat(animSpeedHash, normalizedSpeedRatio);
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (groundCheck != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
        }

        if (wallCheck != null)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawWireSphere(wallCheck.position, wallCheckRadius);
        }
    }
}