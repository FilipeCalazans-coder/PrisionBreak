using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

public enum PropSet
{
    Cells,   // corredor das celas
    Storage, // deposito
    Yard     // patio
}

/// <summary>
/// Visual de um trecho da fuga: cores, luz, fundo e objetos.
/// </summary>
[Serializable]
public class BiomeTheme
{
    public string title = "CELAS";

    [Header("Cores")]
    [Tooltip("Cor da luz ambiente.")]
    public Color ambient = new Color(0.84f, 0.88f, 1f);
    [Tooltip("Cor das luminarias.")]
    public Color lamp = new Color(1f, 0.76f, 0.42f);
    [Tooltip("Tom do piso e das paredes.")]
    public Color terrain = Color.white;
    [Tooltip("Tom do fundo da prisao.")]
    public Color background = Color.white;
    [Tooltip("Ceu aberto: mostra a cidade no lugar do fundo da prisao.")]
    public bool openSky;

    [Header("Objetos (1 = chance normal, 0 = nao aparece)")]
    public PropSet props = PropSet.Cells;
    public float crates = 1f;
    public float buckets = 1f;
    public float rats = 1f;
    public float barrels = 1f;
    public float carts = 1f;
    [Tooltip("Distancia entre decoracoes em relacao ao normal (menor = mais decoracao).")]
    public float decorationSpacing = 1f;
}

/// <summary>
/// Ajustes dos biomas, exibidos no Inspector do GameManager.
/// </summary>
[Serializable]
public class BiomeVisualSettings
{
    public bool enabled = true;
    [Tooltip("Duracao da troca de cores (segundos).")]
    public float fadeDuration = 2.5f;

    [Tooltip("Na mesma ordem do BiomeManager, que define as distancias e os blocos.")]
    public List<BiomeTheme> themes = new List<BiomeTheme>
    {
        new BiomeTheme { title = "CELAS", carts = 0.3f, barrels = 0.5f, buckets = 1.5f },
        new BiomeTheme
        {
            title = "DEPÓSITO",
            ambient = new Color(1f, 0.87f, 0.7f),
            lamp = new Color(1f, 0.62f, 0.22f),
            terrain = new Color(1f, 0.85f, 0.7f),
            background = new Color(1f, 0.8f, 0.6f),
            props = PropSet.Storage,
            crates = 1.6f, carts = 2.5f, buckets = 0.4f, rats = 0.7f,
            decorationSpacing = 0.6f
        },
        new BiomeTheme
        {
            title = "PÁTIO",
            ambient = new Color(0.68f, 0.78f, 1f),
            lamp = new Color(0.72f, 0.88f, 1f),
            terrain = new Color(0.72f, 0.86f, 0.95f),
            openSky = true,
            props = PropSet.Yard,
            barrels = 2.2f, rats = 1.4f, buckets = 0f, carts = 0.8f,
            decorationSpacing = 0.85f
        }
    };
}

/// <summary>
/// Troca o visual conforme a distancia percorrida, sem mudar os blocos da fase.
/// So mexe na cor da luz: a intensidade pertence ao apagao. Adicionado pelo GameManager.
/// </summary>
public class BiomeVisuals : MonoBehaviour
{
    private static BiomeVisuals instance;

    private readonly List<Tilemap> terrain = new List<Tilemap>();
    private readonly List<SpriteRenderer> background = new List<SpriteRenderer>();
    private BiomeVisualSettings settings;
    private CityBackdrop city;
    private Light2D ambient;
    private int current;
    private float blend = 1f;
    private Look from;
    private Look shown;

    private struct Look
    {
        public Color ambient;
        public Color lamp;
        public Color terrain;
        public Color background;
        public float sky;

        public static Look Of(BiomeTheme theme)
        {
            return new Look
            {
                ambient = theme.ambient,
                lamp = theme.lamp,
                terrain = theme.terrain,
                background = theme.background,
                sky = theme.openSky ? 1f : 0f
            };
        }

        public static Look Lerp(Look a, Look b, float t)
        {
            return new Look
            {
                ambient = Color.Lerp(a.ambient, b.ambient, t),
                lamp = Color.Lerp(a.lamp, b.lamp, t),
                terrain = Color.Lerp(a.terrain, b.terrain, t),
                background = Color.Lerp(a.background, b.background, t),
                sky = Mathf.Lerp(a.sky, b.sky, t)
            };
        }
    }

    /// <summary>Tema atual. Null se os biomas estiverem desligados.</summary>
    public static BiomeTheme Current => instance != null ? instance.settings.themes[instance.current] : null;

    public void Setup(BiomeVisualSettings newSettings)
    {
        settings = newSettings ?? new BiomeVisualSettings();
        if (!settings.enabled || settings.themes == null || settings.themes.Count == 0)
        {
            enabled = false;
            return;
        }

        instance = this;
        foreach (Light2D light in FindObjectsByType<Light2D>(FindObjectsSortMode.None))
        {
            if (light.lightType == Light2D.LightType.Global) ambient = light;
        }

        // Os blocos sao criados pelo pool antes deste ponto
        terrain.AddRange(FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None));

