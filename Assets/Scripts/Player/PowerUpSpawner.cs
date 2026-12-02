using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Coloca os poderes na fase: de tempos em tempos, troca uma moeda que ainda vai entrar na tela por um item.
/// Usar o lugar de uma moeda garante que o item fique sempre num ponto alcancavel.
/// </summary>
public class PowerUpSpawner : MonoBehaviour
{
    private const float SearchInterval = 0.25f;
    private const float SearchDepth = 18f;
    private const float SearchHalfHeight = 8f;

    private readonly List<Collider2D> hits = new List<Collider2D>();
    private readonly List<Coin> candidates = new List<Coin>();

    private Camera mainCamera;
    // Poderes recem-desbloqueados: sao os primeiros a aparecer nas fases
    private static readonly Queue<PowerUpType> featured = new Queue<PowerUpType>();

    private static readonly List<PowerUpType> options = new List<PowerUpType>();

    private float nextSpawnX;
    private float nextHeartX;
    private PlayerController player;
    private float searchTimer;
    private bool started;

    private void Update()
    {
        if (GameManager.Instance != null && (!GameManager.Instance.IsGameStarted || GameManager.Instance.IsGameOver)) return;
        if (PowerUpManager.Instance == null) return;

        if (!started)
        {
            started = true;
            nextSpawnX = transform.position.x + PowerUpManager.Instance.Settings.firstSpawnDistance;
            nextHeartX = transform.position.x + PowerUpManager.Instance.Settings.heartFirstDistance;
            player = GetComponent<PlayerController>();
        }

        searchTimer -= Time.deltaTime;
        if (searchTimer > 0f) return;
        searchTimer = SearchInterval;

        UpdateHearts();
        if (transform.position.x < nextSpawnX || !TryTakeCoin(out Vector3 position)) return;

        PowerUpPickup.Spawn(ChooseType(), position, GetComponent<SpriteRenderer>());

        Vector2 interval = PowerUpManager.Instance.Settings.spawnInterval;
        nextSpawnX = transform.position.x + Random.Range(interval.x, interval.y);
    }

    // Com vida faltando, um coracao aparece de tempos em tempos: mais cedo quanto menos vida
    private void UpdateHearts()
    {
        if (player == null || player.CurrentHealth >= player.MaxHealth)
        {
            // Vida cheia: o proximo so conta a partir do primeiro golpe
            nextHeartX = Mathf.Max(nextHeartX, transform.position.x + PowerUpManager.Instance.Settings.heartInterval.x);
            return;
        }

        if (transform.position.x < nextHeartX || HeartPickup.Active > 0 || !TryTakeCoin(out Vector3 position)) return;

        HeartPickup.Spawn(position, GetComponent<SpriteRenderer>());
        float missing = 1f - (float)player.CurrentHealth / player.MaxHealth;
        Vector2 interval = PowerUpManager.Instance.Settings.heartInterval;
        nextHeartX = transform.position.x + Mathf.Lerp(interval.y, interval.x, Mathf.InverseLerp(1f / player.MaxHealth, 1f, missing));
    }

    // Troca uma moeda que ainda vai entrar na tela: assim o item sempre fica num ponto alcancavel
    private bool TryTakeCoin(out Vector3 position)
    {
        position = Vector3.zero;
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null) return false;

        // Faixa logo depois da borda direita, na altura visivel
        Vector3 camera = mainCamera.transform.position;
        float left = camera.x + mainCamera.orthographicSize * mainCamera.aspect + 1f;

        Physics2D.OverlapArea(new Vector2(left, camera.y - SearchHalfHeight), new Vector2(left + SearchDepth, camera.y + SearchHalfHeight),
            ContactFilter2D.noFilter, hits);

        candidates.Clear();
        foreach (Collider2D hit in hits)
        {
            if (hit.TryGetComponent(out Coin coin)) candidates.Add(coin);
        }

        if (candidates.Count == 0) return false;

