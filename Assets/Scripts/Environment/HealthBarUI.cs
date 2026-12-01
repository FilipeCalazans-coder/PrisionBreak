using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Exibe a vida do jogador na HUD como uma fileira de corações
/// (cheio = vida restante, escurecido = vida perdida).
/// Ainda aceita uma barra (Slider/Image) opcional por compatibilidade.
/// </summary>
public class HealthBarUI : MonoBehaviour
{
    public static HealthBarUI Instance;

    [Header("Corações")]
    [Tooltip("Container com HorizontalLayoutGroup onde os corações são criados.")]
    [SerializeField] private RectTransform heartsContainer;
    [SerializeField] private Sprite heartSprite;
    [SerializeField] private Vector2 heartSize = new Vector2(56f, 56f);
    [SerializeField] private Color fullColor = Color.white;
    [SerializeField] private Color emptyColor = new Color(0.18f, 0.18f, 0.24f, 0.9f);

    [Header("Barra (opcional, legado)")]
    [Tooltip("Imagem da barra com o Image Type configurado como Filled ou um Slider.")]
    [SerializeField] private Image healthFillImage;
    [SerializeField] private Slider healthSlider;

    private readonly List<Image> hearts = new List<Image>();
    private int shownHealth = -1;

    public Sprite HeartSprite => heartSprite;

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

        // Reaproveita corações que já existam no container (ex.: pré-visualização no editor).
        if (heartsContainer != null)
        {
            foreach (Transform child in heartsContainer)
            {
                Image img = child.GetComponent<Image>();
                if (img != null) hearts.Add(img);
            }
        }
    }

    /// <summary>
    /// Atualiza a exibição de vida com base na vida atual e máxima.
    /// </summary>
    public void UpdateHealth(int currentHealth, int maxHealth)
    {
        maxHealth = Mathf.Max(1, maxHealth);
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
        float fillRatio = (float)currentHealth / maxHealth;

        if (healthFillImage != null)
        {
            healthFillImage.fillAmount = fillRatio;
        }

        if (healthSlider != null)
        {
            healthSlider.value = fillRatio;
        }

        if (heartsContainer != null && heartSprite != null)
        {
            while (hearts.Count < maxHealth) CreateHeart();

            for (int i = 0; i < hearts.Count; i++)
            {
                bool active = i < maxHealth;
                hearts[i].gameObject.SetActive(active);
                if (active) hearts[i].color = i < currentHealth ? fullColor : emptyColor;
            }

            // Coracoes perdidos desde a ultima atualizacao se partem
            if (isActiveAndEnabled && shownHealth > currentHealth)
            {
                for (int i = currentHealth; i < Mathf.Min(shownHealth, hearts.Count); i++)
                {
                    if (hearts[i].gameObject.activeInHierarchy) StartCoroutine(BreakHeartRoutine(hearts[i]));
                }
            }
        }

        shownHealth = currentHealth;
    }

    /// <summary>
    /// O coracao pisca, e as duas metades caem para os lados.
    /// </summary>
    private IEnumerator BreakHeartRoutine(Image heart)
    {
        RectTransform left = CreateHalf(heart, Image.OriginHorizontal.Left);
        RectTransform right = CreateHalf(heart, Image.OriginHorizontal.Right);
        Image leftImage = left.GetComponent<Image>();
        Image rightImage = right.GetComponent<Image>();

        const float duration = 0.55f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            // Incha no inicio, depois se separa e cai
            float pop = 1f + 0.5f * Mathf.Sin(Mathf.Clamp01(t * 4f) * Mathf.PI);
            float fall = Mathf.InverseLerp(0.15f, 1f, t);
            Vector2 offset = new Vector2(34f * fall, 24f * fall - 110f * fall * fall);

            left.anchoredPosition = new Vector2(-offset.x, offset.y);
            right.anchoredPosition = offset;
            left.localRotation = Quaternion.Euler(0f, 0f, 50f * fall);
            right.localRotation = Quaternion.Euler(0f, 0f, -50f * fall);
            left.localScale = right.localScale = Vector3.one * pop;

            Color color = fullColor;
            color.a *= 1f - Mathf.InverseLerp(0.55f, 1f, t);
            leftImage.color = rightImage.color = color;
            yield return null;
        }

        Destroy(left.gameObject);
        Destroy(right.gameObject);
    }

    private static RectTransform CreateHalf(Image heart, Image.OriginHorizontal origin)
    {
        GameObject go = new GameObject("Metade", typeof(RectTransform), typeof(Image));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(heart.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;

        Image image = go.GetComponent<Image>();
        image.sprite = heart.sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.type = Image.Type.Filled;
        image.fillMethod = Image.FillMethod.Horizontal;
        image.fillOrigin = (int)origin;
        image.fillAmount = 0.5f;
        return rect;
    }

    private void CreateHeart()
    {
        GameObject go = new GameObject("Heart_" + hearts.Count, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(heartsContainer, false);
        ((RectTransform)go.transform).sizeDelta = heartSize;

        Image img = go.GetComponent<Image>();
        img.sprite = heartSprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        hearts.Add(img);
    }
}
