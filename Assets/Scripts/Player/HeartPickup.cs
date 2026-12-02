using UnityEngine;

/// <summary>
/// Coracao flutuando na fase: devolve uma vida. Criado pelo PowerUpSpawner.
/// </summary>
public class HeartPickup : MonoBehaviour
{
    private const float Size = 1.1f;
    private static readonly Color HeartColor = new Color(1f, 0.3f, 0.35f);

    private Transform icon;
    private Transform halo;
    private Vector3 basePosition;

    /// <summary>Coracoes na fase agora (so um por vez).</summary>
    public static int Active { get; private set; }

    public static void Spawn(Vector3 position, SpriteRenderer style)
    {
        Sprite sprite = HealthBarUI.Instance != null ? HealthBarUI.Instance.HeartSprite : null;
        if (sprite == null) return;

        GameObject go = new GameObject("Coracao");
        go.transform.position = position;

        CircleCollider2D trigger = go.AddComponent<CircleCollider2D>();
        trigger.isTrigger = true;
        trigger.radius = 0.8f;

        HeartPickup pickup = go.AddComponent<HeartPickup>();
        pickup.basePosition = position;

        Color haloColor = HeartColor;
        haloColor.a = 0.55f;
        pickup.halo = AddSprite(go.transform, "Halo", PowerUpArt.Ring, haloColor, style, 1, 1f);
        pickup.icon = AddSprite(go.transform, "Icone", sprite, Color.white, style, 2, Size / sprite.bounds.size.y);

        VfxInstance beam = Vfx.Attach("loot-beam", go.transform, new Vector3(0f, -0.7f, 0f), 0.6f, false, -1);
        if (beam != null) beam.Color = Color.Lerp(Color.white, HeartColor, 0.7f);
        Active++;
    }

    private static Transform AddSprite(Transform parent, string spriteName, Sprite sprite, Color color, SpriteRenderer style, int order, float scale)
    {
        GameObject go = new GameObject(spriteName);
        go.transform.SetParent(parent, false);
        go.transform.localScale = new Vector3(scale, scale, 1f);

        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = color;

        if (style != null)
        {
            Material glow = PrisonLighting.GlowMaterial;
            renderer.sharedMaterial = glow != null ? glow : style.sharedMaterial;
            renderer.sortingLayerID = style.sortingLayerID;
            renderer.sortingOrder = style.sortingOrder + order;
        }

        return go.transform;
    }

    private void OnDestroy()
    {
        Active--;
    }

    private void Update()
    {
        transform.position = basePosition + new Vector3(0f, Mathf.Sin(Time.time * 4f) * 0.15f, 0f);

        // Batida de coracao
        float beat = Mathf.Repeat(Time.time, 0.9f);
        float pulse = 1f + (beat < 0.12f ? 0.15f : beat < 0.24f ? 0.05f : 0f);
        icon.localScale = Vector3.one * (Size / Mathf.Max(0.01f, icon.GetComponent<SpriteRenderer>().sprite.bounds.size.y)) * pulse;
        halo.localScale = Vector3.one * (0.85f + Mathf.Sin(Time.time * 6f) * 0.08f);

        // Ficou para tras
        if (PowerUpManager.Instance == null || transform.position.x < PowerUpManager.Instance.transform.position.x - 25f)
        {
            Destroy(gameObject);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        PlayerController player = other.GetComponent<PlayerController>();
        if (player == null || player.IsCaptured) return;

        player.Heal(1);

        PowerUpManager powers = PowerUpManager.Instance;
        AudioClip sound = powers != null ? (powers.Settings.heartSFX != null ? powers.Settings.heartSFX : powers.Settings.pickupSFX) : null;
        if (AudioManager.Instance != null && sound != null) AudioManager.Instance.PlaySFX(sound);

        Vfx.Play("respawn-shimmer", player.transform.position + Vector3.down * 0.9f, 1f, false, 6);
        GameFeel.Instance.Burst(transform.position, 14, 6f, HeartColor, other.GetComponent<SpriteRenderer>());
        if (ScoreManager.Instance != null) ScoreManager.Instance.ShowWorldText(transform.position, "+1 VIDA", HeartColor);
        Destroy(gameObject);
    }
}
