using System;
using System.Collections.Generic;
using UnityEngine;

public enum MissionType
{
    CoinsInRun,
    DistanceInRun,
    KillsInRun,
    NoDamage,
    Combo,
    Coins,
    Distance,
    Kills,
    PoundKills,
    PunchKills,
    PowerUps,
    Escapes,
    WallJumps
}

/// <summary>
/// Ajustes das missoes, exibidos no Inspector do ScoreManager.
/// </summary>
[Serializable]
public class MissionSettings
{
    [Tooltip("Moedas por missao na primeira patente.")]
    public int rewardBase = 200;
    [Tooltip("Moedas a mais por missao a cada patente.")]
    public int rewardPerRank = 100;
    [Tooltip("Moedas ao subir de patente (multiplicadas pela patente alcancada).")]
    public int rankBonus = 500;
    [Tooltip("Som de missao cumprida (opcional).")]
    public AudioClip completeSFX;
    [Tooltip("Som de nova patente (opcional).")]
    public AudioClip rankSFX;
}

/// <summary>
/// Uma missao em andamento.
/// </summary>
[Serializable]
public class Mission
{
    public MissionType type;
    public int target;
    public int progress;
    public int reward;
    public bool completed;

    public string Description
    {
        get
        {
            switch (type)
            {
                case MissionType.CoinsInRun: return $"Colete {target} moedas numa corrida";
                case MissionType.DistanceInRun: return $"Corra {target} m numa corrida";
                case MissionType.KillsInRun: return $"Derrote {target} inimigos numa corrida";
                case MissionType.NoDamage: return $"Corra {target} m sem levar dano";
                case MissionType.Combo: return $"Chegue ao combo x{target}";
                case MissionType.Coins: return $"Colete {target} moedas no total";
                case MissionType.Distance: return $"Corra {target} m no total";
                case MissionType.Kills: return $"Derrote {target} inimigos no total";
                case MissionType.PoundKills: return $"Derrote {target} inimigos com ground pound";
                case MissionType.PunchKills: return $"Derrote {target} inimigos com socos";
                case MissionType.PowerUps: return $"Pegue {target} poderes";
                case MissionType.Escapes: return target > 1 ? $"Despiste o guarda {target} vezes" : "Despiste o guarda";
                default: return $"Faça {target} wall jumps";
            }
        }
    }
}

/// <summary>
/// Sorteia, conta e grava as missoes, e cuida das patentes. Adicionado pelo ScoreManager.
/// </summary>
public class MissionManager : MonoBehaviour
{
    public static MissionManager Instance;

    private const string SaveKey = "MissionsData";
    private const int ActiveCount = 3;

    /// <summary>Meta inicial, aumento por patente, limite (0 = sem) e se vale por corrida.</summary>
    private readonly struct Rule
    {
        public readonly int start;
        public readonly int step;
        public readonly int max;
        public readonly bool inRun;

        public Rule(int start, int step, int max, bool inRun)
        {
            this.start = start;
            this.step = step;
            this.max = max;
            this.inRun = inRun;
        }
    }

    private static readonly Dictionary<MissionType, Rule> Rules = new Dictionary<MissionType, Rule>
    {
        { MissionType.CoinsInRun, new Rule(150, 150, 0, true) },
        { MissionType.DistanceInRun, new Rule(250, 200, 0, true) },
        { MissionType.KillsInRun, new Rule(4, 3, 0, true) },
        { MissionType.NoDamage, new Rule(150, 100, 0, true) },
        { MissionType.Combo, new Rule(3, 1, 5, true) },
        { MissionType.Coins, new Rule(800, 700, 0, false) },
        { MissionType.Distance, new Rule(1000, 1000, 0, false) },
        { MissionType.Kills, new Rule(12, 10, 0, false) },
        { MissionType.PoundKills, new Rule(4, 4, 0, false) },
        { MissionType.PunchKills, new Rule(6, 6, 0, false) },
        { MissionType.PowerUps, new Rule(5, 4, 0, false) },
        { MissionType.Escapes, new Rule(1, 1, 0, false) },
        { MissionType.WallJumps, new Rule(6, 6, 0, false) }
    };

    // As primeiras missoes ensinam o basico
    private static readonly MissionType[] FirstMissions = { MissionType.DistanceInRun, MissionType.CoinsInRun, MissionType.PunchKills };

    private static readonly string[] RankNames = { "NOVATO", "ENCRENQUEIRO", "FUGITIVO", "PROCURADO", "MESTRE DA FUGA", "LENDA" };
    private static readonly int[] RankThresholds = { 0, 3, 8, 15, 25, 40 };

    [Serializable]
    private class SaveData
    {
        public int done;
        public List<Mission> missions = new List<Mission>();
    }

    private MissionSettings settings = new MissionSettings();
    private SaveData data = new SaveData();
    private bool dirty;
    private int damageFreeStart;

    public IReadOnlyList<Mission> Missions => data.missions;
    public int DoneCount => data.done;
    public int CompletedThisRun { get; private set; }
    public int EarnedThisRun { get; private set; }
    public string RankName => RankNames[Rank];

    public static string GetRankName(int rank)
    {
        return RankNames[Mathf.Clamp(rank, 0, RankNames.Length - 1)];
    }

    /// <summary>Nome da proxima patente (null na ultima).</summary>
    public string NextRankName => Rank + 1 < RankNames.Length ? RankNames[Rank + 1] : null;
    public int MissionsToNextRank => Rank + 1 < RankThresholds.Length ? RankThresholds[Rank + 1] - data.done : 0;

    /// <summary>Avanco dentro da patente atual, de 0 a 1.</summary>
    public float RankProgress => Rank + 1 < RankThresholds.Length
        ? Mathf.InverseLerp(RankThresholds[Rank], RankThresholds[Rank + 1], data.done)
        : 1f;

