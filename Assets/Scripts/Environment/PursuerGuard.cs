using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Controla o guarda perseguidor.
/// Reproduz o rastro historico do jogador: ganha terreno quando ele erra (dano ou travamento)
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
    [Tooltip("Na ultima vida, um erro com o guarda despistado traz ele de volta em vez de encerrar a partida.")]
    [SerializeField] private bool allowSecondChance = false;

    // Componentes internos
    private Rigidbody2D rb;

    // Historico do caminho percorrido pelo jogador
    private readonly List<Vector3> playerTrailHistory = new List<Vector3>();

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

    public bool IsPursuing => isPursuing;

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
        currentDistanceX = hiddenDistanceX;
        targetDistanceX = hiddenDistanceX;

        // O guarda segue o rastro por posicao: nao precisa de fisica nem deve empurrar o jogador/objetos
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
            playerTrailHistory.Add(playerTransform.position);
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

        // 1. Grava a movimentacao do jogador
        RecordPlayerPosition();

        // 2. Verifica se o jogador parou de se mover no eixo X (bateu na parede)
        CheckIfPlayerIsStuck();

        // 3. Correndo limpo, o guarda vai perdendo terreno ate ser despistado
        UpdateLostGround();

        // 4. Atualiza a distancia horizontal
        UpdateDistanceAndApproach();

        // 5. Move o guarda pelo rastro e checa captura
        if (rb.simulated)
        {
            FollowRecordedTrail();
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

    /// <summary>
    /// Grava a posicao do jogador no rastro e descarta pontos antigos.
    /// </summary>
    private void RecordPlayerPosition()
    {
        Vector3 currentPos = playerTransform.position;

        if (playerTrailHistory.Count == 0 || Vector3.Distance(playerTrailHistory[playerTrailHistory.Count - 1], currentPos) > 0.05f)
        {
            playerTrailHistory.Add(currentPos);
        }

        // Relativo ao jogador: o guarda fica parado enquanto escondido e o rastro cresceria sem limite
        float purgeBoundaryX = currentPos.x - GetHideDistance() - 5f;
        while (playerTrailHistory.Count > 0 && playerTrailHistory[0].x < purgeBoundaryX)
        {
            playerTrailHistory.RemoveAt(0);
        }
    }

    /// <summary>
    /// Move o guarda interpolando pelos pontos historicos gravados.
    /// </summary>
    private void FollowRecordedTrail()
    {
        if (playerTrailHistory.Count == 0) return;

        float desiredX = playerTransform.position.x - currentDistanceX;

        Vector3 targetPosition = Vector3.zero;
        bool foundSegment = false;

        for (int i = 0; i < playerTrailHistory.Count - 1; i++)
        {
            Vector3 pointA = playerTrailHistory[i];
            Vector3 pointB = playerTrailHistory[i + 1];

            if (pointA.x <= desiredX && pointB.x >= desiredX)
            {
                float segmentLength = pointB.x - pointA.x;
                float t = segmentLength > 0.001f ? (desiredX - pointA.x) / segmentLength : 0f;

                targetPosition = Vector3.Lerp(pointA, pointB, t);
                foundSegment = true;
                break;
            }
        }

        if (!foundSegment)
        {
            if (desiredX < playerTrailHistory[0].x)
            {
                targetPosition = new Vector3(desiredX, playerTrailHistory[0].y, transform.position.z);
            }
            else
            {
                targetPosition = playerTrailHistory[playerTrailHistory.Count - 1];
            }
        }

        transform.position = new Vector3(targetPosition.x, targetPosition.y, transform.position.z);
    }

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
        targetDistanceX = distance;
        lossMultiplier = Mathf.Pow(persistenceFactor, pursuitCount);
        pursuitCount++;

        // Entra correndo a partir da borda esquerda da tela
        currentDistanceX = Mathf.Min(currentDistanceX, GetEntryDistance());

        rb.simulated = true;
        FollowRecordedTrail();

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
        }
        isPursuing = false;
    }

    /// <summary>
    /// Aciona a captura final: bote, agarrao, pausa curta e Game Over.
    /// </summary>
    public void CatchPlayer()
    {
        if (isCatching || playerTransform == null) return;
        if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;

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
        playerTrailHistory.Clear();
        playerTrailHistory.Add(playerTransform.position);
        lastPlayerPositionX = playerTransform.position.x;
    }

    private IEnumerator CatchRoutine()
    {
        Vector3 baseScale = transform.localScale;

        // Se o jogador foi pego no ar, cai ate o chao enquanto o guarda chega
        float dropRemaining = playerController != null ? playerController.GetDistanceToGround() : 0f;
        float fallSpeed = 0f;

        // 1. De longe, corre pelo rastro do jogador ate a distancia do bote
        while (currentDistanceX > lungeTriggerDistance)
        {
            currentDistanceX = Mathf.MoveTowards(currentDistanceX, lungeTriggerDistance, Mathf.Max(1f, captureRunSpeed) * Time.deltaTime);
            FollowRecordedTrail();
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
