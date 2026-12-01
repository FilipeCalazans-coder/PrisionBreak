using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Efeitos de impacto compartilhados: congelamento breve (hit stop), camera lenta, particulas e pulso de UI.
/// E criado sozinho na primeira chamada, entao nao precisa ser colocado na cena.
/// </summary>
public class GameFeel : MonoBehaviour
{
    private const float HitStopTimeScale = 0.02f;
    private const float CoinStreakWindow = 0.8f;
    private const int CoinStreakMax = 12;

    private static GameFeel instance;

    private float hitStopTimer;
    private float slowTimer;
    private float slowDuration;
    private float slowScale = 1f;
    private bool controllingTime;

    private float lastCoinTime = -10f;
    private int coinStreak;

    private ParticleSystem dust;
    private ParticleSystem sparkle;
    private readonly Dictionary<Transform, Coroutine> activePulses = new Dictionary<Transform, Coroutine>();
    private readonly Dictionary<Transform, Vector3> pulseBaseScales = new Dictionary<Transform, Vector3>();

    /// <summary>Instancia da cena atual (recriada a cada recarga de cena).</summary>
    public static GameFeel Instance
    {
        get
        {
            if (instance == null && Application.isPlaying)
            {
                instance = new GameObject("GameFeel").AddComponent<GameFeel>();
            }

            return instance;
        }
    }

    #region TEMPO

    /// <summary>Congela o jogo por um instante (segundos reais).</summary>
    public void HitStop(float duration)
    {
        hitStopTimer = Mathf.Max(hitStopTimer, duration);
    }

    /// <summary>Camera lenta que volta ao normal aos poucos (segundos reais).</summary>
    public void SlowMotion(float scale, float duration)
    {
        if (duration <= 0f) return;

        slowScale = Mathf.Clamp(scale, 0.05f, 1f);
        slowDuration = duration;
        slowTimer = duration;
    }

    private void Update()
    {
        bool runActive = GameManager.Instance == null
            || (GameManager.Instance.IsGameStarted && !GameManager.Instance.IsGameOver && !GameManager.Instance.IsPaused);

        // Menu, pausa e Game Over controlam o timeScale: aqui apenas descarta os efeitos pendentes
        if (!runActive)
        {
            hitStopTimer = 0f;
            slowTimer = 0f;
            controllingTime = false;
            return;
        }

        if (hitStopTimer > 0f)
        {
            hitStopTimer -= Time.unscaledDeltaTime;
            controllingTime = true;
            Time.timeScale = HitStopTimeScale;
        }
        else if (slowTimer > 0f)
        {
            slowTimer -= Time.unscaledDeltaTime;
            controllingTime = true;

            // Segura a lentidao na primeira metade e devolve a velocidade na segunda
            float remaining = Mathf.Clamp01(slowTimer / slowDuration);
            Time.timeScale = Mathf.Lerp(1f, slowScale, Mathf.Clamp01(remaining * 2f));
        }
        else if (controllingTime)
        {
            controllingTime = false;
            Time.timeScale = 1f;
        }
    }

    #endregion

    #region PARTICULAS

    /// <summary>Poeira rasteira nos pes (pulo, pouso, ground pound).</summary>
    public void Dust(Vector3 position, int count, float spread, SpriteRenderer style)
    {
        if (dust == null) dust = CreateParticles("Poeira", 1.2f, style);

        for (int i = 0; i < count; i++)
        {
            float side = (i % 2 == 0) ? 1f : -1f;
            Emit(dust, position + new Vector3(Random.Range(-0.3f, 0.3f), 0.1f, 0f),
                new Vector3(side * Random.Range(0.3f, 1f) * spread, Random.Range(0.4f, 0.35f + spread * 0.35f), 0f),
                Random.Range(0.12f, 0.28f), Random.Range(0.25f, 0.45f), new Color(0.78f, 0.76f, 0.86f, 0.9f));
        }
    }

    /// <summary>Estilhacos coloridos saindo em todas as direcoes.</summary>
    public void Burst(Vector3 position, int count, float speed, Color color, SpriteRenderer style)
    {
        if (sparkle == null) sparkle = CreateParticles("Brilho", 0.6f, style);

        for (int i = 0; i < count; i++)
        {
            Vector2 direction = Random.insideUnitCircle.normalized;
            Emit(sparkle, position, direction * Random.Range(0.4f, 1f) * speed,
                Random.Range(0.1f, 0.22f), Random.Range(0.2f, 0.4f), color);
        }
    }

    private static void Emit(ParticleSystem system, Vector3 position, Vector3 velocity, float size, float lifetime, Color color)
    {
        ParticleSystem.EmitParams p = new ParticleSystem.EmitParams
        {
            position = position,
            velocity = velocity,
            startSize = size,
            startLifetime = lifetime,
            startColor = color
        };
        system.Emit(p, 1);
    }

    private ParticleSystem CreateParticles(string systemName, float gravity, SpriteRenderer style)
    {
        GameObject go = new GameObject(systemName);
        go.transform.SetParent(transform, false);

        ParticleSystem system = go.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = system.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = gravity;
        main.maxParticles = 200;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = false;

        // Encolhe ate sumir
        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        // Usa o material do proprio sprite (garante que o shader exista na build)
        ParticleSystemRenderer particleRenderer = go.GetComponent<ParticleSystemRenderer>();
        if (style != null)
        {
            particleRenderer.sharedMaterial = style.sharedMaterial;
            particleRenderer.sortingLayerID = style.sortingLayerID;
            particleRenderer.sortingOrder = style.sortingOrder + 2;
        }

        system.Play();
        return system;
    }

    #endregion

    #region MOEDAS E UI

    /// <summary>Tom da proxima moeda: sobe a cada coleta em sequencia.</summary>
    public float NextCoinPitch()
    {
        coinStreak = (Time.time - lastCoinTime <= CoinStreakWindow) ? Mathf.Min(coinStreak + 1, CoinStreakMax) : 0;
        lastCoinTime = Time.time;
        return 1f + coinStreak * 0.06f;
    }

    /// <summary>Aumenta e devolve o tamanho de um elemento da UI.</summary>
    public void Pulse(Transform target, float amount, float duration)
    {
        if (target == null || !target.gameObject.activeInHierarchy) return;

        if (!pulseBaseScales.TryGetValue(target, out Vector3 baseScale))
        {
            baseScale = target.localScale;
            pulseBaseScales[target] = baseScale;
        }

        if (activePulses.TryGetValue(target, out Coroutine running) && running != null) StopCoroutine(running);
        activePulses[target] = StartCoroutine(PulseRoutine(target, baseScale, amount, duration));
    }

    private IEnumerator PulseRoutine(Transform target, Vector3 baseScale, float amount, float duration)
    {
        float t = 0f;
        while (t < 1f && target != null)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / Mathf.Max(0.01f, duration));
            target.localScale = baseScale * (1f + amount * (1f - t) * (1f - t));
            yield return null;
        }
    }

    #endregion
}
