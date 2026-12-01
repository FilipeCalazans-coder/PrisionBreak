using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Veste o personagem: cor da roupa, chapeu preso a cabeca e rastro. Adicionado pelo PlayerController.
/// </summary>
public class PlayerCosmetics : MonoBehaviour
{
    private const float TrailInterval = 0.07f;
    private const float TrailMinSpeed = 2f;
    private const float TrailLifetime = 0.65f;
    private const int MaxBits = 24;

    private class Bit
    {
        public SpriteRenderer sprite;
        public Vector2 velocity;
        public Color color;
        public float elapsed;
    }

    private readonly List<Bit> bits = new List<Bit>();

    private PlayerController player;
    private Rigidbody2D body;
    private SpriteRenderer source;
    private SpriteRenderer visual;
    private SpriteRenderer hat;
    private Material originalMaterial;
    private Material outfitMaterial;
    private CosmeticItem trail;
    private float feetOffset;
    private float trailTimer;
    private int nextBit;
    private float hue;

    public void Setup(PlayerController owner, SpriteRenderer sourceSprite, SquashStretch squash, float feet)
    {
        player = owner;
        body = owner.GetComponent<Rigidbody2D>();
        source = sourceSprite;
        visual = squash.Visual;
        originalMaterial = visual.sharedMaterial;
        feetOffset = feet;

        // Filho do visual, para esticar e achatar junto
        GameObject go = new GameObject("Chapeu");
        go.transform.SetParent(visual.transform, false);
        hat = go.AddComponent<SpriteRenderer>();
        hat.sharedMaterial = originalMaterial;
        hat.enabled = false;

        Cosmetics.Changed += Apply;
        Apply();
    }

    private void OnDestroy()
    {
        Cosmetics.Changed -= Apply;
        foreach (Bit bit in bits)
        {
            if (bit.sprite != null) Destroy(bit.sprite.gameObject);
        }
    }

    private void Apply()
    {
        Material outfit = Cosmetics.GetMaterial(Cosmetics.GetEquipped(CosmeticSlot.Outfit));
        outfitMaterial = outfit != null ? outfit : originalMaterial;
        visual.sharedMaterial = outfitMaterial;

        CosmeticItem hatItem = Cosmetics.GetEquipped(CosmeticSlot.Hat);
        hat.sprite = hatItem != null ? Cosmetics.GetSprite(hatItem) : null;
        trail = Cosmetics.GetEquipped(CosmeticSlot.Trail);
    }

    private void LateUpdate()
    {
        if (player == null) return;

        UpdateHat();
        UpdateTrail();
    }

    private void UpdateHat()
    {
        // O quepe do disfarce ocupa a cabeca
        bool disguised = PowerUpManager.Instance != null && PowerUpManager.Instance.IsDisguised;

        // ...e a farda azul cobre a roupa
        Material material = disguised ? originalMaterial : outfitMaterial;
        if (visual.sharedMaterial != material) visual.sharedMaterial = material;

        bool visible = hat.sprite != null && source.enabled && !disguised;
        visible &= PlayerHead.TryGet(source.sprite, out Vector2 head, out float angle);

        hat.enabled = visible;
        if (!visible) return;

        float side = source.flipX ? -1f : 1f;
        hat.transform.localPosition = new Vector3(head.x * side, head.y, 0f);
        hat.transform.localRotation = Quaternion.Euler(0f, 0f, angle * side);
        hat.flipX = source.flipX;
        hat.color = source.color;
        hat.sortingLayerID = source.sortingLayerID;
        hat.sortingOrder = source.sortingOrder + 1;
    }

    private void UpdateTrail()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        foreach (Bit bit in bits)
        {
            if (!bit.sprite.enabled) continue;

            bit.elapsed += dt;
            float t = bit.elapsed / TrailLifetime;
            if (t >= 1f)
            {
                bit.sprite.enabled = false;
                continue;
            }

            bit.sprite.transform.position += (Vector3)(bit.velocity * dt);
            bit.sprite.transform.localScale = Vector3.one * (bit.sprite.transform.localScale.x * (1f - 0.9f * dt));

            Color color = bit.color;
            color.a *= 1f - t * t;
            bit.sprite.color = color;
        }

        if (trail == null || player.IsCaptured || body.linearVelocity.x < TrailMinSpeed) return;

        trailTimer -= dt;
        if (trailTimer > 0f) return;

        trailTimer = TrailInterval;
        Emit();
    }

    private void Emit()
    {
        Bit bit = GetBit();
        bit.elapsed = 0f;
        bit.velocity = new Vector2(Random.Range(-1.2f, 0.2f), Random.Range(-0.3f, 0.8f) - trail.gravity * 0.5f);
        bit.color = PickColor();

        bit.sprite.sprite = Cosmetics.GetSprite(trail);
        bit.sprite.color = bit.color;
        bit.sprite.enabled = true;
        bit.sprite.sortingLayerID = source.sortingLayerID;
        bit.sprite.sortingOrder = source.sortingOrder - 1;

        Transform bitTransform = bit.sprite.transform;
        bitTransform.position = transform.position + new Vector3(Random.Range(-0.7f, -0.2f), feetOffset + Random.Range(0.1f, 1.1f), 0f);
        bitTransform.localScale = Vector3.one * (trail.size * Random.Range(0.75f, 1.15f));
        bitTransform.rotation = trail.colors == null ? Quaternion.identity : Quaternion.Euler(0f, 0f, Random.Range(-20f, 20f));
    }

    private Color PickColor()
    {
        if (trail.colors != null && trail.colors.Length > 0) return trail.colors[Random.Range(0, trail.colors.Length)];

        hue = Mathf.Repeat(hue + 0.09f, 1f);
        return Color.HSVToRGB(hue, 0.75f, 1f);
    }

    private Bit GetBit()
    {
        if (bits.Count < MaxBits)
        {
            SpriteRenderer sprite = new GameObject("RastroVisual").AddComponent<SpriteRenderer>();
            sprite.sharedMaterial = originalMaterial;
            Bit created = new Bit { sprite = sprite };
            bits.Add(created);
            return created;
        }

        nextBit = (nextBit + 1) % bits.Count;
        return bits[nextBit];
    }
}
