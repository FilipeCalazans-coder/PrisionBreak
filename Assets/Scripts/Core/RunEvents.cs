using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Random = UnityEngine.Random;

public enum RunEventType
{
    Blackout,    // apagao: so se ve perto do jogador, moedas em dobro
    Searchlight, // holofotes: deslize para nao ser visto
    MassEscape   // fuga em massa: detentos correm e deixam moedas
}

/// <summary>
/// Ajustes dos eventos de corrida, exibidos no Inspector do ScoreManager.
/// </summary>
[Serializable]
public class RunEventSettings
{
    [Header("Frequencia")]
    public bool enabled = true;
    [Tooltip("Distancia do primeiro evento.")]
    public float firstDistance = 250f;
    [Tooltip("Distancia minima e maxima entre um evento e o proximo.")]
    public Vector2 interval = new Vector2(220f, 320f);
    [Tooltip("O guarda-chefe aparece a cada tantos metros (0 desliga).")]
    public float bossInterval = 1000f;

    [Header("Apagao")]
    public float blackoutDuration = 10f;
    [Tooltip("Luz do cenario durante o apagao.")]
    [Range(0f, 1f)]
    public float blackoutLight = 0.06f;
    [Tooltip("Alcance da luz em volta do jogador.")]
    public float blackoutRadius = 14f;

    [Header("Holofotes")]
    public int searchlightSweeps = 4;
    [Tooltip("Velocidade do feixe em relacao a tela.")]
    public float searchlightSpeed = 11f;
    [Tooltip("Moedas por escapar de todos os feixes.")]
    public int searchlightReward = 60;

    [Header("Fuga em massa")]
    public float escapeDuration = 8f;
    [Tooltip("Intervalo entre as moedas deixadas.")]
    public float escapeCoinInterval = 0.16f;

    [Header("Guarda-chefe")]
    public int bossHealth = 3;
    [Tooltip("Cassetetes por rodada, antes de cansar.")]
    public int bossThrows = 3;
    [Tooltip("Tempo que ele fica cansado, ao alcance do soco.")]
    public float bossTiredTime = 2.6f;
    [Tooltip("Rodadas ate ele desistir.")]
    public int bossRounds = 4;
    public int bossReward = 300;

    [Header("Sons (opcionais)")]
    public AudioClip warningSFX;
    public AudioClip blackoutSFX;
    public AudioClip spottedSFX;
    public AudioClip rewardSFX;
    public AudioClip throwSFX;
    public AudioClip bossHitSFX;
}

/// <summary>
/// Sorteia e conduz os eventos da corrida. Adicionado pelo ScoreManager.
/// </summary>
public class RunEvents : MonoBehaviour
{
    private static readonly Color WarnColor = new Color(1f, 0.55f, 0.25f);
    private static readonly Color GoodColor = new Color(0.45f, 0.95f, 0.5f);

    private RunEventSettings settings = new RunEventSettings();
    private PlayerController player;
    private Camera mainCamera;
    private Light2D globalLight;
    private float originalIntensity = 1f;
    private float nextEvent;
    private float nextBoss;
    private Coroutine running;
    private RunEventType? lastEvent;
    private readonly List<GameObject> spawned = new List<GameObject>();

    /// <summary>Um evento (ou o chefe) esta em andamento.</summary>
    public bool IsRunning => running != null;

    public void Setup(RunEventSettings newSettings)
    {
        if (newSettings != null) settings = newSettings;
        nextEvent = settings.firstDistance;
        nextBoss = settings.bossInterval;
    }

    private bool IsRunActive => player != null && !player.IsCaptured
        && (GameManager.Instance == null || (GameManager.Instance.IsGameStarted && !GameManager.Instance.IsGameOver));

