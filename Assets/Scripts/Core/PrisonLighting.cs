using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Random = UnityEngine.Random;

/// <summary>
/// Ajustes da ambientacao, exibidos no Inspector do GameManager.
/// </summary>
[Serializable]
public class AmbienceSettings
{
    [Header("Luz geral")]
    public bool lights = true;
    [Tooltip("Luz ambiente (1 = cenario todo aceso, sem clima).")]
    [Range(0.2f, 1f)]
    public float ambientIntensity = 0.56f;
    public Color ambientColor = new Color(0.84f, 0.88f, 1f);
    [Tooltip("Luz suave que acompanha o jogador, para ele nunca sumir no escuro.")]
    public float playerLight = 0.45f;

    [Header("Luminarias do teto")]
    [Tooltip("Distancia entre um ponto de luz e o proximo.")]
    public float lampSpacing = 10.5f;
    public float lampIntensity = 1.5f;
    public Color lampColor = new Color(1f, 0.76f, 0.42f);
    [Tooltip("Feixe visivel no ar sob as luminarias (0 desliga e deixa mais leve).")]
    [Range(0f, 0.6f)]
    public float beamIntensity = 0.1f;

    [Header("Variacoes (chance de cada ponto)")]
    [Range(0f, 1f)] public float flickerChance = 0.16f;
    [Range(0f, 1f)] public float brokenChance = 0.12f;
    [Range(0f, 1f)] public float windowChance = 0.24f;

    [Header("Celas, moedas e guarda")]
    public float cellLight = 1.3f;
    public Color cellColor = new Color(1f, 0.52f, 0.2f);
    [Tooltip("Moedas e poderes brilham no escuro.")]
    public bool glowingPickups = true;
    [Tooltip("Giroflex do guarda perseguidor.")]
    public float guardLight = 1.3f;

    [Header("Pos-processamento")]
    [Tooltip("O visual fica em Resources/PrisonPostProcess.")]
    public bool postProcessing = true;
    [Tooltip("Reacoes a dano, guarda e poderes (0 desliga).")]
    [Range(0f, 1f)]
    public float reactions = 1f;
}

/// <summary>
/// Iluminacao da prisao: luz ambiente, luminarias presas ao teto das fases, janelas com luar,
/// celas acesas, giroflex do guarda e a luz do jogador. Adicionado pelo GameManager.
/// </summary>
public class PrisonLighting : MonoBehaviour
{
    public static PrisonLighting Instance;

    private const string CellSpriteName = "EnemiesCell_0";
    private const float SpawnMargin = 7f;
    private const float RecycleMargin = 14f;
    private const float PoleHeight = 7f;

    private enum LampKind { Normal, Flicker, Broken, Window }

    private class Lamp
    {
        public GameObject root;
        public SpriteRenderer sprite;
        public SpriteRenderer bulb;
        public SpriteRenderer pole;
        public Light2D cone;
        public Light2D glow;
        public LampKind kind;
        public float seed;
        public float strength;
        public float nextChange;
        public float level = 1f;
        public VfxInstance effect;
    }

    private static Material bulbMaterial;
    private static Material glowMaterial;
    private static bool glowLoaded;

    private readonly List<Lamp> active = new List<Lamp>();
    private readonly Stack<Lamp> pool = new Stack<Lamp>();

    private AmbienceSettings settings;
    private Camera mainCamera;
    private Light2D ambient;
    private Light2D playerLight;
    private Light2D guardLight;
    private Transform player;
    private int nextSlot = int.MinValue;
    private float alarm;

    /// <summary>Energia da prisao: 0 no apagao, 1 normal.</summary>
    public float Power { get; set; } = 1f;

    /// <summary>Cor das luminarias (muda com o bioma).</summary>
    public Color LampColor { get; set; }

    /// <summary>0 dentro da prisao, 1 a ceu aberto (sem janelas na parede do fundo).</summary>
    public float OutdoorAmount { get; set; }