        bool hasSky = settings.themes.Exists(theme => theme.openSky);
        if (hasSky && Camera.main != null) city = CityBackdrop.Create(transform, Camera.main);
    }

    private void Start()
    {
        if (!enabled) return;

        from = shown = LookOf(settings.themes[0]);
        Apply();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Update()
    {
        if (BiomeManager.Instance == null || ScoreManager.Instance == null || GameManager.Instance == null || !GameManager.Instance.IsGameStarted) return;

        int index = Mathf.Min(BiomeManager.Instance.CurrentIndex, settings.themes.Count - 1);
        if (index != current)
        {
            current = index;
            from = shown;
            blend = 0f;
            if (!GameManager.Instance.IsGameOver) ScoreManager.Instance.ShowBanner(settings.themes[index].title, settings.themes[index].lamp, null);
        }

        if (blend >= 1f) return;

        blend = Mathf.Min(1f, blend + Time.deltaTime / Mathf.Max(0.1f, settings.fadeDuration));
        shown = Look.Lerp(from, LookOf(settings.themes[current]), Mathf.SmoothStep(0f, 1f, blend));
        Apply();
    }

    private Look LookOf(BiomeTheme theme)
    {
        Look look = Look.Of(theme);
        if (city == null) look.sky = 0f;
        return look;
    }

    private void Apply()
    {
        if (ambient != null) ambient.color = shown.ambient;
        if (PrisonLighting.Instance != null)
        {
            PrisonLighting.Instance.LampColor = shown.lamp;
            PrisonLighting.Instance.OutdoorAmount = shown.sky;
        }

        foreach (Tilemap map in terrain)
        {
            if (map != null) map.color = shown.terrain;
        }

        // As copias do fundo nascem no Start do ParallaxLayer
        if (background.Count == 0) FindBackground();
        Color tint = shown.background;
        tint.a = 1f - shown.sky;
        foreach (SpriteRenderer sprite in background)
        {
            if (sprite != null) sprite.color = tint;
        }

        if (city != null) city.SetVisibility(shown.sky);
    }

    private void FindBackground()
    {
        foreach (ParallaxLayer layer in FindObjectsByType<ParallaxLayer>(FindObjectsSortMode.None))
        {
            Transform root = layer.transform.parent != null ? layer.transform.parent : layer.transform;
            background.AddRange(root.GetComponentsInChildren<SpriteRenderer>(true));
        }
    }
}

/// <summary>
/// Cidade ao fundo, em camadas que andam mais devagar que a fase (Night City, de stext25).
/// Nao recebe as luzes da prisao: esta longe.
/// </summary>
public class CityBackdrop : MonoBehaviour
{
    private const float Scale = 1.6f;

    // Base de cada camada em relacao ao centro da tela: a cerca fica logo acima do piso
    private static readonly float[] Bottoms = { -9f, -10.5f, -10.5f, -4.7f };
    private static readonly float[] Speeds = { 0f, 0.06f, 0.14f, 0.3f };
    private static readonly Color[] Tints =
    {
        new Color(0.36f, 0.5f, 0.95f), // o ceu de por do sol vira noite
        new Color(0.4f, 0.36f, 0.5f),
        new Color(0.5f, 0.45f, 0.55f),
        Color.white
    };

    private readonly List<SpriteRenderer> layers = new List<SpriteRenderer>();
    private Camera view;
    private float visibility;

    public static CityBackdrop Create(Transform parent, Camera camera)
    {
        GameObject go = new GameObject("Cidade");
        go.transform.SetParent(parent, false);

        CityBackdrop backdrop = go.AddComponent<CityBackdrop>();
        backdrop.view = camera;

        Material source = Resources.Load<Material>("GlowSprite");
        Material unlit = null;
        if (source != null)
        {
            unlit = new Material(source) { name = "Cidade" };
            unlit.SetColor("_Color", Color.white);
        }

        for (int i = 0; i < Speeds.Length; i++)
        {
            Sprite sprite = Resources.Load<Sprite>("City/city_" + i);
            if (sprite == null) continue;

            SpriteRenderer layer = new GameObject("Camada" + i).AddComponent<SpriteRenderer>();
            layer.transform.SetParent(go.transform, false);
            layer.transform.localScale = new Vector3(Scale, Scale, 1f);
            layer.sprite = sprite;
            layer.drawMode = SpriteDrawMode.Tiled;
            layer.size = new Vector2(sprite.bounds.size.x * 5f, sprite.bounds.size.y);
            layer.sortingLayerName = "Cenario";
            layer.sortingOrder = 1 + i;
            if (unlit != null) layer.sharedMaterial = unlit;
            backdrop.layers.Add(layer);
        }

        // Sem a arte da cidade, o fundo da prisao continua
        if (backdrop.layers.Count < Speeds.Length)
        {
            Destroy(go);
            return null;
        }

        backdrop.SetVisibility(0f);
        return backdrop;
    }

    public void SetVisibility(float amount)
    {
        visibility = amount;
        Refresh();
    }

    private void Refresh()
    {
        // No apagao a cidade tambem escurece, para valer a luz do jogador
        float power = PrisonLighting.Instance != null ? Mathf.Lerp(0.2f, 1f, PrisonLighting.Instance.Power) : 1f;
        for (int i = 0; i < layers.Count; i++)
        {
            Color color = Tints[i] * power;
            color.a = visibility;
            layers[i].color = color;
            layers[i].enabled = visibility > 0.001f;
        }
    }

    private void LateUpdate()
    {
        if (view == null || layers.Count == 0 || !layers[0].enabled) return;

        Refresh();

        Vector3 center = view.transform.position;
        for (int i = 0; i < layers.Count; i++)
        {
            float tile = layers[i].sprite.bounds.size.x * Scale;
            float offset = Mathf.Repeat(center.x * Speeds[i], tile);
            float half = layers[i].sprite.bounds.size.y * Scale * 0.5f;
            layers[i].transform.position = new Vector3(center.x - offset, center.y + Bottoms[i] + half, 0f);
        }
    }
}