    private void Update()
    {
        if (!settings.enabled || ScoreManager.Instance == null) return;

        if (player == null)
        {
            player = FindFirstObjectByType<PlayerController>();
            mainCamera = Camera.main;
        }

        // Captura e fim de jogo encerram o evento na hora
        if (!IsRunActive)
        {
            if (running != null) Abort();
            return;
        }

        if (running != null) return;

        float distance = ScoreManager.Instance.CurrentDistance;
        if (settings.bossInterval > 0f && distance >= nextBoss)
        {
            nextBoss += settings.bossInterval;
            nextEvent = Mathf.Max(nextEvent, distance + settings.interval.x);
            StartBoss();
        }
        else if (distance >= nextEvent)
        {
            // Perto do chefe, o evento fica para depois dele
            if (settings.bossInterval > 0f && nextBoss - distance < 120f)
            {
                nextEvent = nextBoss + settings.interval.x;
                return;
            }

            nextEvent = distance + Random.Range(settings.interval.x, settings.interval.y);
            StartEvent(ChooseEvent());
        }
    }

    private RunEventType ChooseEvent()
    {
        Array types = Enum.GetValues(typeof(RunEventType));
        RunEventType type;
        do
        {
            type = (RunEventType)types.GetValue(Random.Range(0, types.Length));
        }
        while (type == lastEvent);

        lastEvent = type;
        return type;
    }

    public void StartEvent(RunEventType type)
    {
        if (running != null) return;

        switch (type)
        {
            case RunEventType.Blackout: running = StartCoroutine(Run(BlackoutRoutine())); break;
            case RunEventType.Searchlight: running = StartCoroutine(Run(SearchlightRoutine())); break;
            default: running = StartCoroutine(Run(EscapeRoutine())); break;
        }
    }

    public void StartBoss()
    {
        if (running == null) running = StartCoroutine(Run(BossRoutine()));
    }

    private IEnumerator Run(IEnumerator routine)
    {
        yield return routine;
        Cleanup();
        running = null;
    }

    private void Abort()
    {
        StopAllCoroutines();
        running = null;
        Cleanup();
    }

    private void Cleanup()
    {
        foreach (GameObject go in spawned)
        {
            if (go != null) Destroy(go);
        }
        spawned.Clear();

        if (globalLight != null) globalLight.intensity = originalIntensity;
        SetPower(1f);
        if (ScoreManager.Instance != null) ScoreManager.Instance.EventCoinFactor = 1;
    }

    private void OnDestroy()
    {
        if (globalLight != null) globalLight.intensity = originalIntensity;
    }

    private void Announce(string text, Color color, AudioClip sound)
    {
        ScoreManager.Instance.ShowBanner(text, color, sound);
    }

    private static void PlaySound(AudioClip clip)
    {
        if (AudioManager.Instance != null && clip != null) AudioManager.Instance.PlaySFX(clip);
    }

    // Luminarias e celas apagam junto
    private static void SetPower(float power)
    {
        if (PrisonLighting.Instance != null) PrisonLighting.Instance.Power = power;
    }

    private void Reward(int coins, string text)
    {
        ScoreManager.Instance.AddCoins(coins);
        Announce($"{text} +{coins}", GoodColor, settings.rewardSFX);
    }

    #region APAGAO