    public void Setup(AmbienceSettings newSettings)
    {
        settings = newSettings ?? new AmbienceSettings();
        LampColor = settings.lampColor;
        Instance = this;
        mainCamera = Camera.main;

        if (!settings.lights)
        {
            enabled = false;
            return;
        }

        foreach (Light2D light in FindObjectsByType<Light2D>(FindObjectsSortMode.None))
        {
            if (light.lightType == Light2D.LightType.Global) ambient = light;
        }

        if (ambient != null)
        {
            ambient.intensity = settings.ambientIntensity;
            ambient.color = settings.ambientColor;
        }

        // Blocos que ja nasceram antes desta configuracao
        foreach (Chunk chunk in FindObjectsByType<Chunk>(FindObjectsSortMode.None)) PrepareChunk(chunk.gameObject);

        // ...e as moedas ja criadas pelo pool
        Material glow = GlowMaterial;
        if (glow == null) return;
        foreach (Coin coin in FindObjectsByType<Coin>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            SpriteRenderer sprite = coin.GetComponent<SpriteRenderer>();
            if (sprite != null) sprite.sharedMaterial = glow;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void LateUpdate()
    {
        if (mainCamera == null) return;

        UpdatePlayerLight();
        UpdateGuardLight();
        PlaceLamps();
        foreach (Lamp lamp in active) UpdateLamp(lamp);
    }

    #region LUZES SOLTAS

    private static Light2D CreatePoint(string lightName, Transform parent, float radius, Color color, float intensity)
    {
        GameObject go = new GameObject(lightName);
        go.transform.SetParent(parent, false);

        Light2D light = go.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.pointLightOuterRadius = radius;
        light.pointLightInnerRadius = radius * 0.15f;
        light.falloffIntensity = 0.6f;
        light.color = color;
        light.intensity = intensity;
        return light;
    }

    private void UpdatePlayerLight()
    {
        if (player == null)
        {
            PlayerController found = FindFirstObjectByType<PlayerController>();
            if (found == null) return;

            player = found.transform;
            playerLight = CreatePoint("LuzDoJogador", transform, 6.5f, new Color(0.95f, 0.96f, 1f), settings.playerLight);
        }

        playerLight.transform.position = player.position + new Vector3(1f, 0.4f, 0f);
    }

    // Vermelho e azul alternados, mais forte conforme o guarda chega perto
    private void UpdateGuardLight()
    {
        PursuerGuard guard = PursuerGuard.Instance;
        float threat = guard != null ? guard.ThreatLevel : 0f;
        alarm = Mathf.MoveTowards(alarm, threat, Time.deltaTime * 2f);

        if (guardLight == null)
        {
            if (guard == null) return;
            guardLight = CreatePoint("Giroflex", transform, 9f, Color.red, 0f);
        }

        guardLight.enabled = alarm > 0.01f;
        if (!guardLight.enabled || guard == null) return;

        float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * 7f);
        guardLight.transform.position = guard.transform.position + new Vector3(0.6f, 0.8f, 0f);
        guardLight.color = Color.Lerp(new Color(1f, 0.1f, 0.12f), new Color(0.15f, 0.3f, 1f), wave);
        guardLight.intensity = settings.guardLight * alarm * Mathf.Lerp(0.75f, 1.1f, Mathf.Abs(wave - 0.5f) * 2f);
    }

    #endregion

    #region LUMINARIAS E JANELAS

    private void PlaceLamps()
    {
        float half = mainCamera.orthographicSize * mainCamera.aspect;
        float left = mainCamera.transform.position.x - half;
        float right = mainCamera.transform.position.x + half;
        float spacing = Mathf.Max(4f, settings.lampSpacing);

        for (int i = active.Count - 1; i >= 0; i--)
        {
            if (active[i].root.transform.position.x > left - RecycleMargin) continue;

            if (active[i].effect != null && active[i].effect.IsAttachedTo(active[i].root.transform)) active[i].effect.Stop();
            active[i].effect = null;
            active[i].root.SetActive(false);
            pool.Push(active[i]);
            active.RemoveAt(i);
        }

        int firstSlot = Mathf.FloorToInt((left - SpawnMargin) / spacing);
        if (nextSlot < firstSlot) nextSlot = firstSlot;

        while (nextSlot * spacing < right + SpawnMargin)
        {
            TryPlace(nextSlot, nextSlot * spacing);
            nextSlot++;
        }
    }

    private void TryPlace(int slot, float x)
    {
        if (!RunEvents.TryGetFloor(x, out float floor)) return;

        RaycastHit2D hit = Physics2D.Raycast(new Vector2(x, floor + 0.1f), Vector2.up, 20f, LayerMask.GetMask("Ground"));
        bool open = hit.collider == null;
        float ceiling = open ? floor + PoleHeight : hit.point.y;
        float height = ceiling - floor;
        if (height < 3f || NearWall(x, ceiling)) return;

        // Mesmo ponto, mesma luz: o sorteio depende da posicao
        Random.State state = Random.state;
        Random.InitState(slot * 7919 + 17);
        float roll = Random.value;
        float seed = Random.value * 100f;
        Random.state = state;

        LampKind kind = LampKind.Normal;
        bool tall = height > 8f;
        if (tall && !open && OutdoorAmount <= 0f && roll < settings.windowChance) kind = LampKind.Window;
        else if (roll > 1f - settings.brokenChance) kind = LampKind.Broken;
        else if (roll > 1f - settings.brokenChance - settings.flickerChance) kind = LampKind.Flicker;

        Lamp lamp = pool.Count > 0 ? pool.Pop() : CreateLamp();
        lamp.kind = kind;
        lamp.seed = seed;
        lamp.level = 1f;
        lamp.nextChange = 0f;
        lamp.root.SetActive(true);
        Configure(lamp, x, floor, ceiling);
        SetPole(lamp, open ? PoleHeight : 0f);

        // Poeira no feixe do luar e fio partido soltando faiscas
        if (kind == LampKind.Window) lamp.effect = Vfx.Attach("dust-motes", lamp.root.transform, new Vector3(1.9f, -3.6f, 0f), 1.5f, false, -6);
        else if (kind == LampKind.Broken) lamp.effect = Vfx.Attach("broken-wire-sparks", lamp.root.transform, new Vector3(0.35f, -0.4f, 0f), 1f, false, 3);
        active.Add(lamp);
    }

    // Sem teto, a luminaria fica num poste
    private static void SetPole(Lamp lamp, float height)
    {
        if (lamp.pole == null)
        {
            if (height <= 0f) return;

            lamp.pole = new GameObject("Poste").AddComponent<SpriteRenderer>();
            lamp.pole.transform.SetParent(lamp.root.transform, false);
            lamp.pole.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 1f), 4f);
            lamp.pole.color = new Color(0.2f, 0.21f, 0.3f);
            lamp.pole.sortingLayerName = "Cenario";
            lamp.pole.sortingOrder = 5;
        }

