using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ajustes do clima de tela, exibidos no Inspector do ScoreManager.
/// </summary>
[Serializable]
public class AtmosphereSettings
{
    [Tooltip("Opacidade maxima da sirene com o guarda bem perto (0 desliga).")]
    [Range(0f, 1f)]
    public float sirenIntensity = 0.45f;
    [Tooltip("Trocas de cor por segundo da sirene (valores altos incomodam a vista).")]
    [Range(0.2f, 2f)]
    public float sirenFrequency = 1.1f;
    [Tooltip("Som continuo enquanto a sirene aparece (opcional).")]
    public AudioClip sirenSFX;
    [Range(0f, 1f)]
    public float sirenVolume = 0.3f;
    [Tooltip("Opacidade das linhas de velocidade na furia (0 desliga).")]
    [Range(0f, 1f)]
    public float speedLinesIntensity = 0.5f;
    [Tooltip("Opacidade do tom azul com o tempo parado (0 desliga).")]
    [Range(0f, 1f)]
    public float timeStopIntensity = 0.08f;
}

/// <summary>
/// Clima da tela: luz de sirene na borda esquerda conforme o guarda se aproxima e linhas de velocidade na furia.
/// Criado em tempo de jogo pelo ScoreManager, atras dos demais elementos da HUD.
/// </summary>
public class ScreenAtmosphere : MonoBehaviour
{
    private static readonly Color SirenRed = new Color(1f, 0.12f, 0.15f);
    private static readonly Color SirenBlue = new Color(0.15f, 0.35f, 1f);
    private const int LineCount = 18;

    private static Sprite gradient;

    private class Line
    {
        public RectTransform rect;
        public Image image;
        public float speed;
        public float alpha;
    }

    private AtmosphereSettings settings;
    private RectTransform area;
    private Image siren;
    private LoopingSFX sirenSound;
    private float sirenLevel;
    private float sirenPhase;
    private Line[] lines;
    private float linesLevel;
    private Image frost;
    private float frostLevel;

    public static ScreenAtmosphere Create(RectTransform hud, AtmosphereSettings settings)
    {
        GameObject go = new GameObject("Clima", typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(hud, false);
        rect.SetAsFirstSibling();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        ScreenAtmosphere atmosphere = go.AddComponent<ScreenAtmosphere>();
        atmosphere.settings = settings ?? new AtmosphereSettings();
        atmosphere.area = rect;
        atmosphere.Build();
        return atmosphere;
    }

    private void Build()
    {
        frost = CreateImage("TempoParado");
        frost.rectTransform.anchorMin = Vector2.zero;
        frost.rectTransform.anchorMax = Vector2.one;
        frost.rectTransform.offsetMin = frost.rectTransform.offsetMax = Vector2.zero;
        frost.enabled = false;

        siren = CreateImage("Sirene");
        siren.sprite = GetGradient();
        siren.rectTransform.anchorMin = Vector2.zero;
        siren.rectTransform.anchorMax = new Vector2(0.4f, 1f);
        siren.rectTransform.offsetMin = siren.rectTransform.offsetMax = Vector2.zero;
        siren.enabled = false;
        sirenSound = LoopingSFX.Create(gameObject, settings.sirenSFX, settings.sirenVolume);

        lines = new Line[LineCount];
        for (int i = 0; i < LineCount; i++)
        {
            Line line = new Line { image = CreateImage("Linha_" + i) };
            line.rect = line.image.rectTransform;
            line.rect.anchorMin = line.rect.anchorMax = Vector2.zero;
            line.rect.pivot = new Vector2(0f, 0.5f);
            line.image.enabled = false;
            lines[i] = line;
        }
    }

    private Image CreateImage(string imageName)
    {
        GameObject go = new GameObject(imageName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(area, false);
        Image image = go.GetComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    private void Update()
    {
        UpdateSiren();
        UpdateLines();

        frostLevel = Mathf.MoveTowards(frostLevel, PowerUpManager.TimeIsStopped ? 1f : 0f, Time.deltaTime * 5f);
        frost.enabled = frostLevel > 0f;
        frost.color = new Color(0.3f, 0.6f, 1f, frostLevel * settings.timeStopIntensity);
    }

    private void UpdateSiren()
    {
        float threat = PursuerGuard.Instance != null ? PursuerGuard.Instance.ThreatLevel : 0f;
        sirenLevel = Mathf.MoveTowards(sirenLevel, threat, Time.deltaTime * 2f);

        bool visible = sirenLevel > 0.001f && settings.sirenIntensity > 0f;
        if (siren.enabled != visible) siren.enabled = visible;
        // Mais alta conforme o guarda se aproxima
        if (sirenSound != null) sirenSound.Level = visible ? Mathf.Lerp(0.35f, 1f, sirenLevel) : 0f;
        if (!visible) return;

        // Transicao suave entre vermelho e azul, sem piscar
        sirenPhase += Time.deltaTime * settings.sirenFrequency * Mathf.PI;
        float wave = 0.5f + 0.5f * Mathf.Sin(sirenPhase);
        Color color = Color.Lerp(SirenRed, SirenBlue, wave);
        color.a = settings.sirenIntensity * Mathf.Lerp(0.25f, 1f, sirenLevel) * Mathf.Clamp01(sirenLevel * 4f);
        siren.color = color;
    }

    private void UpdateLines()
    {
        bool furious = PowerUpManager.Instance != null && (PowerUpManager.Instance.IsFurious || PowerUpManager.Instance.IsInCart);
        linesLevel = Mathf.MoveTowards(linesLevel, furious ? 1f : 0f, Time.deltaTime * 4f);

        bool visible = linesLevel > 0.001f && settings.speedLinesIntensity > 0f;
        Vector2 size = area.rect.size;

        foreach (Line line in lines)
        {
            if (!visible)
            {
                if (line.image.enabled) line.image.enabled = false;
                continue;
            }

            // Primeira aparicao: espalha pela tela; depois renasce na borda direita
            if (!line.image.enabled)
            {
                line.image.enabled = true;
                ResetLine(line, UnityEngine.Random.Range(0f, size.x), size);
            }

            line.rect.anchoredPosition += Vector2.left * (line.speed * Time.deltaTime);
            if (line.rect.anchoredPosition.x < -line.rect.sizeDelta.x) ResetLine(line, size.x, size);

            line.image.color = new Color(1f, 0.92f, 0.75f, line.alpha * linesLevel * settings.speedLinesIntensity);
        }
    }

    private static void ResetLine(Line line, float x, Vector2 size)
    {
        line.rect.sizeDelta = new Vector2(UnityEngine.Random.Range(120f, 420f), UnityEngine.Random.Range(3f, 7f));
        line.rect.anchoredPosition = new Vector2(x, UnityEngine.Random.Range(0f, size.y));
        line.speed = UnityEngine.Random.Range(2200f, 3800f);
        line.alpha = UnityEngine.Random.Range(0.3f, 1f);
    }

    /// <summary>Degrade de opaco (esquerda) para transparente (direita).</summary>
    private static Sprite GetGradient()
    {
        if (gradient != null) return gradient;

        const int width = 64;
        Texture2D texture = new Texture2D(width, 1, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        for (int x = 0; x < width; x++)
        {
            float alpha = 1f - x / (width - 1f);
            texture.SetPixel(x, 0, new Color(1f, 1f, 1f, alpha * alpha));
        }

        texture.Apply();
        gradient = Sprite.Create(texture, new Rect(0, 0, width, 1), new Vector2(0.5f, 0.5f), 100f);
        return gradient;
    }
}