    /// <summary>Missao cumprida e suas moedas.</summary>
    public event Action<Mission> MissionCompleted;
    /// <summary>Nova patente e o bonus em moedas.</summary>
    public event Action<string, int> RankReached;

    public int Rank
    {
        get
        {
            int rank = 0;
            for (int i = 0; i < RankThresholds.Length; i++)
            {
                if (data.done >= RankThresholds[i]) rank = i;
            }
            return rank;
        }
    }

    private void Awake()
    {
        Instance = this;
        Load();
    }

    public void Setup(MissionSettings newSettings)
    {
        if (newSettings != null) settings = newSettings;

        // Troca as missoes ja cumpridas e completa a lista (com as recompensas ja configuradas)
        data.missions.RemoveAll(m => m.completed);
        while (data.missions.Count < ActiveCount) data.missions.Add(CreateMission());

        foreach (Mission mission in data.missions)
        {
            if (Rules[mission.type].inRun) mission.progress = 0;
        }

        dirty = true;
        Save();
    }

    /// <summary>Soma ao progresso das missoes desse tipo.</summary>
    public static void Report(MissionType type, int amount = 1)
    {
        if (Instance != null && amount > 0) Instance.Advance(type, amount, false);
    }

    /// <summary>Registra um valor alcancado (vale o maior).</summary>
    public static void ReportBest(MissionType type, int value)
    {
        if (Instance != null) Instance.Advance(type, value, true);
    }

    /// <summary>Distancia atual da corrida.</summary>
    public static void ReportDistance(int previous, int current)
    {
        Report(MissionType.Distance, current - previous);
        ReportBest(MissionType.DistanceInRun, current);
        if (Instance != null) ReportBest(MissionType.NoDamage, current - Instance.damageFreeStart);
    }

    /// <summary>O jogador levou dano: recomeca a contagem sem dano.</summary>
    public static void ReportDamage()
    {
        if (Instance == null || ScoreManager.Instance == null) return;

        Instance.damageFreeStart = ScoreManager.Instance.CurrentDistance;
        foreach (Mission mission in Instance.data.missions)
        {
            if (mission.type == MissionType.NoDamage && !mission.completed) mission.progress = 0;
        }
    }

    private void Advance(MissionType type, int value, bool best)
    {
        if (GameManager.Instance != null && (!GameManager.Instance.IsGameStarted || GameManager.Instance.IsGameOver)) return;

        foreach (Mission mission in data.missions)
        {
            if (mission.type != type || mission.completed) continue;

            int progress = Mathf.Min(mission.target, best ? Mathf.Max(mission.progress, value) : mission.progress + value);
            if (progress == mission.progress) continue;

            mission.progress = progress;
            dirty = true;
            if (progress >= mission.target) Complete(mission);
        }
    }

    private void Complete(Mission mission)
    {
        int previousRank = Rank;
        mission.completed = true;
        data.done++;
        CompletedThisRun++;
        Pay(mission.reward);

        PlaySound(settings.completeSFX);
        MissionCompleted?.Invoke(mission);

        if (Rank > previousRank)
        {
            int bonus = settings.rankBonus * Rank;
            Pay(bonus);
            PlaySound(settings.rankSFX);
            RankReached?.Invoke(RankName, bonus);
        }

        Save();
    }

    private void Pay(int amount)
    {
        EarnedThisRun += amount;
        if (ScoreManager.Instance != null) ScoreManager.Instance.AddSavedCoins(amount);
    }

    private Mission CreateMission()
    {
        MissionType type = ChooseType();
        Rule rule = Rules[type];
        int rank = Rank;

        int target = rule.start + rule.step * rank;
        if (rule.max > 0) target = Mathf.Min(target, rule.max);

        return new Mission { type = type, target = target, reward = settings.rewardBase + settings.rewardPerRank * rank };
    }

    private MissionType ChooseType()
    {
        if (data.done == 0 && data.missions.Count < FirstMissions.Length)
        {
            foreach (MissionType first in FirstMissions)
            {
                if (!HasType(first)) return first;
            }
        }

        List<MissionType> options = new List<MissionType>();
        foreach (MissionType type in Rules.Keys)
        {
            if (!HasType(type)) options.Add(type);
        }

        return options[UnityEngine.Random.Range(0, options.Count)];
    }

    private bool HasType(MissionType type)
    {
        return data.missions.Exists(m => m.type == type);
    }

    /// <summary>Missao em aberto mais perto do fim (null se nenhuma avancou).</summary>
    public Mission GetClosest()
    {
        Mission closest = null;
        float best = 0f;
        foreach (Mission mission in data.missions)
        {
            float ratio = (float)mission.progress / Mathf.Max(1, mission.target);
            if (mission.completed || ratio <= best) continue;

            best = ratio;
            closest = mission;
        }

        return closest;
    }

    private void PlaySound(AudioClip clip)
    {
        if (AudioManager.Instance != null && clip != null) AudioManager.Instance.PlaySFX(clip);
    }

    private void Load()
    {
        string json = PlayerPrefs.GetString(SaveKey, "");
        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                data = JsonUtility.FromJson<SaveData>(json) ?? new SaveData();
            }
            catch (ArgumentException)
            {
                data = new SaveData();
            }
        }

        // Descarta missoes invalidas (gravadas por outra versao do jogo)
        if (data.missions == null) data.missions = new List<Mission>();
        data.missions.RemoveAll(m => m == null || !Rules.ContainsKey(m.type) || m.target <= 0);
    }

    public void Save()
    {
        if (!dirty) return;

        dirty = false;
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) Save();
    }

    private void OnDestroy()
    {
        Save();
        if (Instance == this) Instance = null;
    }
}