        lamp.pole.enabled = height > 0f;
        lamp.pole.transform.localScale = new Vector3(0.25f, height, 1f);
    }

    // Encostada numa parede, a luz vazaria por dentro dela
    private static bool NearWall(float x, float ceiling)
    {
        const float clearance = 2.2f;
        int solid = LayerMask.GetMask("Ground", "Wall");
        Vector2 origin = new Vector2(x, ceiling - 0.6f);
        return Physics2D.Raycast(origin, Vector2.left, clearance, solid).collider != null
            || Physics2D.Raycast(origin, Vector2.right, clearance, solid).collider != null;
    }

    // Vidro aceso, acima de 1 em HDR: e o que o bloom espalha
    private static Material BulbMaterial
    {
        get
        {
            if (bulbMaterial == null)
            {
                Material source = Resources.Load<Material>("GlowSprite");
                if (source != null)
                {
                    bulbMaterial = new Material(source) { name = "Lampada" };
                    bulbMaterial.SetColor("_Color", new Color(3.2f, 2.9f, 2.4f, 1f));
                }
            }
            return bulbMaterial;
        }
    }

    private Lamp CreateLamp()
    {
        Lamp lamp = new Lamp { root = new GameObject("PontoDeLuz") };
        lamp.root.transform.SetParent(transform, false);

        lamp.sprite = new GameObject("Desenho").AddComponent<SpriteRenderer>();
        lamp.sprite.transform.SetParent(lamp.root.transform, false);

        lamp.bulb = new GameObject("Lampada").AddComponent<SpriteRenderer>();
        lamp.bulb.transform.SetParent(lamp.sprite.transform, false);
        if (BulbMaterial != null) lamp.bulb.sharedMaterial = BulbMaterial;

        lamp.cone = CreatePoint("Feixe", lamp.root.transform, 10f, Color.white, 1f);
        lamp.glow = CreatePoint("Brilho", lamp.root.transform, 2.2f, Color.white, 1f);
        return lamp;
    }

    private void Configure(Lamp lamp, float x, float floor, float ceiling)
    {
        float height = ceiling - floor;

        if (lamp.kind == LampKind.Window)
        {
            // Janela gradeada na parede do fundo: luar entrando em diagonal
            lamp.root.transform.position = new Vector3(x, floor + Mathf.Min(8f, height - 2.2f), 0f);
            SetSprite(lamp, PrisonArt.Window, PrisonArt.WindowLight, "Cenario", 5);
            lamp.sprite.transform.localPosition = Vector3.zero;

            SetCone(lamp.cone, new Color(0.5f, 0.68f, 1f), 11f, 16f, 46f, 24f);
            lamp.glow.color = new Color(0.55f, 0.7f, 1f);
            lamp.glow.pointLightOuterRadius = 2.6f;
            lamp.strength = settings.lampIntensity * 0.75f;
            return;
        }

        lamp.root.transform.position = new Vector3(x, ceiling, 0f);
        SetSprite(lamp, PrisonArt.Lamp, PrisonArt.LampLight, "Default", 2);
        lamp.sprite.transform.localPosition = Vector3.zero;
        lamp.sprite.transform.localRotation = Quaternion.Euler(0f, 0f, lamp.kind == LampKind.Broken ? 16f : 0f);

        SetCone(lamp.cone, LampColor, height * 1.15f + 4f, 40f, Mathf.Lerp(125f, 92f, Mathf.InverseLerp(3f, 11f, height)), 0f);
        lamp.cone.transform.localPosition = new Vector3(0f, -0.35f, 0f);
        lamp.glow.transform.localPosition = new Vector3(0f, -0.45f, 0f);
        lamp.glow.color = LampColor;
        lamp.glow.pointLightOuterRadius = 2.2f;

        // Teto baixo: a mesma luz ficaria forte demais
        lamp.strength = settings.lampIntensity * Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(3f, 10f, height));
    }

    private static void SetSprite(Lamp lamp, Sprite sprite, Sprite bulb, string layer, int order)
    {
        lamp.bulb.sprite = bulb;
        lamp.bulb.sortingLayerName = layer;
        lamp.bulb.sortingOrder = order + 1;
        lamp.sprite.sprite = sprite;
        lamp.sprite.sortingLayerName = layer;
        lamp.sprite.sortingOrder = order;
        lamp.sprite.transform.localRotation = Quaternion.identity;
    }

    private void SetCone(Light2D cone, Color color, float radius, float inner, float outer, float tilt)
    {
        cone.color = color;
        cone.pointLightOuterRadius = radius;
        cone.pointLightInnerRadius = radius * 0.35f;
        cone.pointLightInnerAngle = inner;
        cone.pointLightOuterAngle = outer;
        cone.falloffIntensity = 0.38f;
        cone.volumetricEnabled = settings.beamIntensity > 0f;
        cone.volumeIntensity = settings.beamIntensity;
        cone.transform.localPosition = Vector3.zero;

        // O cone aponta para cima por padrao
        cone.transform.localRotation = Quaternion.Euler(0f, 0f, 180f + tilt);
    }

    private void UpdateLamp(Lamp lamp)
    {
        switch (lamp.kind)
        {
            case LampKind.Flicker:
                if (Time.time >= lamp.nextChange)
                {
                    // Longos periodos acesa e rajadas curtas de falha
                    bool failing = Random.value < 0.45f;
                    lamp.level = failing ? Random.Range(0.08f, 0.5f) : 1f;
                    lamp.nextChange = Time.time + (failing ? Random.Range(0.03f, 0.1f) : Random.Range(0.08f, 1.4f));
                }
                break;

            case LampKind.Broken:
                // Quase apagada, com estalos de faisca
                if (Time.time >= lamp.nextChange)
                {
                    bool spark = lamp.level < 0.2f && Random.value < 0.5f;
                    lamp.level = spark ? Random.Range(0.5f, 0.9f) : 0.05f;
                    lamp.nextChange = Time.time + (spark ? 0.06f : Random.Range(0.4f, 1.8f));
                    if (spark && Time.timeScale > 0f) Sparks(lamp);
                }
                break;

            default:
                lamp.level = 1f - 0.04f * Mathf.PerlinNoise(Time.time * 2f, lamp.seed);
                break;
        }

        // O luar nao depende da energia
        float power = lamp.kind == LampKind.Window ? Mathf.Lerp(0.55f, 1f, Power) : Power;
        float level = lamp.level * power;

        // Alarme: as luminarias pulsam em vermelho
        Color baseColor = lamp.kind == LampKind.Window ? lamp.cone.color : LampColor;
        if (lamp.kind != LampKind.Window)
        {
            float pulse = alarm * (0.35f + 0.35f * Mathf.Sin(Time.time * 5f + lamp.seed));
            baseColor = Color.Lerp(LampColor, new Color(1f, 0.16f, 0.14f), pulse);
            lamp.cone.color = baseColor;
            lamp.glow.color = baseColor;
        }

        lamp.cone.intensity = lamp.strength * level;
        lamp.cone.volumeIntensity = settings.beamIntensity * Mathf.Clamp01(level);
        lamp.glow.intensity = lamp.strength * 0.9f * level;

        Color bulbColor = lamp.kind == LampKind.Window ? new Color(0.75f, 0.85f, 1f) : baseColor;
        bulbColor.a = Mathf.Clamp01(level);
        lamp.bulb.color = bulbColor;

        float tint = Mathf.Lerp(0.45f, 1f, level);
        lamp.sprite.color = new Color(tint, tint, tint);
        if (lamp.kind == LampKind.Window && OutdoorAmount > 0f) HideWindow(lamp);
    }

    // A ceu aberto nao ha parede para a janela
    private void HideWindow(Lamp lamp)
    {
        float visible = 1f - OutdoorAmount;
        Color color = lamp.sprite.color;
        color.a = visible;
        lamp.sprite.color = color;
        color = lamp.bulb.color;
        color.a *= visible;
        lamp.bulb.color = color;
        lamp.cone.intensity *= visible;
        lamp.cone.volumeIntensity *= visible;
        lamp.glow.intensity *= visible;

        if (visible > 0f || lamp.effect == null) return;
        if (lamp.effect.IsAttachedTo(lamp.root.transform)) lamp.effect.Stop();
        lamp.effect = null;
    }

    private void Sparks(Lamp lamp)
    {
        float distance = Mathf.Abs(lamp.root.transform.position.x - mainCamera.transform.position.x);
        if (distance > mainCamera.orthographicSize * mainCamera.aspect || player == null) return;

        GameFeel.Instance.Burst(lamp.root.transform.position + Vector3.down * 0.5f, 5, 3f, new Color(1f, 0.85f, 0.4f), player.GetComponent<SpriteRenderer>());
    }

    #endregion

    #region CELAS E ITENS

    /// <summary>Acende as celas de um bloco (uma vez por instancia do pool).</summary>
    public static void PrepareChunk(GameObject chunk)
    {
        if (Instance == null || Instance.settings == null || !Instance.settings.lights || Instance.settings.cellLight <= 0f) return;
        if (chunk == null || chunk.GetComponent<LitChunk>() != null) return;

        chunk.AddComponent<LitChunk>();
        foreach (SpriteRenderer cell in chunk.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (cell.sprite == null || cell.sprite.name != CellSpriteName) continue;

            Light2D light = CreatePoint("LuzDaCela", cell.transform, 5.2f, Instance.settings.cellColor, Instance.settings.cellLight);
            light.transform.localPosition = new Vector3(0f, 0.3f, 0f);

            // O interior e preto e nao refletiria nada: um brilho leve no ar
            light.volumetricEnabled = true;
            light.volumeIntensity = 0.09f;
            light.gameObject.AddComponent<CellFlame>().Setup(light, Instance.settings.cellLight);
        }
    }

    /// <summary>Material que brilha no escuro (moedas e poderes). Null se desligado.</summary>
    public static Material GlowMaterial
    {
        get
        {
            if (Instance == null || Instance.settings == null || !Instance.settings.lights || !Instance.settings.glowingPickups) return null;

            if (!glowLoaded || glowMaterial == null)
            {
                glowLoaded = true;
                glowMaterial = Resources.Load<Material>("GlowSprite");
            }
            return glowMaterial;
        }
    }

    #endregion
}

