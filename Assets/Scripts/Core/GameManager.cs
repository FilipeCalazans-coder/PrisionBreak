using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Controla o fluxo de telas, exibe dados salvos, gerencia upgrades, o painel de configuracoes e o estado de pausa.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    [Header("Paineis de Interface (UI)")]
    [SerializeField] private GameObject startMenuPanel;
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private GameObject inGameHUD;
    [Tooltip("Painel que aparece quando o jogo é pausado.")]
    [SerializeField] private GameObject pauseMenuPanel;
    [Tooltip("Painel de Configuracoes de Som")]
    [SerializeField] private GameObject settingsPanel;

    [Header("Configuracoes de Som (UI)")]
    [Tooltip("Slider responsavel pelo volume da Musica")]
    [SerializeField] private Slider musicVolumeSlider;
    [Tooltip("Slider responsavel pelo volume dos Efeitos Sonoros")]
    [SerializeField] private Slider sfxVolumeSlider;

    [Header("Textos do Menu Inicial")]
    [SerializeField] private TextMeshProUGUI startMenuTotalCoinsText;
    [Tooltip("Texto do recorde de distancia exibido no menu inicial.")]
    [SerializeField] private TextMeshProUGUI startMenuHighScoreText;
    [Tooltip("Texto do botao/painel de upgrade de vida.")]
    [SerializeField] private TextMeshProUGUI healthUpgradeButtonText;
    [Tooltip("Texto do botao/painel de upgrade de dano.")]
    [SerializeField] private TextMeshProUGUI damageUpgradeButtonText;

    [Header("Textos do Painel de Game Over")]
    [SerializeField] private TextMeshProUGUI finalCoinsText;
    [SerializeField] private TextMeshProUGUI finalDistanceText;
    [SerializeField] private TextMeshProUGUI finalHighScoreText;
    [SerializeField] private TextMeshProUGUI finalEnemiesText;

    [Header("Referência do Jogador")]
    [SerializeField] private PlayerController playerController;

    [Header("Ambientacao da Prisao")]
    [SerializeField] private AmbienceSettings ambience = new AmbienceSettings();

    [Header("Objetos de Cenario")]
    [SerializeField] private PropSettings props = new PropSettings();

    [Header("Biomas")]
    [SerializeField] private BiomeVisualSettings biomeVisuals = new BiomeVisualSettings();

    [Header("Sons da Interface")]
    [SerializeField] private UISoundSettings uiSounds = new UISoundSettings();

    private bool isGameStarted = false;
    private bool isGameOver = false;
    private bool isPaused = false;
    private bool isReviving = false;
    private RevivePrompt revivePrompt;

    /// <summary>Quando verdadeiro, a proxima cena carregada inicia a partida direto, sem passar pelo menu inicial.</summary>
    private static bool skipMenuOnNextLoad = false;

    public bool IsGameStarted => isGameStarted;
    public bool IsGameOver => isGameOver;
    /// <summary>Pausado ou decidindo se revive.</summary>
    public bool IsPaused => isPaused || isReviving;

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
    }

    private void Start()
    {
        gameObject.AddComponent<PrisonLighting>().Setup(ambience);
        gameObject.AddComponent<PrisonPostFX>().Setup(ambience);
        gameObject.AddComponent<BiomeVisuals>().Setup(biomeVisuals);
        gameObject.AddComponent<PropSpawner>().Setup(props);

        SetupStartMenu();
        SetupAudioSliders();
        // Antes da loja: os cartoes dela tem sons proprios (compra e recusa)
        UISounds.Setup(uiSounds);
        ItemArt.Coin = FindMenuIcon("Moedas_Valor");
        SetupShop();
        revivePrompt = RevivePrompt.Create(pauseMenuPanel); // antes das missoes, que acrescentam a lista a pausa
        SetupMissions();

        if (skipMenuOnNextLoad)
        {
            skipMenuOnNextLoad = false;
            if (startMenuPanel != null) startMenuPanel.SetActive(false);
            StartCoroutine(StartGameNextFrame());
        }
    }

    // Espera um frame para os demais scripts (spawner, score, upgrades) terminarem o Start antes de iniciar a partida.
    private IEnumerator StartGameNextFrame()
    {
        yield return null;
        StartGame();
    }

    private void SetupStartMenu()
    {
        isGameStarted = false;
        isGameOver = false;
        isPaused = false;
        Time.timeScale = 0f;

        UpdateStartMenuUI();

        if (startMenuPanel != null) startMenuPanel.SetActive(true);
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (inGameHUD != null) inGameHUD.SetActive(false);
        if (pauseMenuPanel != null) pauseMenuPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
    }

    /// <summary>
    /// Troca os dois botoes antigos da loja pela grade completa de upgrades.
    /// </summary>
    private void SetupShop()
    {
        if (UpgradeManager.Instance == null || healthUpgradeButtonText == null || damageUpgradeButtonText == null) return;

        GameObject healthButton = healthUpgradeButtonText.transform.parent.gameObject;
        GameObject damageButton = damageUpgradeButtonText.transform.parent.gameObject;
        RectTransform window = healthButton.transform.parent as RectTransform;
        if (window == null) return;

        ShopUI.Create(window, healthButton, healthUpgradeButtonText,
            FindMenuIcon("Moedas_Valor"), FindMenuIcon("Controles_Atacar"), UpdateStartMenuUI);

        healthButton.SetActive(false);
        damageButton.SetActive(false);
    }

    private void SetupMissions()
    {
        MissionsUI.CreateMenu(startMenuPanel, FindMenuIcon("Moedas_Valor"));

        // A pausa e o Game Over usam a mesma caixa do menu
        Transform box = startMenuPanel != null ? startMenuPanel.transform.Find("Controles_Pular") : null;
        if (box == null || startMenuTotalCoinsText == null) return;

        MissionsUI.CreatePause(pauseMenuPanel, box.gameObject, startMenuTotalCoinsText);
        MissionsUI.CreateGameOver(gameOverPanel, box.gameObject, startMenuTotalCoinsText);
    }

    private Sprite FindMenuIcon(string boxName)
    {
        Transform icon = startMenuPanel != null ? startMenuPanel.transform.Find(boxName + "/Icon") : null;
        Image image = icon != null ? icon.GetComponent<Image>() : null;
        return image != null ? image.sprite : null;
    }

    /// <summary>
    /// Inicializa a posicao dos Sliders com base nos volumes salvos no AudioManager.
    /// </summary>
    private void SetupAudioSliders()
    {
        if (AudioManager.Instance != null)
        {
            if (musicVolumeSlider != null)
            {
                musicVolumeSlider.value = AudioManager.Instance.MusicVolume;
                musicVolumeSlider.onValueChanged.AddListener(OnMusicSliderChanged);
            }

            if (sfxVolumeSlider != null)
            {
                sfxVolumeSlider.value = AudioManager.Instance.SFXVolume;
                sfxVolumeSlider.onValueChanged.AddListener(OnSFXSliderChanged);
            }
        }
    }

    #region CONTROLE DE TELAS & CONFIGURACOES

    public void OpenSettings()
    {
        if (settingsPanel != null) settingsPanel.SetActive(true);
        
        // Se estiver no menu principal, oculta o menu. Se estiver pausado, oculta o menu de pausa.
        if (!isGameStarted && startMenuPanel != null) startMenuPanel.SetActive(false);
        else if (isPaused && pauseMenuPanel != null) pauseMenuPanel.SetActive(false);
    }

    public void CloseSettings()
    {
        if (settingsPanel != null) settingsPanel.SetActive(false);
        
        // Retorna para a tela correta dependendo do estado do jogo
        if (!isGameStarted && startMenuPanel != null) startMenuPanel.SetActive(true);
        else if (isPaused && pauseMenuPanel != null) pauseMenuPanel.SetActive(true);
    }

    public void OnMusicSliderChanged(float value)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.SetMusicVolume(value);
    }

    public void OnSFXSliderChanged(float value)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.SetSFXVolume(value);
    }

    #endregion

    #region SISTEMA DE PAUSA

    /// <summary>
    /// Pausa o jogo congelando o TimeScale e exibindo o painel de pausa.
    /// </summary>
    public void PauseGame()
    {
        if (!isGameStarted || isGameOver || IsPaused) return;

        isPaused = true;
        Time.timeScale = 0f;
        
        if (pauseMenuPanel != null) pauseMenuPanel.SetActive(true);
    }

    /// <summary>
    /// Retoma o jogo descongelando o TimeScale e ocultando o painel de pausa.
    /// </summary>
    public void ResumeGame()
    {
        if (!isGameStarted || isGameOver || !isPaused) return;

        isPaused = false;
        Time.timeScale = 1f;

        if (pauseMenuPanel != null) pauseMenuPanel.SetActive(false);
    }

    /// <summary>
    /// Alterna entre pausado e despausado. Útil para atalhos de teclado (ex: tecla ESC).
    /// </summary>
    public void TogglePause()
    {
        if (isPaused) ResumeGame();
        else PauseGame();
    }

    #endregion

    #region UPGRADES E FLUXO DE JOGO

    public void UpdateStartMenuUI()
    {
        if (ScoreManager.Instance != null && startMenuTotalCoinsText != null)
        {
            startMenuTotalCoinsText.text = $"x {ScoreManager.Instance.TotalSavedCoins:000}";
        }

        if (ScoreManager.Instance != null && startMenuHighScoreText != null)
        {
            startMenuHighScoreText.text = $"{ScoreManager.Instance.HighScoreDistance:0000}M";
        }

        if (UpgradeManager.Instance != null)
        {
            if (healthUpgradeButtonText != null)
            {
                healthUpgradeButtonText.text = $"Vida: {UpgradeManager.Instance.CurrentHealth} (Nv.{UpgradeManager.Instance.CurrentHealthLevel})\nCusto: {UpgradeManager.Instance.GetHealthUpgradeCost()}";
            }

            if (damageUpgradeButtonText != null)
            {
                damageUpgradeButtonText.text = $"Dano: {UpgradeManager.Instance.CurrentDamage} (Nv.{UpgradeManager.Instance.CurrentDamageLevel})\nCusto: {UpgradeManager.Instance.GetDamageUpgradeCost()}";
            }
        }
    }

    public void BuyHealthUpgrade()
    {
        if (UpgradeManager.Instance != null && UpgradeManager.Instance.TryUpgradeHealth())
        {
            UpdateStartMenuUI();
        }
    }

    public void BuyDamageUpgrade()
    {
        if (UpgradeManager.Instance != null && UpgradeManager.Instance.TryUpgradeDamage())
        {
            UpdateStartMenuUI();
        }
    }

    public void StartGame()
    {
        isGameStarted = true;
        isPaused = false;
        Time.timeScale = 1f;

        if (playerController != null)
        {
            playerController.ApplyUpgrades();
        }
        else
        {
            PlayerController foundPlayer = FindFirstObjectByType<PlayerController>();
            if (foundPlayer != null) foundPlayer.ApplyUpgrades();
        }

        if (startMenuPanel != null) startMenuPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (pauseMenuPanel != null) pauseMenuPanel.SetActive(false);
        if (inGameHUD != null) inGameHUD.SetActive(true);
    }

    public void GameOver()
    {
        if (isGameOver || isReviving) return;

        // Com o item Reviver, o jogador decide antes do fim
        if (revivePrompt != null && ItemManager.Instance != null && ItemManager.Instance.CanUse(ItemType.Revive))
        {
            OfferRevive();
            return;
        }

        FinishRun();
    }

    private void OfferRevive()
    {
        isReviving = true;
        Time.timeScale = 0f;

        PlayerController player = GetPlayer();
        if (player != null) player.BeginCaptured();

        revivePrompt.Open(ItemManager.Instance.GetStock(ItemType.Revive), ItemManager.Instance.Settings.revivePromptTime, AcceptRevive, () =>
        {
            isReviving = false;
            FinishRun();
        });
    }

    private void AcceptRevive()
    {
        isReviving = false;
        Time.timeScale = 1f;

        PlayerController player = GetPlayer();
        if (player == null || !ItemManager.Instance.Use(ItemType.Revive))
        {
            FinishRun();
            return;
        }

        ItemSettings settings = ItemManager.Instance.Settings;

        // A tela pode ter passado a frente do jogador: volta a partir dela
        float fromX = player.transform.position.x + 1f;
        if (CameraFollowTarget.Instance != null) fromX = Mathf.Max(fromX, CameraFollowTarget.Instance.transform.position.x + 0.5f);

        player.Revive(settings.reviveHealth, settings.reviveInvulnerability, fromX);
        if (PursuerGuard.Instance != null) PursuerGuard.Instance.ResetAfterRevive();

        SmokePuff.SpawnCloud(player.transform.position, player.GetComponent<SpriteRenderer>(), 16);
        if (ScoreManager.Instance != null) ScoreManager.Instance.ShowBanner("DE VOLTA À FUGA!", new Color(0.45f, 0.95f, 0.5f), settings.reviveSFX);
    }

    private PlayerController GetPlayer()
    {
        if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();
        return playerController;
    }

    private void FinishRun()
    {
        isGameOver = true;
        isPaused = false;

        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.StopCounting();
            ScoreManager.Instance.SaveSessionData();
        }

        UpdateGameOverUI();
        Time.timeScale = 0f;

        if (inGameHUD != null) inGameHUD.SetActive(false);
        if (pauseMenuPanel != null) pauseMenuPanel.SetActive(false);
        if (gameOverPanel != null) gameOverPanel.SetActive(true);
    }

    private void UpdateGameOverUI()
    {
        if (ScoreManager.Instance == null) return;

        if (finalCoinsText != null) finalCoinsText.text = $"{ScoreManager.Instance.CurrentCoins}";
        if (finalDistanceText != null) finalDistanceText.text = $"{ScoreManager.Instance.CurrentDistance} m";
        if (finalHighScoreText != null) finalHighScoreText.text = $"{ScoreManager.Instance.HighScoreDistance} m";
        if (finalEnemiesText != null) finalEnemiesText.text = $"{ScoreManager.Instance.DefeatedEnemies}";
    }

    /// <summary>
    /// Reinicia a partida direto, sem voltar ao menu inicial.
    /// </summary>
    public void RestartGame()
    {
        SaveRunIfInProgress();
        skipMenuOnNextLoad = true;
        ReloadScene();
    }

    /// <summary>
    /// Volta ao menu inicial.
    /// </summary>
    public void GoToMenu()
    {
        SaveRunIfInProgress();
        skipMenuOnNextLoad = false;
        ReloadScene();
    }

    // Se a corrida ainda esta em andamento (ex.: saiu pela pausa), guarda moedas e recorde.
    // No Game Over os dados ja foram salvos, entao nao salva de novo para nao duplicar moedas.
    private void SaveRunIfInProgress()
    {
        if (isGameStarted && !isGameOver && ScoreManager.Instance != null)
        {
            ScoreManager.Instance.SaveSessionData();
        }
    }

    private void ReloadScene()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    #endregion
}