        Coin chosen = candidates[Random.Range(0, candidates.Count)];
        position = chosen.transform.position;
        chosen.gameObject.SetActive(false);
        return true;
    }

    private static PowerUpType ChooseType()
    {
        while (featured.Count > 0)
        {
            PowerUpType first = featured.Dequeue();
            if (PowerUpManager.IsAvailable(first)) return first;
        }

        options.Clear();
        foreach (PowerUpType type in System.Enum.GetValues(typeof(PowerUpType)))
        {
            // Nao oferece escudo a quem ja tem um, fumaca a quem ja esta com o maximo, nem poderes ainda bloqueados
            if (type == PowerUpType.Shield && PowerUpManager.Instance.HasShield) continue;
            if (type == PowerUpType.Smoke && PowerUpManager.Instance.SmokeCharges >= PowerUpManager.Instance.MaxSmokeCharges) continue;
            if (PowerUpManager.IsAvailable(type)) options.Add(type);
        }

        return options[Random.Range(0, options.Count)];
    }

    /// <summary>Garante que o poder recem-desbloqueado apareca logo.</summary>
    public static void Feature(PowerUpType type)
    {
        featured.Enqueue(type);
    }
}

/// <summary>
/// Item de poder flutuando na fase.
/// </summary>
public class PowerUpPickup : MonoBehaviour
{
    private PowerUpType type;
    private Transform halo;
    private Vector3 basePosition;

    public static PowerUpPickup Spawn(PowerUpType type, Vector3 position, SpriteRenderer style)
    {
        GameObject go = new GameObject("Poder_" + type);
        go.transform.position = position;

        CircleCollider2D trigger = go.AddComponent<CircleCollider2D>();
        trigger.isTrigger = true;
        trigger.radius = 0.8f;

        PowerUpPickup pickup = go.AddComponent<PowerUpPickup>();
        pickup.type = type;
        pickup.basePosition = position;

        Color haloColor = PowerUpArt.GetColor(type);
        haloColor.a = 0.6f;
        pickup.halo = AddSprite(go.transform, "Halo", PowerUpArt.Ring, haloColor, style, 1);
        AddSprite(go.transform, "Icone", PowerUpArt.GetIcon(type, PowerUpManager.Instance.Settings), Color.white, style, 2);

        // Coluna de luz na cor do poder, para ser visto de longe
        VfxInstance beam = Vfx.Attach("loot-beam", go.transform, new Vector3(0f, -0.7f, 0f), 0.6f, false, -1);
        if (beam != null) beam.Color = Color.Lerp(Color.white, PowerUpArt.GetColor(type), 0.6f);
        return pickup;
    }

    private static Transform AddSprite(Transform parent, string spriteName, Sprite sprite, Color color, SpriteRenderer style, int order)
    {
        GameObject go = new GameObject(spriteName);
        go.transform.SetParent(parent, false);

        SpriteRenderer spriteRenderer = go.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = sprite;
        spriteRenderer.color = color;

        if (style != null)
        {
            Material glow = PrisonLighting.GlowMaterial;
            spriteRenderer.sharedMaterial = glow != null ? glow : style.sharedMaterial;
            spriteRenderer.sortingLayerID = style.sortingLayerID;
            spriteRenderer.sortingOrder = style.sortingOrder + order;
        }

        return go.transform;
    }

    private void Update()
    {
        transform.position = basePosition + new Vector3(0f, Mathf.Sin(Time.time * 4f) * 0.15f, 0f);

        float pulse = 0.85f + Mathf.Sin(Time.time * 6f) * 0.08f;
        halo.localScale = new Vector3(pulse, pulse, 1f);

        // Ficou para tras
        if (PowerUpManager.Instance == null || transform.position.x < PowerUpManager.Instance.transform.position.x - 25f)
        {
            Destroy(gameObject);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player") || PowerUpManager.Instance == null) return;

        PowerUpManager.Instance.Activate(type);
        Destroy(gameObject);
    }
}