/// <summary>Marca um bloco que ja recebeu as luzes das celas.</summary>
public class LitChunk : MonoBehaviour
{
}

/// <summary>Luz tremula de dentro da cela, que apaga com a energia.</summary>
public class CellFlame : MonoBehaviour
{
    private Light2D target;
    private float intensity;
    private float seed;

    public void Setup(Light2D light, float baseIntensity)
    {
        target = light;
        intensity = baseIntensity;
        seed = Random.value * 50f;
    }

    private void Update()
    {
        float power = PrisonLighting.Instance != null ? Mathf.Lerp(0.25f, 1f, PrisonLighting.Instance.Power) : 1f;
        target.intensity = intensity * power * (0.82f + 0.18f * Mathf.PerlinNoise(Time.time * 3f, seed));
    }
}

/// <summary>
/// Desenhos da ambientacao em pixel art, gerados por codigo.
/// </summary>
public static class PrisonArt
{
    private static Sprite lamp;
    private static Sprite window;
    private static Sprite lampLight;
    private static Sprite windowLight;

    // Luminaria gradeada presa ao teto (pivo no topo)
    private static readonly string[] LampPixels =
    {
        ".......KK.......",
        ".......KK.......",
        "..KKKKKKKKKKKK..",
        ".KGGGGGGGGGGGGK.",
        "KGLLLLLLLLLLLLGK",
        "KKKKKKKKKKKKKKKK",
        "KWKWWKWWKWWKWWKK",
        ".KWKWWKWWKWWKWK.",
        "..KKKKKKKKKKKK.."
    };