    private IEnumerator BlackoutRoutine()
    {
        if (globalLight == null)
        {
            foreach (Light2D light in FindObjectsByType<Light2D>(FindObjectsSortMode.None))
            {
                if (light.lightType != Light2D.LightType.Global) continue;

                globalLight = light;
                originalIntensity = light.intensity;
            }
        }

        if (globalLight == null) yield break;

        Announce("APAGÃO! MOEDAS EM DOBRO", WarnColor, settings.warningSFX);

        // Pisca antes de apagar
        float[] flicker = { 0.4f, 1f, 0.3f, 0.8f, 0.2f };
        foreach (float level in flicker)
        {
            globalLight.intensity = originalIntensity * level;
            SetPower(level);
            yield return new WaitForSeconds(0.14f);
        }

        SetPower(0f);
        PlaySound(settings.blackoutSFX);
        ScoreManager.Instance.EventCoinFactor = 2;

        GameObject lamp = new GameObject("LuzDoApagao");
        spawned.Add(lamp);
        Light2D point = lamp.AddComponent<Light2D>();
        point.lightType = Light2D.LightType.Point;
        point.pointLightOuterRadius = settings.blackoutRadius;
        point.pointLightInnerRadius = settings.blackoutRadius * 0.35f;
        point.falloffIntensity = 0.55f;
        point.color = new Color(1f, 0.93f, 0.78f);
        point.intensity = 1f;

        float elapsed = 0f;
        while (elapsed < settings.blackoutDuration)
        {
            elapsed += Time.deltaTime;

            float fade = Mathf.Clamp01(elapsed / 0.3f) * Mathf.Clamp01((settings.blackoutDuration - elapsed) / 0.6f);
            globalLight.intensity = Mathf.Lerp(originalIntensity, originalIntensity * settings.blackoutLight, fade);
            SetPower(1f - fade);
            point.intensity = fade * (0.95f + Mathf.PerlinNoise(Time.time * 6f, 0f) * 0.1f);

            // Ilumina mais a frente, para dar tempo de reagir
            lamp.transform.position = player.transform.position + new Vector3(3.5f, 0.5f, 0f);
            yield return null;
        }

        globalLight.intensity = originalIntensity;
    }

    #endregion

    #region HOLOFOTES

    private IEnumerator SearchlightRoutine()
    {
        Announce("HOLOFOTES! DESLIZE", WarnColor, settings.warningSFX);
        yield return new WaitForSeconds(1.6f);

        GameObject go = new GameObject("Holofote");
        spawned.Add(go);
        SpriteRenderer beam = go.AddComponent<SpriteRenderer>();
        beam.sprite = RunEventArt.Beam;
        beam.sortingLayerName = "Player";
        beam.sortingOrder = 8;

        bool seen = false;
        for (int i = 0; i < settings.searchlightSweeps; i++)
        {
            float half = mainCamera.orthographicSize * mainCamera.aspect;
            float offset = half + 2f;
            bool caught = false;

            while (offset > -half - 2f)
            {
                offset -= settings.searchlightSpeed * Time.deltaTime;
                float x = mainCamera.transform.position.x + offset;
                go.transform.position = new Vector3(x, mainCamera.transform.position.y, 0f);
                go.transform.localScale = new Vector3(1f, mainCamera.orthographicSize * 2f / beam.sprite.bounds.size.y, 1f);

                if (!caught && Mathf.Abs(x - player.transform.position.x) < RunEventArt.BeamHalfWidth && CanBeSeen())
                {
                    caught = true;
                    seen = true;
                    Spot();
                }

                beam.color = caught ? new Color(1f, 0.25f, 0.2f, 0.55f) : new Color(1f, 0.95f, 0.65f, 0.42f);
                yield return null;
            }

            yield return new WaitForSeconds(0.45f);
        }

        if (!seen) Reward(settings.searchlightReward, "NINGUÉM TE VIU!");
    }

    // Deslizando, disfarcado ou protegido, o feixe nao revela
    private bool CanBeSeen()
    {
        return !player.IsSliding && (PowerUpManager.Instance == null || !PowerUpManager.Instance.IgnoresDamage);
    }

    private void Spot()
    {
        PlaySound(settings.spottedSFX);
        Vfx.Attach("alert-exclaim", player.transform, new Vector3(0.4f, 1.4f, 0f), 1f, false, 8);
        ScoreManager.Instance.ShowWorldText(player.transform.position, "VISTO!", new Color(1f, 0.35f, 0.3f));
        if (ScreenDamageFX.Instance != null) ScreenDamageFX.Instance.TriggerShake(0.15f, 0.15f);

        // Nao tira vida: chama o guarda ou o faz ganhar terreno
        if (PursuerGuard.Instance != null) PursuerGuard.Instance.RegisterMistake();
    }

    #endregion

    #region FUGA EM MASSA

