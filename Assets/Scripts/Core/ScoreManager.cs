using UnityEngine;
using TMPro;

/// <summary>
/// Gerencia a pontuacao da corrida atual e salva os dados permanentes
/// (saldo total de moedas e recorde de distancia) usando PlayerPrefs.
/// </summary>
public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance;

    private const string TOTAL_COINS_KEY = "TotalSavedCoins";
    private const string HIGH_SCORE_KEY = "HighScoreDistance";

    [Header("Interface da Partida (HUD)")]
    [SerializeField] private TextMeshProUGUI coinsText;
    [SerializeField] private TextMeshProUGUI distanceText;

    [Header("Referencias do Jogador")]
    [SerializeField] private Transform playerTransform;

    [Header("Configuracoes de Distancia")]
    [SerializeField] private float distanceMultiplier = 1f;

    [Header("Combo (multiplicador de moedas)")]
    [SerializeField] private ComboSettings combo = new ComboSettings();

    [Header("Marcos de Distancia")]
    [Tooltip("Aviso a cada tantos metros (0 desliga).")]
    [SerializeField] private int milestoneInterval = 100;
    [Tooltip("Som dos marcos (opcional).")]
    [SerializeField] private AudioClip milestoneSFX;
    [Tooltip("Som ao bater o recorde (opcional).")]
    [SerializeField] private AudioClip recordSFX;

    [Header("Clima da Tela")]
    [SerializeField] private AtmosphereSettings atmosphere = new AtmosphereSettings();

    [Header("Missoes e Patentes")]
    [SerializeField] private MissionSettings missions = new MissionSettings();

    [Header("Itens de Partida")]
    [SerializeField] private ItemSettings items = new ItemSettings();

    [Header("Eventos de Corrida")]
    [SerializeField] private RunEventSettings runEvents = new RunEventSettings();

    /// <summary>Multiplicador de moedas do evento em andamento (apagao).</summary>
    public int EventCoinFactor { get; set; } = 1;

    private int coinFactor = 1;
    private MissionManager missionManager;
    private BannerUI missionBanner;
    private BannerUI banner;
    private bool recordAnnounced;
    private ComboManager comboManager;
    private ComboUI comboUI;

    private int currentCoins = 0;
    private int currentDistance = 0;
    private int defeatedEnemies = 0;
    private float startPositionX = 0f;
    private bool isCounting = true;

    private int totalSavedCoins = 0;
    private int highScoreDistance = 0;

    public int CurrentCoins => currentCoins;
    public int CurrentDistance => currentDistance;
    public int DefeatedEnemies => defeatedEnemies;
    public int TotalSavedCoins => totalSavedCoins;
    public int HighScoreDistance => highScoreDistance;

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

        LoadSavedData();

        // Numeros grandes encolhem em vez de quebrar a linha
        if (coinsText != null) coinsText.textWrappingMode = TextWrappingModes.NoWrap;
        if (distanceText != null) distanceText.textWrappingMode = TextWrappingModes.NoWrap;

        comboManager = gameObject.AddComponent<ComboManager>();
        comboManager.Setup(combo);
        comboManager.MultiplierChanged += (previous, current) => MissionManager.ReportBest(MissionType.Combo, current);

        gameObject.AddComponent<ItemManager>().Setup(items);
        gameObject.AddComponent<RunEvents>().Setup(runEvents);

        missionManager = gameObject.AddComponent<MissionManager>();
        missionManager.Setup(missions);
        missionManager.MissionCompleted += OnMissionCompleted;
        missionManager.RankReached += OnRankReached;
    }

    private void Start()
    {
        if (playerTransform != null)
        {
            startPositionX = playerTransform.position.x;
        }

        UpdateCoinsUI();
        UpdateDistanceUI();
        CreateComboUI();
    }

    // O visual do combo fica na HUD: o texto de moedas esta em HUD > caixa > texto
    private void CreateComboUI()
    {
        if (coinsText == null || coinsText.transform.parent == null) return;

        RectTransform hud = coinsText.transform.parent.parent as RectTransform;
        if (hud == null) return;

        comboUI = ComboUI.Create(hud, coinsText);
        comboManager.MultiplierChanged += comboUI.OnMultiplierChanged;

        PowerUpUI.Create(hud);
        ChaseMeterUI.Create(hud, coinsText);
        SmokeButton.Create(hud, coinsText);
        RunItemsUI.Create(hud, coinsText);
        banner = BannerUI.Create(hud, coinsText);
        missionBanner = BannerUI.Create(hud, coinsText, -320f, 34f);
        ScreenAtmosphere.Create(hud, atmosphere);
    }

    private void Update()
    {
        if (!isCounting || playerTransform == null) return;

        float distanceTraveled = (playerTransform.position.x - startPositionX) * distanceMultiplier;
        int calculatedScore = Mathf.Max(0, Mathf.FloorToInt(distanceTraveled));

        if (calculatedScore > currentDistance)
        {
            int previousDistance = currentDistance;
            currentDistance = calculatedScore;
            UpdateDistanceUI();
            CheckMilestones(previousDistance);
            MissionManager.ReportDistance(previousDistance, currentDistance);
        }
    }

    /// <summary>
    /// Anuncia o recorde (uma vez por partida) e os marcos de distancia.
    /// </summary>
    private void CheckMilestones(int previousDistance)
    {
        // Na primeira partida nao ha recorde a bater
        if (!recordAnnounced && highScoreDistance > 0 && currentDistance > highScoreDistance)
        {
            recordAnnounced = true;
            Announce("NOVO RECORDE!", new Color(1f, 0.82f, 0.2f), 1.15f, recordSFX);
            return;
        }

        if (milestoneInterval <= 0) return;

        int milestone = currentDistance / milestoneInterval;
        if (milestone <= previousDistance / milestoneInterval) return;

        // A cada cinco marcos, o aviso e maior
        bool isBig = milestone % 5 == 0;
        Announce($"{milestone * milestoneInterval} m", isBig ? new Color(1f, 0.6f, 0.2f) : Color.white, isBig ? 1.15f : 0.85f, milestoneSFX);
    }

    private void OnMissionCompleted(Mission mission)
    {
        Vfx.Attach("quest-complete", playerTransform, new Vector3(0f, 0.4f, 0f), 0.8f, false, -1);
        if (missionBanner != null) missionBanner.Enqueue($"MISSÃO CUMPRIDA! +{mission.reward}", new Color(0.45f, 0.95f, 0.5f), 1f);
    }

    private void OnRankReached(string rankName, int bonus)
    {
        Vfx.Attach("level-up", playerTransform, new Vector3(0f, -0.9f, 0f), 1f, false, 6);
        if (missionBanner != null) missionBanner.Enqueue($"NOVA PATENTE: {rankName}! +{bonus}", new Color(1f, 0.82f, 0.3f), 1.1f);
    }

    private void Announce(string text, Color color, float scale, AudioClip sound)
    {
        if (banner != null) banner.Show(text, color, scale);
        if (distanceText != null) GameFeel.Instance.Pulse(distanceText.transform, 0.35f, 0.35f);
        if (AudioManager.Instance != null && sound != null) AudioManager.Instance.PlaySFX(sound);
    }

    private void LoadSavedData()
    {
        totalSavedCoins = PlayerPrefs.GetInt(TOTAL_COINS_KEY, 0);
        highScoreDistance = PlayerPrefs.GetInt(HIGH_SCORE_KEY, 0);
    }

    public void SaveSessionData()
    {
        totalSavedCoins += currentCoins;
        PlayerPrefs.SetInt(TOTAL_COINS_KEY, totalSavedCoins);

        if (currentDistance > highScoreDistance)
        {
            highScoreDistance = currentDistance;
            PlayerPrefs.SetInt(HIGH_SCORE_KEY, highScoreDistance);
        }

        PlayerPrefs.Save();
        missionManager.Save();
    }

    /// <summary>
    /// Soma moedas direto ao saldo permanente (recompensas de missoes).
    /// </summary>
    public void AddSavedCoins(int amount)
    {
        totalSavedCoins += amount;
        PlayerPrefs.SetInt(TOTAL_COINS_KEY, totalSavedCoins);
    }

    /// <summary>
    /// Desconta moedas do saldo permanente ao comprar upgrades.
    /// </summary>
    public void SpendSavedCoins(int amount)
    {
        totalSavedCoins = Mathf.Max(0, totalSavedCoins - amount);
        PlayerPrefs.SetInt(TOTAL_COINS_KEY, totalSavedCoins);
        PlayerPrefs.Save();
    }

    #region METODOS DE MOEDAS
    public void AddCoins(int amount = 1)
    {
        amount *= coinFactor * EventCoinFactor;
        currentCoins += amount;
        MissionManager.Report(MissionType.Coins, amount);
        MissionManager.ReportBest(MissionType.CoinsInRun, currentCoins);
        UpdateCoinsUI();
        if (coinsText != null) GameFeel.Instance.Pulse(coinsText.transform, 0.3f, 0.2f);
    }

    /// <summary>
    /// Item de partida: dobra as moedas desta corrida.
    /// </summary>
    public void DoubleCoins()
    {
        coinFactor = 2;
        if (coinsText != null)
        {
            coinsText.color = new Color(1f, 0.82f, 0.25f);
            GameFeel.Instance.Pulse(coinsText.transform, 0.5f, 0.4f);
        }

        Announce("MOEDAS EM DOBRO!", new Color(1f, 0.82f, 0.25f), 0.8f, milestoneSFX);
    }

    /// <summary>Aviso grande no topo da tela.</summary>
    public void ShowBanner(string text, Color color, AudioClip sound)
    {
        Announce(text, color, 0.9f, sound);
    }

    /// <summary>
    /// Moeda coletada na fase: conta para o combo e rende o multiplicador atual.
    /// </summary>
    public void CollectCoin(int coinValue)
    {
        comboManager.RegisterCoin();
        AddCoins(coinValue * comboManager.Multiplier);
    }

    /// <summary>
    /// Mostra um texto que sobe e some a partir de um ponto da fase.
    /// </summary>
    public void ShowWorldText(Vector3 position, string text, Color color)
    {
        if (comboUI != null) comboUI.ShowText(position, text, color);
    }

    private void UpdateCoinsUI()
    {
        if (coinsText != null)
        {
            coinsText.text = $"x {currentCoins:000}";
        }
    }
    #endregion

    #region METODOS DE DISTANCIA
    private void UpdateDistanceUI()
    {
        if (distanceText != null)
        {
            distanceText.text = $"{currentDistance:0000} m";
        }
    }

    public void StopCounting()
    {
        isCounting = false;
    }
    #endregion

    #region METODOS DE INIMIGOS
    public void AddDefeatedEnemy(Vector3 position)
    {
        defeatedEnemies++;
        MissionManager.Report(MissionType.Kills);
        MissionManager.ReportBest(MissionType.KillsInRun, defeatedEnemies);

        // Inimigos tambem contam para o combo e rendem moedas multiplicadas
        int gain = comboManager.RegisterEnemy();
        if (gain <= 0) return;

        AddCoins(gain);
        if (comboUI != null) comboUI.ShowGain(position, gain, comboManager.Multiplier);
    }
    #endregion
}