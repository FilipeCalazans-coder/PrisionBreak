using System;
using UnityEngine;

/// <summary>
/// Ajustes do combo, exibidos no Inspector do ScoreManager.
/// </summary>
[Serializable]
public class ComboSettings
{
    [Tooltip("Pontos de combo por moeda coletada.")]
    public int pointsPerCoin = 1;
    [Tooltip("Pontos de combo por inimigo derrotado.")]
    public int pointsPerEnemy = 4;
    [Tooltip("Pontos acumulados para chegar a x2, x3, x4... O tamanho da lista define o multiplicador maximo.")]
    public int[] pointsForLevel = { 6, 16, 30, 48 };
    [Tooltip("Tempo sem moeda nem inimigo para cair um nivel (segundos).")]
    public float window = 3.5f;
    [Tooltip("Moedas ganhas por inimigo derrotado, antes do multiplicador.")]
    public int coinsPerEnemy = 2;
}

/// <summary>
/// Controla o combo: moedas e inimigos em sequencia aumentam o multiplicador de moedas.
/// Ficar sem pontuar derruba um nivel por vez; sofrer dano zera tudo.
/// E adicionado automaticamente pelo ScoreManager.
/// </summary>
public class ComboManager : MonoBehaviour
{
    public static ComboManager Instance;

    private ComboSettings settings = new ComboSettings();
    private int points;
    private int level;
    private float timer;

    /// <summary>Multiplicador atual (1 = sem combo).</summary>
    public int Multiplier => level + 1;
    /// <summary>Tempo restante antes de cair um nivel, de 0 a 1.</summary>
    public float TimeRatio => Window > 0f ? Mathf.Clamp01(timer / Window) : 0f;
    /// <summary>Tempo do combo sem upgrades.</summary>
    public float BaseWindow => settings.window;
    private float Window => settings.window + (UpgradeManager.Instance != null ? UpgradeManager.Instance.GetBonus(UpgradeType.Combo) : 0f);

    /// <summary>Multiplicador anterior e novo.</summary>
    public event Action<int, int> MultiplierChanged;

    private void Awake()
    {
        Instance = this;
    }

    public void Setup(ComboSettings newSettings)
    {
        if (newSettings != null) settings = newSettings;
    }

    private void Update()
    {
        // Com o tempo parado, o combo nao expira
        if (points <= 0 || PowerUpManager.TimeIsStopped) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;

        // Tempo esgotado: cai um nivel e ganha nova chance de manter o restante
        if (level > 0)
        {
            SetLevel(level - 1);
            points = PointsForLevel(level);
            timer = Window;
        }
        else
        {
            points = 0;
        }
    }

    public void RegisterCoin()
    {
        AddPoints(settings.pointsPerCoin);
    }

    /// <returns>Moedas ganhas pelo inimigo, ja multiplicadas.</returns>
    public int RegisterEnemy()
    {
        AddPoints(settings.pointsPerEnemy);
        return settings.coinsPerEnemy * Multiplier;
    }

    /// <summary>Zera o combo (dano ou captura).</summary>
    public void Break()
    {
        points = 0;
        timer = 0f;
        SetLevel(0);
    }

    private void AddPoints(int amount)
    {
        points += amount;
        timer = Window;

        int newLevel = 0;
        for (int i = 0; i < settings.pointsForLevel.Length; i++)
        {
            if (points >= settings.pointsForLevel[i]) newLevel = i + 1;
        }

        // No nivel maximo os pontos nao acumulam
        if (newLevel == settings.pointsForLevel.Length) points = PointsForLevel(newLevel);
        SetLevel(newLevel);
    }

    private int PointsForLevel(int targetLevel)
    {
        // Ao cair para x1, sobra um ponto para o tempo continuar correndo ate zerar
        return targetLevel > 0 ? settings.pointsForLevel[targetLevel - 1] : 1;
    }

    private void SetLevel(int newLevel)
    {
        if (newLevel == level) return;

        int previous = Multiplier;
        level = newLevel;
        MultiplierChanged?.Invoke(previous, Multiplier);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