    private IEnumerator EscapeRoutine()
    {
        Announce("FUGA EM MASSA!", GoodColor, settings.warningSFX);

        GameObject coinPrefab = ObjectPooler.Instance != null ? ObjectPooler.Instance.GetPrefab("Coin") : null;
        float elapsed = 0f;
        float coinTimer = 0.8f;
        float runnerTimer = 0f;
        float wave = 0f;

        while (elapsed < settings.escapeDuration)
        {
            elapsed += Time.deltaTime;
            coinTimer -= Time.deltaTime;
            runnerTimer -= Time.deltaTime;

            float right = mainCamera.transform.position.x + mainCamera.orthographicSize * mainCamera.aspect;

            if (coinTimer <= 0f && coinPrefab != null)
            {
                coinTimer = settings.escapeCoinInterval;
                wave += 0.55f;
                SpawnCoin(coinPrefab, right + 1.5f, wave);
            }

            if (runnerTimer <= 0f)
            {
                runnerTimer = 0.55f;
                SpawnRunner();
            }

            yield return null;
        }

        // Deixa os ultimos sairem da tela
        yield return new WaitForSeconds(2.5f);
    }

    private void SpawnCoin(GameObject prefab, float x, float wave)
    {
        if (!TryGetFloor(x, out float floor)) return;

        float y = floor + 0.9f + Mathf.Max(0f, Mathf.Sin(wave)) * 1.6f;
        if (Physics2D.OverlapCircle(new Vector2(x, y), 0.5f, LayerMask.GetMask("Ground", "Wall")) != null) return;

        GameObject coin = Instantiate(prefab, new Vector3(x, y, 0f), Quaternion.identity);
        coin.transform.localScale = Vector3.one * 0.73f;
        Destroy(coin, 8f);
    }

    private void SpawnRunner()
    {
        SpriteRenderer style = player.GetComponent<SpriteRenderer>();
        GameObject go = new GameObject("Fugitivo");
        spawned.Add(go);

        EscapeRunner runner = go.AddComponent<EscapeRunner>();
        runner.Setup(style, mainCamera, player.CurrentMoveSpeed + Random.Range(3f, 7f));
    }

    #endregion

    #region GUARDA-CHEFE

    private IEnumerator BossRoutine()
    {
        GameObject prefab = ObjectPooler.Instance != null ? BossGuard.FindPrefab() : null;
        if (prefab == null) yield break;

        Announce("GUARDA-CHEFE!", new Color(1f, 0.3f, 0.25f), settings.warningSFX);
        if (ScreenDamageFX.Instance != null) ScreenDamageFX.Instance.TriggerShake(0.5f, 0.25f);
        yield return new WaitForSeconds(0.8f);

        GameObject go = Instantiate(prefab, player.transform.position + Vector3.right * 22f, Quaternion.identity);
        spawned.Add(go);
        BossGuard boss = go.AddComponent<BossGuard>();
        boss.Setup(player, mainCamera, settings, spawned);

        while (boss != null && !boss.IsDefeated && !boss.IsGone) yield return null;

        if (boss != null && boss.IsDefeated)
        {
            Reward(settings.bossReward, "CHEFE DERROTADO!");
            spawned.Remove(go); // a animacao da derrota termina sozinha
            Destroy(go, 3f);
        }
        else
        {
            Announce("ELE VAI VOLTAR...", WarnColor, null);
        }

        yield return new WaitForSeconds(1f);
    }

    #endregion

    /// <summary>Topo do piso numa coordenada (de dentro do chao para cima).</summary>
    public static bool TryGetFloor(float x, out float y)
    {
        RaycastHit2D hit = Physics2D.Raycast(new Vector2(x, -1f), Vector2.up, 10f, LayerMask.GetMask("Ground"));
        y = hit.point.y;
        return hit.collider != null;
    }
}

/// <summary>
/// Detento da fuga em massa: corre ao fundo, so decoracao.
/// </summary>
public class EscapeRunner : MonoBehaviour
{
    private SpriteRenderer style;
    private SpriteRenderer sprite;
    private Camera mainCamera;
    private float speed;
    private float feet;

