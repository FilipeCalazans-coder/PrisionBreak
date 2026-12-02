using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Controla o guarda perseguidor.
/// Corre atras do jogador pelo chao, pulando e escalando o que encontra: ganha terreno quando ele erra (dano ou travamento)
/// e perde terreno quando ele corre limpo ou derrota inimigos, ate sair da tela e ser despistado.
/// Na ultima vida, errar com o guarda na cola resulta em captura.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class PursuerGuard : MonoBehaviour
{
    public static PursuerGuard Instance;

    [Header("Referencias")]
    [Tooltip("Transform do jogador a ser perseguido.")]
    [SerializeField] private Transform playerTransform;
    [Tooltip("Animator do guarda para trocar as animacoes.")]
    [SerializeField] private Animator animator;
    [Tooltip("SpriteRenderer do guarda para visualizacao.")]
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Header("Configuracoes de Distancia")]
    [Tooltip("Distancia em que o guarda se posiciona ao entrar em cena no primeiro erro.")]
    [SerializeField] private float followDistanceX = 2.5f;
    [Tooltip("Distancia minima: o mais perto que ele chega sem ser para capturar.")]
    [SerializeField] private float closestDistanceX = 6f;
    [Tooltip("Distancia horizontal quando o guarda esta escondido fora da tela.")]
    [SerializeField] private float hiddenDistanceX = 14f;
    [Tooltip("Velocidade normal de transicao (aproximar/recuar).")]
    [SerializeField] private float transitionSpeed = 5f;
    [Tooltip("Velocidade com que o guarda avanca para cima do jogador preso na parede.")]
    [SerializeField] private float rushSpeedWhenStuck = 5.5f;

    [Header("Deteccao de Travamento no Eixo X")]
    [Tooltip("Velocidade minima de avanco horizontal para considerar que o jogador esta correndo.")]
    [SerializeField] private float minRunSpeedThreshold = 0.5f;
    [Tooltip("Tempo em segundos que o jogador pode ficar preso antes do guarda avancar.")]
    [SerializeField] private float stuckTimeThreshold = 0.2f;
    [Tooltip("Tempo travado para o guarda entrar em cena (so na ultima vida).")]
    [SerializeField] private float stuckSummonTime = 0.6f;

    [Header("Captura")]
    [Tooltip("Distancia em que o guarda da o bote no jogador travado.")]
    [SerializeField] private float lungeTriggerDistance = 5f;

    [Tooltip("Velocidade com que ele corre ate a distancia do bote quando captura de longe ou de fora da tela.")]
    [SerializeField] private float captureRunSpeed = 24f;
    [Tooltip("Duracao do bote ate alcancar o jogador (segundos).")]
    [SerializeField] private float lungeDuration = 0.28f;
    [Tooltip("Altura do arco do bote.")]
    [SerializeField] private float lungeHeight = 0.8f;
    [Tooltip("Distancia horizontal entre os dois quando o guarda agarra o jogador.")]
    [SerializeField] private float grabOffsetX = 1.7f;
    [Tooltip("Pausa com o jogador agarrado antes da tela de Game Over (segundos).")]
    [SerializeField] private float grabHoldDuration = 0.8f;
    [Tooltip("Forca do tremor de tela ao agarrar.")]
    [SerializeField] private float grabShakeMagnitude = 0.5f;

    [Header("Sons do Guarda (opcionais)")]
    [Tooltip("Som ao entrar em cena.")]
    [SerializeField] private AudioClip alertSFX;
    private const float AlertDelay = 0.25f;
    [Tooltip("Som ao agarrar o jogador.")]
    [SerializeField] private AudioClip grabSFX;

    [Header("Ganho e Perda de Terreno")]
    [Tooltip("Quanto o guarda se aproxima a cada dano sofrido pelo jogador.")]
    [SerializeField] private float mistakeGain = 3f;
    [Tooltip("Tempo sem erros antes do guarda comecar a ficar para tras (segundos).")]
    [SerializeField] private float cleanRunDelay = 2f;
    [Tooltip("Velocidade com que ele fica para tras enquanto o jogador corre sem errar.")]
    [SerializeField] private float cleanRunLossSpeed = 0.8f;
    [Tooltip("Quanto o guarda recua a cada inimigo derrotado.")]
    [SerializeField] private float enemyDefeatedLoss = 2f;
    [Tooltip("Cada volta do guarda multiplica as perdas acima por este valor: fica mais dificil despista-lo.")]
    [Range(0.3f, 1f)]
    [SerializeField] private float persistenceFactor = 0.8f;
    [Header("Algemas (risco enquanto ele persegue)")]
    [Tooltip("Segundos ate o guarda alcancar o jogador colado nele.")]
    [SerializeField] private float gripTimeClose = 7f;
    [Tooltip("Segundos ate alcancar com o guarda na borda da tela.")]
    [SerializeField] private float gripTimeFar = 16f;
    [Tooltip("Aviso antes do bote (segundos).")]
    [SerializeField] private float strikeWarning = 0.9f;
    [Tooltip("Distancia de onde ele parte para a investida.")]
    [SerializeField] private float strikeDistance = 5.5f;
    [Tooltip("Velocidade da investida alem da corrida do jogador.")]
    [SerializeField] private float dashSpeedBonus = 12f;
    [Tooltip("Alcance maximo da investida.")]
    [SerializeField] private float dashMaxDistance = 12f;
    [Tooltip("Tempo atordoado depois de errar a investida (segundos).")]
    [SerializeField] private float missStun = 1.2f;
    [Tooltip("Tempo parado depois de acertar (segundos).")]
    [SerializeField] private float hitStun = 0.5f;
    [Tooltip("Quanto da barra cada inimigo derrotado esvazia.")]
    [Range(0f, 1f)]
    [SerializeField] private float enemyGripRelief = 0.25f;
    [Tooltip("Moedas por despistar o guarda logo (cai ate o minimo com o tempo).")]
    [SerializeField] private Vector2Int escapeReward = new Vector2Int(10, 50);
    [Tooltip("Perseguicao a partir da qual a recompensa e a minima (segundos).")]
    [SerializeField] private float escapeRewardTime = 25f;

    [Tooltip("Na ultima vida, um erro com o guarda despistado traz ele de volta em vez de encerrar a partida.")]
    [SerializeField] private bool allowSecondChance = false;

    // Componentes internos
    private Rigidbody2D rb;


    // Variaveis de controle e estado
    private bool isPursuing = false;
    private float currentDistanceX;
    private float targetDistanceX;
    private float cleanTimer = 0f;
    private float lossMultiplier = 1f;
    private int pursuitCount = 0;
    private Camera mainCamera;
    private float lastPlayerPositionX;
    private float stuckTimer = 0f;
    private bool isPlayerStuckOnWall = false;
    private float frameDeltaX;
    private bool isFrozen;
    private PlayerController playerController;

    private bool isCatching = false;
    private float grip;
    private bool striking;
    private float pursuitTime;
    private VfxInstance warning;
    private VfxInstance stars;

    public bool IsPursuing => isPursuing;

    /// <summary>De 0 a 1: cheia, o guarda da o bote e tira uma vida.</summary>
    public float Grip => grip;

    /// <summary>O bote foi anunciado e vai acontecer.</summary>
    public bool IsStriking => striking;

    /// <summary>Investidas que acertaram e que o jogador desviou nesta partida.</summary>
    public int StrikeHits { get; private set; }
    public int StrikeMisses { get; private set; }

    /// <summary>
    /// Perigo de 0 (fora da tela) a 1 (colado no jogador ou capturando).
    /// </summary>
    public float ThreatLevel
    {
        get
        {
            if (isCatching) return 1f;
            if (!isPursuing || playerTransform == null) return 0f;
            return Mathf.InverseLerp(GetOffscreenDistance(), closestDistanceX, currentDistanceX);
        }
    }

    /// <summary>
    /// Na ultima vida (1 restante) o guarda passa a poder capturar o jogador.
    /// </summary>
    private bool PlayerIsOnLastLife()
    {
        if (playerController == null && playerTransform != null)
        {
            playerController = playerTransform.GetComponent<PlayerController>();
        }

        return playerController == null || playerController.CurrentHealth <= 1;
    }

    private void Awake()
    {
        // Garante que exista apenas uma instancia deste componente
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        rb = GetComponent<Rigidbody2D>();
        MeasureBody();
        currentDistanceX = hiddenDistanceX;
        targetDistanceX = hiddenDistanceX;

        // O guarda se move por codigo: nao precisa de fisica nem deve empurrar o jogador/objetos
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.linearVelocity = Vector2.zero;
        GetComponent<Collider2D>().isTrigger = true;

        // Desativa fisica e visual enquanto o guarda nao estiver ativo
        rb.simulated = false;
        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = false;
        }
    }

    private void Start()
    {
        // Busca o jogador caso nao tenha sido associado no Inspector
        if (playerTransform == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                playerTransform = playerObj.transform;
            }
        }

        if (playerTransform != null)
        {
            playerController = playerTransform.GetComponent<PlayerController>();
            lastPlayerPositionX = playerTransform.position.x;
            transform.position = new Vector3(playerTransform.position.x - hiddenDistanceX, playerTransform.position.y, transform.position.z);
            PlaceOnGround();
        }
    }

    private void Update()
    {
        // Durante a captura quem move o guarda e a CatchRoutine
        if (playerTransform == null || isCatching) return;

        // Fora da partida (menu/reposicionamento inicial) nao ha perseguicao
        if (GameManager.Instance != null && (!GameManager.Instance.IsGameStarted || GameManager.Instance.IsGameOver))
        {
            lastPlayerPositionX = playerTransform.position.x;
            stuckTimer = 0f;
            isPlayerStuckOnWall = false;
            return;
        }

        if (Time.deltaTime <= 0f) return;

        // 2. Verifica se o jogador parou de se mover no eixo X (bateu na parede)
        CheckIfPlayerIsStuck();

        // 3. Correndo limpo, o guarda vai perdendo terreno ate ser despistado
        UpdateLostGround();

        // 4. Atualiza a distancia horizontal
        if (!striking) UpdateDistanceAndApproach();
        UpdateGrip();

        // 5. Corre atras do jogador e checa captura
        if (rb.simulated && !striking)
        {
            Run(Time.deltaTime);
            CheckCatchCondition();
        }
    }

    /// <summary>
    /// Mede o deslocamento horizontal do jogador para detectar paradas e colisoes em paredes.
    /// </summary>
    private void CheckIfPlayerIsStuck()
    {
        // Calcula a velocidade horizontal real do jogador em relacao ao ultimo frame
        float deltaX = playerTransform.position.x - lastPlayerPositionX;
        frameDeltaX = deltaX;
        float horizontalSpeed = deltaX / Mathf.Max(0.0001f, Time.deltaTime);
        lastPlayerPositionX = playerTransform.position.x;

        // O wall jump recua de proposito: nao conta como travado
        bool isWallJumping = playerController != null && playerController.IsWallJumping;

        // Se o jogador esta se movendo abaixo da velocidade minima de corrida esperada
        if (!isWallJumping && horizontalSpeed < minRunSpeedThreshold)
        {
            stuckTimer += Time.deltaTime;

            // Se o tempo travado ultrapassar o limite, consideramos que ele bateu na parede
            if (stuckTimer >= stuckTimeThreshold)
            {
                isPlayerStuckOnWall = true;

                // Se o guarda ainda nao estava em perseguicao, ele so entra em acao na ultima vida
                // (e nao reconhece o jogador disfarcado, nem reage com o tempo parado)
                bool unaware = PowerUpManager.Instance != null && (PowerUpManager.Instance.IsDisguised || PowerUpManager.Instance.IsTimeStopped);
                if (!isPursuing && !unaware && stuckTimer >= stuckSummonTime && PlayerIsOnLastLife())
                {
                    BeginPursuit(followDistanceX);
                }
            }
        }
        else
        {
            // O jogador voltou a correr para a frente
            stuckTimer = 0f;
            isPlayerStuckOnWall = false;
        }
    }

    /// <summary>
    /// Ajusta a aproximacao do guarda com base na movimentacao do jogador.
    /// </summary>
    private void UpdateDistanceAndApproach()
    {
        if (UpdateFrozen()) return;

        if (isPursuing)
        {
            if (isPlayerStuckOnWall)
            {
                // Travado: o guarda corre ate ele. So chega a agarrar na ultima vida; antes disso, encosta e espera
                float limit = PlayerIsOnLastLife() ? 0f : closestDistanceX;
                if (currentDistanceX > limit)
                {
                    currentDistanceX = Mathf.MoveTowards(currentDistanceX, limit, (rushSpeedWhenStuck + GetScrollSpeed()) * Time.deltaTime);
                }

                targetDistanceX = Mathf.Min(targetDistanceX, Mathf.Max(currentDistanceX, closestDistanceX));
            }
            else
            {
                currentDistanceX = Mathf.MoveTowards(currentDistanceX, targetDistanceX, transitionSpeed * Time.deltaTime);
            }
        }
        else
        {
            // Guarda em retirada para fora da tela
            float hideDistance = GetHideDistance();
            currentDistanceX = Mathf.MoveTowards(currentDistanceX, hideDistance, transitionSpeed * Time.deltaTime);

            if (currentDistanceX >= hideDistance - 0.5f)
            {
                if (rb.simulated) rb.simulated = false;
                if (spriteRenderer != null && spriteRenderer.enabled) spriteRenderer.enabled = false;
            }
        }
    }

    /// <summary>
    /// Tempo parado: o guarda fica imovel no mundo e o jogador se afasta dele.
    /// </summary>
    private bool UpdateFrozen()
    {
        bool frozen = PowerUpManager.TimeIsStopped;
        if (frozen != isFrozen)
        {
            isFrozen = frozen;
            if (animator != null) animator.speed = frozen ? 0f : 1f;
        }

        if (!frozen || !rb.simulated) return false;

        currentDistanceX = Mathf.Max(0f, currentDistanceX + frameDeltaX);
        targetDistanceX = Mathf.Max(targetDistanceX, currentDistanceX);

        if (currentDistanceX >= GetHideDistance()) StopPursuit();
        return true;
    }

    #region CORRIDA

    private const float Gravity = 45f;
    private const float ClimbSpeed = 9f;
    private const float MaxObstacle = 7f;

    private float velocityY;
    private bool grounded;
    private float feetOffset = 1.3f;
    private Vector3 baseScale = Vector3.one;
    private float halfWidth = 0.7f;
    private float bodyHeight = 2.2f;

    private static int SolidMask => LayerMask.GetMask("Ground", "Wall");
    private static int GroundMask => LayerMask.GetMask("Ground");

    private float Feet => transform.position.y - feetOffset;

    private void MeasureBody()
    {
        baseScale = transform.localScale;
        CapsuleCollider2D capsule = GetComponent<CapsuleCollider2D>();
        if (capsule == null) return;

        Vector3 scale = transform.lossyScale;
        feetOffset = -(capsule.offset.y - capsule.size.y * 0.5f) * scale.y;

        // Apoia pelos pes desenhados: a base do colisor fica abaixo deles e o guarda pareceria flutuar
        Sprite drawing = spriteRenderer != null ? spriteRenderer.sprite : null;
        if (drawing != null) feetOffset = -drawing.bounds.min.y * scale.y;
        bodyHeight = capsule.size.y * scale.y * 0.9f;
        // O desenho correndo e largo: para bater em paredes vale o tronco
        halfWidth = capsule.size.x * scale.x * 0.25f;
    }

    /// <summary>
    /// Poe o guarda de pe no chao, na distancia atual do jogador.
    /// </summary>
    private void PlaceOnGround()
    {
        if (playerTransform == null) return;

        crouching = false;
        float x = playerTransform.position.x - currentDistanceX;
        float feet = FindFloor(x, playerTransform.position.y + 4f);
        if (float.IsNaN(feet)) feet = playerTransform.position.y - 1f;

        transform.position = new Vector3(x, feet + feetOffset, transform.position.z);
        velocityY = 0f;
        grounded = true;
    }

    private const float Skin = 0.03f;

    // Abaixado ele passa por vaos de 2 de altura, como o jogador
    private const float CrouchHeight = 1.6f;
    private const float StuckTeleport = 1.2f;

    private bool crouching;
    private float stuckTime;

    private float Height => crouching ? CrouchHeight : bodyHeight;

    private Vector2 BodySize => new Vector2(halfWidth * 2f, Height - 0.1f);

    private Vector2 BodyCenter(float x, float feet) => new Vector2(x, feet + 0.05f + Height * 0.5f);

    // Varre o corpo inteiro numa direcao: devolve a distancia livre (ou a pedida, se nada bloquear)
    private float Sweep(float x, float feet, Vector2 direction, float distance, int mask)
    {
        float nearest = NearestHit(Physics2D.BoxCastAll(BodyCenter(x, feet), BodySize, 0f, direction, distance + Skin, mask), -direction, out _);
        return float.IsNaN(nearest) ? distance : Mathf.Max(0f, nearest - Skin);
    }

    // Primeiro contato de verdade: ignora o que ja estava encostado no inicio e superficies viradas para o outro lado
    private static float NearestHit(RaycastHit2D[] hits, Vector2 facing, out float pointY)
    {
        float best = float.NaN;
        pointY = float.NaN;
        foreach (RaycastHit2D hit in hits)
        {
            if (hit.distance <= 0f || Vector2.Dot(hit.normal, facing) < 0.5f) continue;
            if (float.IsNaN(best) || hit.distance < best)
            {
                best = hit.distance;
                pointY = hit.point.y;
            }
        }
        return best;
    }

    // Chao sob os pes, procurando de um pouco acima deles (NaN se nao houver)
    private float GroundUnder(float x, float feet, float depth)
    {
        RaycastHit2D[] hits = Physics2D.BoxCastAll(new Vector2(x, feet + 0.35f), new Vector2(halfWidth * 1.6f, 0.1f), 0f, Vector2.down, depth + 0.35f, GroundMask);
        NearestHit(hits, Vector2.up, out float top);
        return top;
    }

    /// <summary>
    /// Corre pelo chao ate a distancia desejada: pula obstaculos, escala paredes e cai em buracos.
    /// </summary>
    private void Run(float dt)
    {
        if (dt <= 0f || playerTransform == null) return;

        float x = transform.position.x;
        float feet = Feet;
        float targetX = playerTransform.position.x - currentDistanceX;
        float runSpeed = playerController != null ? playerController.CurrentMoveSpeed : 10f;

        // Atras do ponto desejado corre mais que o jogador para recuperar; a frente, freia
        float dx = targetX - x;
        float maxStep = (runSpeed + (Mathf.Abs(dx) > 4f ? 30f : 12f)) * dt;
        float step = Mathf.Clamp(dx, -maxStep, maxStep);

        // Parede a frente: encosta nela. Se o que bloqueia e um teto baixo, passa abaixado
        bool blocked = false;
        bool wasCrouching = crouching;
        crouching = false;
        if (step > 0f)
        {
            float free = Sweep(x, feet, Vector2.right, step, SolidMask);
            if (free < step - 0.001f && grounded)
            {
                crouching = true;
                float low = Sweep(x, feet, Vector2.right, step, SolidMask);
                if (low > free) free = low;
                else crouching = false;
            }
            blocked = free < step - 0.001f;
            step = free;
        }

        // Continua abaixado enquanto houver teto baixo em cima
        if (!crouching && wasCrouching && grounded && Sweep(x + step, feet, Vector2.up, bodyHeight - CrouchHeight, GroundMask) < bodyHeight - CrouchHeight) crouching = true;
        x += step;

        // Preso longe da vista: reaparece no chao atras do jogador
        stuckTime = dx > 1f && step < dx * 0.05f ? stuckTime + dt : 0f;
        if (stuckTime > StuckTeleport && !IsOnScreen(x))
        {
            stuckTime = 0f;
            PlaceOnGround();
            return;
        }

        if (grounded)
        {
            // Obstaculo logo a frente: pula na altura certa para passar
            float look = halfWidth + Mathf.Max(1.2f, runSpeed * 0.2f);
            float obstacle = ObstacleHeight(x, feet, look);
            if ((obstacle > 0.35f || blocked) && !crouching && CanClear(x, feet, Mathf.Max(obstacle, 1f)))
            {
                velocityY = Mathf.Sqrt(2f * Gravity * (Mathf.Max(obstacle, 1f) + 0.6f));
                grounded = false;
            }
            else
            {
                float ground = GroundUnder(x, feet, 1.2f);
                if (float.IsNaN(ground)) grounded = false;
                else feet = ground;
            }
        }

        if (!grounded)
        {
            // Encostado numa parede no ar: escala, se houver espaco para passar por cima dela
            if (blocked && velocityY < ClimbSpeed && CanClear(x, feet, ObstacleHeight(x, feet, halfWidth + 0.3f))) velocityY = ClimbSpeed;

            velocityY -= Gravity * dt;
            float move = velocityY * dt;

            if (move > 0f)
            {
                float free = Sweep(x, feet, Vector2.up, move, GroundMask);
                if (free < move) velocityY = 0f;
                feet += free;
            }
            else
            {
                float ground = GroundUnder(x, feet, -move);
                if (!float.IsNaN(ground) && ground <= feet + 0.05f)
                {
                    feet = ground;
                    velocityY = 0f;
                    grounded = true;
                }
                else feet += move;
            }

            // Caiu fora do mapa: volta para o chao perto do jogador
            if (feet < playerTransform.position.y - 20f)
            {
                PlaceOnGround();
                return;
            }
        }

        transform.position = new Vector3(x, feet + feetOffset, transform.position.z);
        if (!striking) transform.localScale = new Vector3(baseScale.x, baseScale.y * (crouching ? 0.78f : 1f), baseScale.z);
    }

    private bool IsOnScreen(float x)
    {
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null) return true;
        float half = mainCamera.orthographicSize * mainCamera.aspect;
        return Mathf.Abs(x - mainCamera.transform.position.x) < half + halfWidth * 2f;
    }

    // Ha espaco sob o teto para subir ate o topo do obstaculo com o corpo inteiro?
    private bool CanClear(float x, float feet, float height)
    {
        if (height >= MaxObstacle) return false;
        float room = Sweep(x, feet, Vector2.up, height + 0.3f, GroundMask);
        return room >= height + 0.25f;
    }

    // Piso numa coluna. Se a busca comeca dentro do terreno, o raio acha a borda de baixo (virada para baixo):
    // entao recomeca mais acima. Fica abaixo do teto das fases (que vai de 12 a 16)
    private static float FindFloor(float x, float fromY)
    {
        for (float start = Mathf.Min(fromY, 11.5f); start <= 11.5f; start += 2.5f)
        {
            RaycastHit2D hit = Physics2D.Raycast(new Vector2(x, start), Vector2.down, 40f, GroundMask);
            if (hit.collider != null && hit.distance > 0f && hit.normal.y > 0.5f) return hit.point.y;
        }
        return float.NaN;
    }

    // Altura do que esta logo a frente (0 se o caminho esta livre)
    private float ObstacleHeight(float x, float feet, float reach)
    {
        if (Physics2D.Raycast(new Vector2(x, feet + 0.3f), Vector2.right, reach, SolidMask).collider == null) return 0f;

        for (float h = 0.8f; h <= MaxObstacle; h += 0.5f)
        {
            if (Physics2D.Raycast(new Vector2(x, feet + h), Vector2.right, reach, SolidMask).collider == null) return h;
        }
        return MaxObstacle;
    }

    #endregion

    /// <summary>
    /// Checa se o guarda alcancou o jogador para disparar a captura.
    /// </summary>
    private void CheckCatchCondition()
    {
        // So da o bote se o jogador estiver travado; correndo, o guarda apenas o segue
        if (!isPursuing || !isPlayerStuckOnWall || isFrozen) return;

        float distanceToPlayer = Vector2.Distance(transform.position, playerTransform.position);

        if (distanceToPlayer <= lungeTriggerDistance)
        {
            CatchPlayer();
        }
    }

    /// <summary>
    /// O jogador sofreu dano e sobreviveu: o guarda entra em cena ou ganha terreno.
    /// </summary>
    public void RegisterMistake()
    {
        if (isCatching) return;

        float distance = isPursuing ? targetDistanceX - mistakeGain : followDistanceX;

        // Chegou na ultima vida: o guarda cola no jogador
        if (PlayerIsOnLastLife()) distance = closestDistanceX;

        BeginPursuit(distance);
    }

    /// <summary>
    /// Golpe fatal com o guarda despistado: ele volta para a cola do jogador em vez de encerrar a partida.
    /// </summary>
    /// <returns>True se o jogador foi poupado.</returns>
    public bool TryGiveSecondChance()
    {
        if (!allowSecondChance || !isActiveAndEnabled || isPursuing || isCatching) return false;

        BeginPursuit(closestDistanceX);
        return true;
    }

    /// <summary>
    /// O jogador derrotou um inimigo: o guarda perde terreno.
    /// </summary>
    public void RegisterEnemyDefeated()
    {
        if (isPursuing && !isCatching)
        {
            targetDistanceX += enemyDefeatedLoss * lossMultiplier;
            if (!striking) grip = Mathf.Max(0f, grip - enemyGripRelief);
        }
    }

    private void PlayAlert()
    {
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(alertSFX);
        Vfx.Attach("alert-exclaim", transform, new Vector3(0.6f, 1.5f, 0f), 1.1f, false, 8);
    }

    /// <summary>
    /// Inicia a perseguicao (entrando pela borda da tela) ou apenas aproxima o guarda.
    /// </summary>
    private void BeginPursuit(float distance)
    {
        cleanTimer = 0f;
        distance = Mathf.Max(distance, closestDistanceX);

        if (isPursuing)
        {
            targetDistanceX = Mathf.Min(targetDistanceX, distance);
            return;
        }

        // Espera o som do dano, que acontece no mesmo instante e encobriria o apito
        Invoke(nameof(PlayAlert), AlertDelay);

        isPursuing = true;
        pursuitTime = 0f;
        targetDistanceX = distance;
        lossMultiplier = Mathf.Pow(persistenceFactor, pursuitCount);
        pursuitCount++;

        // Entra correndo a partir da borda esquerda da tela
        currentDistanceX = Mathf.Min(currentDistanceX, GetEntryDistance());

        rb.simulated = true;
        PlaceOnGround();

        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = true;
        }
    }

    /// <summary>
    /// Afasta o guarda enquanto o jogador corre sem errar e o declara despistado ao sair da tela.
    /// </summary>
    private void UpdateLostGround()
    {
        if (!isPursuing) return;

        if (isPlayerStuckOnWall)
        {
            cleanTimer = 0f;
            return;
        }

        cleanTimer += Time.deltaTime;
        if (cleanTimer >= cleanRunDelay)
        {
            targetDistanceX += cleanRunLossSpeed * lossMultiplier * Time.deltaTime;
        }

        // So conta como despistado quando sumiu de fato da tela por ter perdido terreno
        float offscreen = GetOffscreenDistance();
        if (targetDistanceX >= offscreen && currentDistanceX >= offscreen)
        {
            StopPursuit();
        }
    }

    /// <summary>
    /// Distancia do jogador em que o guarda fica inteiro fora da tela (com a camera no enquadramento normal).
    /// </summary>
    private float GetOffscreenDistance()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null || !mainCamera.orthographic) return hiddenDistanceX;

        float playerX = playerTransform.position.x;
        float screenLeft = mainCamera.transform.position.x - mainCamera.orthographicSize * mainCamera.aspect;

        // Se a tela avancou sobre o jogador travado, desconta esse avanco
        float halfWidth = spriteRenderer != null ? spriteRenderer.bounds.extents.x : 1f;

        return Mathf.Max(playerX + GetCameraLead() - screenLeft + halfWidth, closestDistanceX + 1f);
    }

    /// <summary>
    /// Distancia da borda esquerda da tela (que pode ja ter avancado sobre o jogador travado).
    /// </summary>
    private float GetEntryDistance()
    {
        return Mathf.Max(GetOffscreenDistance() - GetCameraLead(), closestDistanceX);
    }

    /// <summary>
    /// Quanto a tela ja avancou a frente do jogador travado (0 em corrida normal).
    /// </summary>
    private float GetCameraLead()
    {
        if (CameraFollowTarget.Instance == null) return 0f;
        return Mathf.Max(0f, CameraFollowTarget.Instance.transform.position.x - playerTransform.position.x);
    }

    /// <summary>
    /// Velocidade atual da tela: somada ao avanco do guarda para ele nao ficar fora do quadro.
    /// </summary>
    private float GetScrollSpeed()
    {
        return CameraFollowTarget.Instance != null ? Mathf.Max(0f, CameraFollowTarget.Instance.ScrollSpeed) : 0f;
    }

    private float GetHideDistance()
    {
        return Mathf.Max(hiddenDistanceX, GetOffscreenDistance() + 1f);
    }

    /// <summary>
    /// O guarda desiste e some de cena.
    /// </summary>
    public void StopPursuit()
    {
        if (isPursuing)
        {
            MissionManager.Report(MissionType.Escapes);
            Vfx.Attach("question-mark", transform, new Vector3(0.6f, 1.5f, 0f), 1.1f, false, 8);
            RewardEscape();
        }
        isPursuing = false;
        CancelStrike();
    }

    /// <summary>
    /// Aciona a captura final: bote, agarrao, pausa curta e Game Over.
    /// </summary>
    public void CatchPlayer()
    {
        if (isCatching || playerTransform == null) return;
        if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;

        CancelStrike();
        isCatching = true;
        isPursuing = false;
        if (ComboManager.Instance != null) ComboManager.Instance.Break();

        if (playerController == null)
        {
            playerController = playerTransform.GetComponent<PlayerController>();
        }
        // Guarda escondido (fora da tela): entra pela borda para fazer a captura
        if (!rb.simulated)
        {
            currentDistanceX = GetEntryDistance();
            Invoke(nameof(PlayAlert), AlertDelay);
        }

        if (playerController != null) playerController.BeginCaptured();

        rb.simulated = false;
        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = true;
            spriteRenderer.sortingOrder += 1;
        }

        StartCoroutine(CatchRoutine());
    }

    /// <summary>
    /// O jogador reviveu: o guarda some de cena e volta a esperar um erro.
    /// </summary>
    public void ResetAfterRevive()
    {
        CancelInvoke();
        if (isCatching && spriteRenderer != null) spriteRenderer.sortingOrder -= 1;

        CancelStrike();
        isCatching = false;
        isPursuing = false;
        isPlayerStuckOnWall = false;
        stuckTimer = 0f;
        cleanTimer = 0f;
        rb.simulated = false;
        if (spriteRenderer != null) spriteRenderer.enabled = false;

        if (animator != null)
        {
            animator.speed = 1f;
            animator.Rebind();
        }

        currentDistanceX = targetDistanceX = GetHideDistance();
        PlaceOnGround();
        lastPlayerPositionX = playerTransform.position.x;
    }

    private IEnumerator CatchRoutine()
    {
        Vector3 baseScale = this.baseScale;

        // Se o jogador foi pego no ar, cai ate o chao enquanto o guarda chega
        float dropRemaining = playerController != null ? playerController.GetDistanceToGround() : 0f;
        float fallSpeed = 0f;

        // 1. De longe, corre ate a distancia do bote
        while (currentDistanceX > lungeTriggerDistance)
        {
            currentDistanceX = Mathf.MoveTowards(currentDistanceX, lungeTriggerDistance, Mathf.Max(1f, captureRunSpeed) * Time.deltaTime);
            Run(Time.deltaTime);
            DropPlayer(ref dropRemaining, ref fallSpeed);
            yield return null;
        }

        // 2. Bote em arco, esticando o corpo no percurso
        Vector3 start = transform.position;
        float t = 0f;
        while (t < 1f)
        {
            DropPlayer(ref dropRemaining, ref fallSpeed);
            t = Mathf.Min(1f, t + Time.deltaTime / Mathf.Max(0.01f, lungeDuration));
            float eased = t * t;

            Vector3 pos = Vector3.Lerp(start, GetGrabPosition(), eased);
            pos.y += Mathf.Sin(t * Mathf.PI) * lungeHeight;
            transform.position = pos;

            float stretch = Mathf.Sin(t * Mathf.PI) * 0.15f;
            transform.localScale = Vector3.Scale(baseScale, new Vector3(1f + stretch, 1f - stretch, 1f));
            yield return null;
        }

        // 3. Agarrou
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(grabSFX);
        GameFeel.Instance.HitStop(0.08f);
        if (animator != null)
        {
            if (HasAnimatorTrigger("Catch")) animator.SetTrigger("Catch");
            else animator.speed = 0f;
        }

        if (ScreenDamageFX.Instance != null)
        {
            ScreenDamageFX.Instance.TriggerShake(0.3f, grabShakeMagnitude);
            ScreenDamageFX.Instance.TriggerRedFlash();
        }

        // 4. Segura o jogador (e termina a queda, se ainda estiver no ar)
        float elapsed = 0f;
        while (elapsed < grabHoldDuration || dropRemaining > 0f)
        {
            elapsed += Time.deltaTime;

            DropPlayer(ref dropRemaining, ref fallSpeed);
            transform.position = GetGrabPosition();

            // Balanco amortecido do impacto
            float wobble = Mathf.Sin(elapsed * 35f) * Mathf.Exp(-elapsed * 6f) * 0.15f;
            transform.localScale = Vector3.Scale(baseScale, new Vector3(1f + wobble, 1f - wobble, 1f));
            yield return null;
        }

        transform.localScale = baseScale;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.GameOver();
        }
    }

    #region ALGEMAS

    // Perto do jogador a barra enche: cheia, o guarda avisa e da o bote
    private void UpdateGrip()
    {
        if (!isPursuing || isCatching || striking) return;

        pursuitTime += Time.deltaTime;

        // Disfarce e tempo parado: ele nao reconhece nem reage
        PowerUpManager powers = PowerUpManager.Instance;
        if (isFrozen || (powers != null && (powers.IsDisguised || powers.IsTimeStopped))) return;

        float time = Mathf.Lerp(gripTimeFar, gripTimeClose, ThreatLevel);
        grip = Mathf.Min(1f, grip + Time.deltaTime / Mathf.Max(0.5f, time));
        if (grip >= 1f) StartCoroutine(StrikeRoutine());
    }

    private IEnumerator StrikeRoutine()
    {
        striking = true;
        warning = Vfx.Attach("danger-exclamation", transform, new Vector3(0.6f, 1.6f, 0f), 1.3f, false, 8);
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(alertSFX, 1.25f);
        if (playerController == null) playerController = playerTransform.GetComponent<PlayerController>();
        Vector3 baseScale = this.baseScale;

        // 1. Aviso: chega perto e se prepara, agachando
        float elapsed = 0f;
        while (elapsed < strikeWarning)
        {
            elapsed += Time.deltaTime;
            currentDistanceX = Mathf.MoveTowards(currentDistanceX, strikeDistance, 8f * Time.deltaTime);
            Run(Time.deltaTime);

            float crouch = Mathf.Min(1f, elapsed / (strikeWarning * 0.6f)) * 0.14f;
            transform.localScale = Vector3.Scale(baseScale, new Vector3(1f + crouch, 1f - crouch, 1f));
            if (spriteRenderer != null) spriteRenderer.color = Color.Lerp(Color.white, new Color(1f, 0.45f, 0.4f), Mathf.PingPong(elapsed * 8f, 1f));
            yield return null;
        }

        if (spriteRenderer != null) spriteRenderer.color = Color.white;
        if (!isPursuing || isCatching) yield break;

        // 2. Investida em linha reta, na altura em que ele esta: pulando, o jogador passa por cima
        float line = Feet;
        float speed = (playerController != null ? playerController.CurrentMoveSpeed : 10f) + dashSpeedBonus;
        float traveled = 0f;
        bool hit = false;
        Collider2D target = playerTransform.GetComponent<Collider2D>();
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySFX(grabSFX, 0.85f);

        while (traveled < dashMaxDistance && transform.position.x < playerTransform.position.x + 1.5f)
        {
            float step = speed * Time.deltaTime;
            float free = Sweep(transform.position.x, line, Vector2.right, step, SolidMask);
            if (free < step - 0.001f) break;

            traveled += step;
            transform.position = new Vector3(transform.position.x + step, line + feetOffset, transform.position.z);
            transform.localScale = Vector3.Scale(baseScale, new Vector3(1.2f, 0.8f, 1f));

            // A investida e baixa, como um carrinho: pulando, o jogador passa por cima
            Bounds body = new Bounds(new Vector3(transform.position.x, line + 0.7f, 0f), new Vector3(halfWidth * 1.4f, 1.2f, 1f));
            if (target != null && body.Intersects(target.bounds))
            {
                hit = true;
                break;
            }
            yield return null;
        }

        transform.localScale = baseScale;
        warning = null;

        // 3. Acertou: perde uma vida (o escudo segura). Na ultima vida, o dano chama a captura
        if (hit)
        {
            StrikeHits++;
            GameFeel.Instance.HitStop(0.05f);
            if (playerController != null) playerController.TakeDamage(1);
            if (isCatching) yield break;
        }
        else
        {
            // Errou: tropeca e fica atordoado enquanto o jogador se afasta
            StrikeMisses++;
            StopStars();
            stars = Vfx.Attach("stun-stars", transform, new Vector3(0.4f, 1.4f, 0f), 1f, false, 8);
            if (ScoreManager.Instance != null) ScoreManager.Instance.ShowWorldText(playerTransform.position + Vector3.up * 1.2f, "DESVIOU!", new Color(0.45f, 0.95f, 0.5f));
        }

        // Parado no mundo (caindo, se estiver no ar) durante o atordoamento
        float stun = hit ? hitStun : missStun;
        velocityY = 0f;
        grounded = false;
        elapsed = 0f;
        while (elapsed < stun)
        {
            elapsed += Time.deltaTime;
            currentDistanceX = playerTransform.position.x - transform.position.x;
            Run(Time.deltaTime);
            yield return null;
        }

        StopStars();
        striking = false;
        grip = 0f;
        targetDistanceX = Mathf.Max(currentDistanceX, closestDistanceX + 2f);
    }

    // As estrelas repetem ate serem desligadas
    private void StopStars()
    {
        if (stars != null && stars.IsAttachedTo(transform)) stars.Stop();
        stars = null;
    }

    private void CancelStrike()
    {
        StopStars();
        if (striking)
        {
            StopAllCoroutines();
            if (spriteRenderer != null) spriteRenderer.color = Color.white;
        }
        striking = false;
        grip = 0f;
        if (warning != null && warning.IsAttachedTo(transform)) warning.Stop();
        warning = null;
    }

    // Despistar rende moedas: mais quanto mais rapido
    private void RewardEscape()
    {
        if (ScoreManager.Instance == null || GameManager.Instance == null || GameManager.Instance.IsGameOver) return;

        float t = Mathf.Clamp01(pursuitTime / Mathf.Max(1f, escapeRewardTime));
        int coins = Mathf.RoundToInt(Mathf.Lerp(escapeReward.y, escapeReward.x, t));
        if (coins <= 0) return;

        ScoreManager.Instance.AddCoins(coins);
        ScoreManager.Instance.ShowWorldText(playerTransform.position + Vector3.up * 1.5f, "DESPISTADO! +" + coins, new Color(0.45f, 0.95f, 0.5f));
    }

    #endregion

    private void DropPlayer(ref float dropRemaining, ref float fallSpeed)
    {
        if (dropRemaining <= 0f || Time.deltaTime <= 0f) return;

        fallSpeed += 60f * Time.deltaTime;
        float step = Mathf.Min(fallSpeed * Time.deltaTime, dropRemaining);
        dropRemaining -= step;
        playerTransform.position += Vector3.down * step;
    }

    private Vector3 GetGrabPosition()
    {
        return new Vector3(playerTransform.position.x - grabOffsetX, playerTransform.position.y, transform.position.z);
    }

    private bool HasAnimatorTrigger(string triggerName)
    {
        foreach (AnimatorControllerParameter param in animator.parameters)
        {
            if (param.type == AnimatorControllerParameterType.Trigger && param.name == triggerName) return true;
        }

        return false;
    }
}
