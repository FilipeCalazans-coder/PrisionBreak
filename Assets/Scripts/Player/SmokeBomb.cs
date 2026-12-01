using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Nuvem de fumaca que cresce e se desfaz.
/// </summary>
public class SmokePuff : MonoBehaviour
{
    private static Sprite cloud;

    private SpriteRenderer sprite;
    private Vector3 velocity;
    private float duration;
    private float elapsed;
    private float size;
    private float alpha;

    public static void SpawnCloud(Vector3 position, SpriteRenderer style, int count)
    {
        for (int i = 0; i < count; i++)
        {
            GameObject go = new GameObject("Fumaca");
            go.transform.position = position + (Vector3)(Random.insideUnitCircle * 1.4f);

            SmokePuff puff = go.AddComponent<SmokePuff>();
            puff.sprite = go.AddComponent<SpriteRenderer>();
            puff.sprite.sprite = GetCloud();
            puff.velocity = Random.insideUnitCircle * 1.6f + Vector2.up * 0.5f;
            puff.duration = Random.Range(0.9f, 1.6f);
            puff.size = Random.Range(1.3f, 2.4f);
            puff.alpha = Random.Range(0.65f, 0.9f);

            if (style != null)
            {
                puff.sprite.sharedMaterial = style.sharedMaterial;
                puff.sprite.sortingLayerID = style.sortingLayerID;
                puff.sprite.sortingOrder = style.sortingOrder + 3;
            }

            puff.Refresh();
        }
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed >= duration)
        {
            Destroy(gameObject);
            return;
        }

        transform.position += velocity * Time.deltaTime;
        velocity *= 1f - Mathf.Clamp01(2f * Time.deltaTime);
        Refresh();
    }

    private void Refresh()
    {
        float t = elapsed / duration;
        float scale = size * Mathf.Lerp(0.35f, 1f, 1f - (1f - t) * (1f - t));
        transform.localScale = new Vector3(scale, scale, 1f);

        float shade = Mathf.Lerp(0.85f, 0.6f, t);
        sprite.color = new Color(shade, shade, shade + 0.05f, alpha * (1f - t * t));
    }

    // Circulo em pixel art, com borda mais escura
    private static Sprite GetCloud()
    {
        if (cloud != null) return cloud;

        const int size = 16;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f));
                float light = distance > 6.3f ? 0.75f : 1f;
                texture.SetPixel(x, y, distance > 7.8f ? Color.clear : new Color(light, light, light, 1f));
            }
        }

        texture.Apply();
        cloud = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return cloud;
    }
}

/// <summary>
/// Botao da HUD que solta a fumaca guardada. Reage ao toque imediatamente, sem esperar soltar o dedo.
/// </summary>
public class SmokeButton : MonoBehaviour, IPointerDownHandler
{
    private Image background;
    private Image icon;
    private TextMeshProUGUI count;
    private int shown = -1;

    public static SmokeButton Create(RectTransform hud, TextMeshProUGUI style)
    {
        GameObject go = new GameObject("Btn_Fumaca", typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(hud, false);
        rect.SetAsFirstSibling(); // atras do menu de pausa
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(-60f, 60f);
        rect.sizeDelta = new Vector2(150f, 150f);

        SmokeButton button = go.AddComponent<SmokeButton>();
        button.background = go.AddComponent<Image>();
        button.background.sprite = PowerUpArt.Ring;
        button.background.color = new Color(0.9f, 0.92f, 1f, 0.9f);

        button.icon = CreateChild("Icone", rect, new Vector2(84f, 84f), Vector2.zero).gameObject.AddComponent<Image>();
        button.icon.preserveAspect = true;
        button.icon.raycastTarget = false;

        button.count = CreateChild("Quantidade", rect, new Vector2(90f, 44f), new Vector2(44f, -50f)).gameObject.AddComponent<TextMeshProUGUI>();
        button.count.font = style.font;
        button.count.fontSharedMaterial = style.fontSharedMaterial;
        button.count.fontSize = 28f;
        button.count.alignment = TextAlignmentOptions.Center;
        button.count.raycastTarget = false;

        button.Show(0);
        return button;
    }

    private static RectTransform CreateChild(string childName, RectTransform parent, Vector2 size, Vector2 position)
    {
        GameObject go = new GameObject(childName, typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    private void Update()
    {
        int charges = PowerUpManager.Instance != null ? PowerUpManager.Instance.SmokeCharges : 0;
        if (charges != shown) Show(charges);
    }

    private void Show(int charges)
    {
        bool gained = charges > shown && shown >= 0;
        shown = charges;

        bool visible = charges > 0;
        background.enabled = visible;
        icon.enabled = visible;
        count.enabled = charges > 1;
        count.text = "x" + charges;

        if (!visible) return;

        if (icon.sprite == null && PowerUpManager.Instance != null)
        {
            icon.sprite = PowerUpArt.GetIcon(PowerUpType.Smoke, PowerUpManager.Instance.Settings);
        }

        if (gained) GameFeel.Instance.Pulse(transform, 0.25f, 0.3f);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (PowerUpManager.Instance != null) PowerUpManager.Instance.UseSmoke();
    }
}