    public void Setup(SpriteRenderer source, Camera cam, float runSpeed)
    {
        style = source;
        mainCamera = cam;
        speed = runSpeed;

        CapsuleCollider2D body = source.GetComponent<CapsuleCollider2D>();
        feet = body != null ? body.size.y * 0.5f - body.offset.y : 0.93f;

        sprite = gameObject.AddComponent<SpriteRenderer>();
        sprite.sharedMaterial = source.sharedMaterial;
        sprite.sortingLayerID = source.sortingLayerID;
        sprite.sortingOrder = source.sortingOrder - 3;
        sprite.sprite = source.sprite;

        float shade = Random.Range(0.45f, 0.7f);
        sprite.color = new Color(shade, shade * Random.Range(0.85f, 1.1f), shade * Random.Range(0.9f, 1.25f));
        transform.localScale = Vector3.one * Random.Range(0.85f, 1f);

        float left = cam.transform.position.x - cam.orthographicSize * cam.aspect - 2f;
        transform.position = new Vector3(left, source.transform.position.y, 0f);
        if (RunEvents.TryGetFloor(left, out float floor)) transform.position = new Vector3(left, floor + feet, 0f);
    }

    private void Update()
    {
        if (style == null || Time.deltaTime <= 0f) return;

        Vector3 position = transform.position + Vector3.right * (speed * Time.deltaTime);
        if (RunEvents.TryGetFloor(position.x, out float floor))
        {
            position.y = Mathf.MoveTowards(position.y, floor + feet, 20f * Time.deltaTime);
        }
        transform.position = position;
        sprite.sprite = style.sprite;

        if (position.x > mainCamera.transform.position.x + mainCamera.orthographicSize * mainCamera.aspect + 3f) Destroy(gameObject);
    }
}

/// <summary>
/// Desenhos dos eventos, gerados por codigo.
/// </summary>
public static class RunEventArt
{
    public const float BeamHalfWidth = 0.9f;

    private static Sprite beam;
    private static Sprite baton;

    /// <summary>Feixe vertical: estreito em cima, aberto embaixo, com bordas suaves.</summary>
    public static Sprite Beam
    {
        get
        {
            if (beam != null) return beam;

            const int width = 64;
            const int height = 128;
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < height; y++)
            {
                float reach = Mathf.Lerp(0.5f, 0.12f, y / (height - 1f)); // y = 0 embaixo
                for (int x = 0; x < width; x++)
                {
                    float distance = Mathf.Abs((x + 0.5f) / width - 0.5f) / reach;
                    float alpha = distance >= 1f ? 0f : Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.55f, 1f, distance));
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            texture.Apply();
            beam = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), width / (BeamHalfWidth * 2.4f));
            return beam;
        }
    }

    /// <summary>Cassetete do guarda-chefe.</summary>
    public static Sprite Baton
    {
        get
        {
            if (baton != null) return baton;

            string[] rows =
            {
                ".KKKKKKKKKKKKK.",
                "KGGLLLLLGGKRRRK",
                "KGGGGGGGGGKRRRK",
                ".KKKKKKKKKKKKK."
            };

            Texture2D texture = new Texture2D(rows[0].Length, rows.Length, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < rows.Length; y++)
            {
                for (int x = 0; x < rows[0].Length; x++)
                {
                    char pixel = rows[y][x];
                    texture.SetPixel(x, rows.Length - 1 - y,
                        pixel == 'K' ? new Color(0.05f, 0.04f, 0.08f) :
                        pixel == 'G' ? new Color(0.3f, 0.3f, 0.38f) :
                        pixel == 'L' ? new Color(0.6f, 0.62f, 0.7f) :
                        pixel == 'R' ? new Color(0.8f, 0.2f, 0.2f) : Color.clear);
                }
            }

            texture.Apply();
            baton = Sprite.Create(texture, new Rect(0, 0, rows[0].Length, rows.Length), new Vector2(0.5f, 0.5f), 12f);
            return baton;
        }
    }
}
