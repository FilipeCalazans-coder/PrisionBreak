using UnityEngine;

/// <summary>
/// Serve como alvo (Target) para a CinemachineCamera.
/// Acompanha o jogador no eixo X (nunca recua). Se ele travar num obstáculo, a tela
/// continua a andar sozinha até o "engolir" pela borda esquerda (Game Over).
/// Mantém o eixo Y travado por andares/patamares,
/// transitando suavemente entre diferentes alturas.
/// </summary>
public class CameraFollowTarget : MonoBehaviour
{
    // Instância estática para acesso global direto pelos gatilhos
    public static CameraFollowTarget Instance;

    [Header("Alvo a Seguir")]
    [Tooltip("Transform do jogador.")]
    [SerializeField] private Transform playerTransform;

    [Header("Configurações de Altura (Eixo Y)")]
    [Tooltip("Altura vertical padrão do chão/primeiro andar.")]
    [SerializeField] private float defaultHeightY = 0f;
    [Tooltip("Velocidade de transição vertical entre os andares (quanto menor, mais rápido).")]
    [SerializeField] private float verticalSmoothTime = 0.3f;

    [Header("Tela Engole o Jogador")]
    [Tooltip("Abaixo desta fração da velocidade de corrida, o jogador é considerado travado.")]
    [Range(0f, 1f)]
    [SerializeField] private float stuckSpeedRatio = 0.3f;
    [Tooltip("Suavização da velocidade da tela ao travar/soltar (segundos). Maior = transição mais lenta.")]
    [SerializeField] private float scrollSmoothTime = 0.3f;
    [Tooltip("Velocidade da tela com o jogador travado, como fração da velocidade de corrida.")]
    [Range(0f, 1f)]
    [SerializeField] private float stuckScrollRatio = 0.5f;
    [Tooltip("Velocidade da tela depois que ele se solta. Menor = recupera a posição mais rápido.")]
    [Range(0f, 1f)]
    [SerializeField] private float recoverScrollRatio = 0.6f;
    [Tooltip("Distância em que a tela começa a igualar a velocidade do jogador, para se juntar a ele sem tranco.")]
    [SerializeField] private float rejoinBlendDistance = 3f;
    [Tooltip("Distância extra além da borda esquerda para contar como engolido.")]
    [SerializeField] private float swallowMargin = 0.2f;

    private PlayerController playerController;
    private Rigidbody2D playerBody;
    private Collider2D playerCollider;
    private Camera mainCamera;
    private float scrollSpeed;
    private float scrollAcceleration;

    public float ScrollSpeed => scrollSpeed;

    // Controle de altura e amortecimento
    private float targetHeightY;
    private float verticalVelocity;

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

        targetHeightY = defaultHeightY;
    }

    private void Start()
    {
        // Se o player não for referenciado no Inspector, procura-o pela Tag
        if (playerTransform == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                playerTransform = playerObj.transform;
            }
        }

        // Posiciona o objeto de imediato na coordenada inicial
        if (playerTransform != null)
        {
            transform.position = new Vector3(playerTransform.position.x, defaultHeightY, playerTransform.position.z);

            playerController = playerTransform.GetComponent<PlayerController>();
            playerBody = playerTransform.GetComponent<Rigidbody2D>();
            playerCollider = playerTransform.GetComponent<Collider2D>();
        }

        mainCamera = Camera.main;
    }

    private void LateUpdate()
    {
        if (playerTransform == null) return;

        // 1. Eixo X: Acompanha o jogador, ou avança sozinha se ele ficou para trás
        float newX = CalculateScrollX();

        // 2. Eixo Y: Transita suavemente até a altura do andar ativo
        float newY = Mathf.SmoothDamp(transform.position.y, targetHeightY, ref verticalVelocity, verticalSmoothTime);

        // 3. Atualiza a posição da âncora
        transform.position = new Vector3(newX, newY, playerTransform.position.z);

        // 4. Verifica se a borda da tela engoliu o jogador
        CheckSwallowed();
    }

    private bool IsRunActive()
    {
        return GameManager.Instance == null || (GameManager.Instance.IsGameStarted && !GameManager.Instance.IsGameOver);
    }

    /// <summary>
    /// Calcula o X da tela: colado no jogador em corrida normal, avançando sozinho quando ele trava.
    /// </summary>
    private float CalculateScrollX()
    {
        float playerX = playerTransform.position.x;

        // Fora da partida (menu/reposicionamento inicial) fica sempre colado no jogador
        if (!IsRunActive())
        {
            bool isGameOver = GameManager.Instance != null && GameManager.Instance.IsGameOver;
            return isGameOver ? transform.position.x : playerX;
        }

        if (playerController == null || playerBody == null) return playerX;

        float scrollX = transform.position.x;
        if (Time.deltaTime <= 0f) return Mathf.Max(scrollX, playerX);

        // Capturado pelo guarda: a tela freia e volta a enquadrar os dois
        if (playerController.IsCaptured)
        {
            return Mathf.SmoothDamp(scrollX, playerX, ref scrollSpeed, scrollSmoothTime);
        }

        float runSpeed = playerController.CurrentRunSpeed;
        float playerSpeed = playerBody.linearVelocity.x;
        float gap = scrollX - playerX;
        bool isSlow = playerSpeed < runSpeed * stuckSpeedRatio;

        // Corrida normal: colada no jogador
        if (!isSlow && gap <= 0.02f)
        {
            scrollSpeed = playerSpeed;
            scrollAcceleration = 0f;
            return Mathf.Max(scrollX, playerX);
        }

        float targetSpeed;
        if (isSlow)
        {
            // Travado: a tela desacelera aos poucos ate a velocidade de "engolir", sem parar
            targetSpeed = runSpeed * stuckScrollRatio;
        }
        else
        {
            // Soltou-se: a tela anda mais devagar que ele e iguala a velocidade ao ser alcancada
            float blend = Mathf.Clamp01(gap / Mathf.Max(0.01f, rejoinBlendDistance));
            targetSpeed = Mathf.Lerp(playerSpeed, runSpeed * recoverScrollRatio, blend);
        }

        scrollSpeed = Mathf.SmoothDamp(scrollSpeed, targetSpeed, ref scrollAcceleration, scrollSmoothTime);
        scrollX += scrollSpeed * Time.deltaTime;

        return Mathf.Max(scrollX, playerX);
    }

    /// <summary>
    /// Encerra a partida quando o corpo do jogador sai por completo pela esquerda da tela.
    /// </summary>
    private void CheckSwallowed()
    {
        if (!IsRunActive() || mainCamera == null || playerController == null || playerController.IsCaptured) return;

        float screenLeft = mainCamera.transform.position.x - mainCamera.orthographicSize * mainCamera.aspect;
        float playerRight = playerCollider != null ? playerCollider.bounds.max.x : playerTransform.position.x;

        // So vale se a tela realmente passou a frente dele (evita falsos positivos na transicao da camara)
        bool leftBehind = transform.position.x > playerTransform.position.x + 0.01f;

        if (leftBehind && playerRight < screenLeft - swallowMargin)
        {
            playerController.DieSwallowedByScreen();
        }
    }

    /// <summary>
    /// Altera a altura alvo para posicionar a câmara no novo andar.
    /// </summary>
    /// <param name="newHeightY">Coordenada Y do novo andar.</param>
    public void SetTargetHeight(float newHeightY)
    {
        targetHeightY = newHeightY;
    }

    /// <summary>
    /// Retorna a altura para o valor base.
    /// </summary>
    public void ResetHeight()
    {
        targetHeightY = defaultHeightY;
    }
}