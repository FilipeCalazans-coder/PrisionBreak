using UnityEngine;

/// <summary>
/// Estica e achata apenas o visual do sprite, com os pes presos ao chao.
/// O SpriteRenderer original continua sendo animado e ligado/desligado normalmente; quem e desenhado
/// e uma copia em um objeto filho, para a deformacao nao alterar colisor, groundCheck e hitbox.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class SquashStretch : MonoBehaviour
{
    private const float Stiffness = 420f;
    private const float Damping = 22f;

    private SpriteRenderer source;
    private SpriteRenderer visual;

    /// <summary>Renderizador que realmente aparece (o original so anima).</summary>
    public SpriteRenderer Visual => visual;
    private float feetLocalY;

    // Deformacao vertical atual: 0 = normal, positivo = esticado, negativo = achatado
    private float amount;
    private float velocity;

    public void Setup(float feetY)
    {
        feetLocalY = feetY;
        if (visual != null) return;

        source = GetComponent<SpriteRenderer>();

        GameObject go = new GameObject("Visual");
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        visual = go.AddComponent<SpriteRenderer>();
        visual.sharedMaterial = source.sharedMaterial;

        source.forceRenderingOff = true;
        CopySource();
    }

    /// <summary>Aplica uma deformacao instantanea, que volta ao normal como uma mola.</summary>
    public void Punch(float newAmount)
    {
        amount = newAmount;
        velocity = 0f;
    }

    private void LateUpdate()
    {
        if (visual == null) return;

        // Passo limitado para a mola nao explodir em quedas de FPS
        float dt = Mathf.Min(Time.deltaTime, 0.03f);
        velocity += (-Stiffness * amount - Damping * velocity) * dt;
        amount = Mathf.Clamp(amount + velocity * dt, -0.5f, 0.5f);

        float scaleY = 1f + amount;
        visual.transform.localScale = new Vector3(1f - amount * 0.8f, scaleY, 1f);
        visual.transform.localPosition = new Vector3(0f, feetLocalY * (1f - scaleY), 0f);

        CopySource();
    }

    private void CopySource()
    {
        visual.enabled = source.enabled;
        visual.sprite = source.sprite;
        visual.color = source.color;
        visual.flipX = source.flipX;
        visual.flipY = source.flipY;
        visual.sortingLayerID = source.sortingLayerID;
        visual.sortingOrder = source.sortingOrder;
    }

    private void OnDisable()
    {
        if (visual != null) visual.enabled = false;
        if (source != null) source.forceRenderingOff = false;
    }

    private void OnEnable()
    {
        if (visual != null) source.forceRenderingOff = true;
    }
}