    // Janela com grades e luar
    private static readonly string[] WindowPixels =
    {
        "KKKKKKKKKKKKKKKKKKKKKKKK",
        "KGGGGGGGGGGGGGGGGGGGGGGK",
        "KGKKKKKKKKKKKKKKKKKKKKGK",
        "KGKBBKKBBKKBBBKKBBKKBKGK",
        "KGKBBKKBBKKBMBKKBBKKBKGK",
        "KGKBBKKBBKKMMMKKBBKKBKGK",
        "KGKBBKKBBKKMMMKKBBKKBKGK",
        "KGKBBKKBBKKBMBKKBBKKBKGK",
        "KGKBBKKBBKKBBBKKBBKKBKGK",
        "KGKKKKKKKKKKKKKKKKKKKKGK",
        "KGKBBKKBBKKBBBKKBBKKBKGK",
        "KGKBBKKBBKKBBBKKBBKKBKGK",
        "KGKNNKKNNKKNNNKKNNKKNKGK",
        "KGKNNKKNNKKNNNKKNNKKNKGK",
        "KGKNNKKNNKKNNNKKNNKKNKGK",
        "KGKKKKKKKKKKKKKKKKKKKKGK",
        "KLLLLLLLLLLLLLLLLLLLLLLK",
        "KKKKKKKKKKKKKKKKKKKKKKKK"
    };

    public static Sprite Lamp => lamp != null ? lamp : lamp = Build(LampPixels, new Vector2(0.5f, 1f), 12f);
    public static Sprite LampLight => lampLight != null ? lampLight : lampLight = Build(LampPixels, new Vector2(0.5f, 1f), 12f, 'W');
    public static Sprite Window => window != null ? window : window = Build(WindowPixels, new Vector2(0.5f, 0.5f), 10f);
    public static Sprite WindowLight => windowLight != null ? windowLight : windowLight = Build(WindowPixels, new Vector2(0.5f, 0.5f), 10f, 'M');

    // Com "only", desenha so aquele pixel (a parte acesa)
    private static Sprite Build(string[] rows, Vector2 pivot, float pixelsPerUnit, char only = '\0')
    {
        Texture2D texture = new Texture2D(rows[0].Length, rows.Length, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[0].Length; x++) 
            {
                char pixel = rows[y][x];
                texture.SetPixel(x, rows.Length - 1 - y, only != '\0' && pixel != only ? Color.clear : ToColor(pixel));
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, rows[0].Length, rows.Length), pivot, pixelsPerUnit);
    }

    private static Color ToColor(char pixel)
    {
        switch (pixel)
        {
            case 'K': return new Color(0.05f, 0.05f, 0.1f);
            case 'G': return new Color(0.3f, 0.31f, 0.42f);
            case 'L': return new Color(0.5f, 0.52f, 0.64f);
            case 'W': return new Color(1f, 0.96f, 0.8f);
            case 'B': return new Color(0.35f, 0.5f, 0.85f);
            case 'M': return new Color(0.95f, 0.97f, 1f);
            case 'N': return new Color(0.2f, 0.3f, 0.6f);
            default: return Color.clear;
        }
    }
}
