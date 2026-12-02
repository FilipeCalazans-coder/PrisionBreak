using UnityEngine;

public enum PropKind
{
    Crate,  // caixa: o soco quebra e solta moedas; encostar faz tropecar
    Bucket, // balde do zelador: baixo, faz tropecar
    Barrel, // barril de combustivel: explode
    Cart    // carrinho desgovernado: vem contra o jogador
}

/// <summary>
/// Objeto que atrapalha a corrida. O contato passa pelo Obstacle, que consulta este componente.
/// </summary>
public class SceneProp : MonoBehaviour
{
    private const float CartSpeed = 4.5f;
    private const float ExplosionRadius = 3.2f;

    private static readonly Color Wood = new Color(0.72f, 0.45f, 0.27f);
    private static readonly Color Water = new Color(0.45f, 0.65f, 0.95f);
    private static readonly Color Flame = new Color(1f, 0.6f, 0.2f);

    private PropSettings settings;
    private PropKind kind;
    private SpriteRenderer sprite;
    private BoxCollider2D box;
    private float floor;
    private float dustTimer;
    private bool broken;

    private bool Trips => kind == PropKind.Crate || kind == PropKind.Bucket;

    public static SceneProp Spawn(PropKind kind, Sprite art, Vector3 position, Vector2 hitSize, PropSettings settings)
    {
        if (art == null) return null;

        GameObject go = new GameObject("Objeto_" + kind);
        go.transform.position = position;

        SceneProp prop = go.AddComponent<SceneProp>();
        prop.kind = kind;
        prop.settings = settings;
        prop.floor = position.y;
        prop.sprite = AddSprite(go, art, 0);

        // Menor que o desenho, para o contato ser justo
        prop.box = go.AddComponent<BoxCollider2D>();
        prop.box.isTrigger = true;
        prop.box.size = hitSize;
        prop.box.offset = new Vector2(0f, hitSize.y * 0.5f);

        go.AddComponent<Obstacle>();
        if (kind == PropKind.Cart) prop.LoadCart();
        return prop;
    }

    private static SpriteRenderer AddSprite(GameObject go, Sprite art, int order)
    {
        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = art;
        renderer.sortingLayerName = "Player";
        renderer.sortingOrder = order - 2;
        return renderer;
    }

    private void LoadCart()
    {
        // A base vai na frente: o desenho original olha para a direita
        sprite.flipX = true;

        GameObject load = new GameObject("Carga");
        load.transform.SetParent(transform, false);
        load.transform.localPosition = new Vector3(-0.35f, 0.3f, 0f);
        AddSprite(load, PropArt.Cardboard, 1);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (PropSpawner.IsBehindScreen(transform.position.x))
        {
            Destroy(gameObject);
            return;
        }

        if (PowerUpManager.TimeIsStopped) return;
        if (kind == PropKind.Cart) Roll(dt);
    }

    private void Roll(float dt)
    {
        transform.position += Vector3.left * (CartSpeed * dt);

        // Parede, degrau ou buraco: o carrinho se espatifa
        if (!PropSpawner.TryGetSurface(transform.position.x - 0.8f, floor, out _))
        {
            Break(0f, false);
            return;
        }

        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 38f) * 1.4f);
        dustTimer -= dt;
        if (dustTimer > 0f) return;

        dustTimer = 0.16f;
        GameFeel.Instance.Dust(transform.position + Vector3.right * 0.8f, 2, 2f, sprite);
    }

    /// <summary>Contato com o jogador. Devolve false quando valem as regras comuns dos obstaculos.</summary>
    public bool HandlePlayer(PlayerController player)
    {
        if (broken) return true;

        PowerUpManager powers = PowerUpManager.Instance;
        if (player.IsGroundPounding || (powers != null && (powers.IsIronBall || powers.IsDisguised || powers.IsTimeStopped))) return false;

        if (powers != null && (powers.IsFurious || powers.IsInCart))
        {
            Break(player.CurrentMoveSpeed, true);
            return true;
        }

        if (Trips)
        {
            // Nao tira vida: perde o ritmo e o guarda ganha terreno
            if (powers == null || !powers.IgnoresDamage)
            {
                player.Stumble(settings.stumbleDuration, settings.stumbleSpeed);
                if (ScoreManager.Instance != null) ScoreManager.Instance.ShowWorldText(player.transform.position, "TROPEÇO!", new Color(1f, 0.6f, 0.35f));
                if (PursuerGuard.Instance != null) PursuerGuard.Instance.RegisterMistake();
            }
            Break(player.CurrentMoveSpeed, false);
            return true;
        }

        player.TakeDamage(1);
        Break(player.CurrentMoveSpeed, false);
        return true;
    }

    /// <summary>Quebra o objeto. Caixas quebradas por um golpe soltam moedas.</summary>
    public void Break(float attackerSpeed, bool reward)
    {
        if (broken) return;
        broken = true;

        Vector3 center = transform.position + Vector3.up * (box.size.y * 0.5f);
        switch (kind)
        {
            case PropKind.Barrel:
                Explode(center, attackerSpeed);
                break;
            case PropKind.Bucket:
                PlaySound(settings.breakSFX);
                GameFeel.Instance.Burst(center, 18, 7f, Water, sprite);
                FadingGhost.Spawn(sprite, sprite.color, 0.3f);
                break;
            case PropKind.Cart:
                PlaySound(settings.crashSFX);
                Vfx.Play("rock-shatter", transform.position);
                GameFeel.Instance.Burst(center, 14, 7f, Wood, sprite);
                break;
            default:
                PlaySound(settings.breakSFX);
                // Os pedacos acompanham o tamanho da caixa
                PropDebris.Spawn(PropArt.WoodBreak, transform.position, sprite.bounds.size.y / 1.3f, sprite);
                GameFeel.Instance.Burst(center, 10, 6f, Wood, sprite);
                if (reward) DropCoins(center);
                break;
        }

        if (ScreenDamageFX.Instance != null) ScreenDamageFX.Instance.TriggerShake(0.1f, 0.15f);
        Destroy(gameObject);
    }

    private void DropCoins(Vector3 center)
    {
        if (ScoreManager.Instance == null) return;

        int coins = Random.Range(settings.crateCoins.x, settings.crateCoins.y + 1);
        if (coins <= 0) return;

        ScoreManager.Instance.AddCoins(coins);
        ScoreManager.Instance.ShowWorldText(center, "+" + coins, new Color(1f, 0.86f, 0.3f));
        Vfx.Play("coin-pickup", center, 0.9f);
    }

    private void Explode(Vector3 center, float attackerSpeed)
    {
        PlaySound(settings.crashSFX);
        Vfx.Play("small-explosion", transform.position, 1.6f, false, 6);
        Vfx.Play("shockwave-ring", transform.position, 0.8f, false, 5);
        GameFeel.Instance.Burst(center, 24, 10f, Flame, sprite);
        GameFeel.Instance.HitStop(0.04f);
        if (ScreenDamageFX.Instance != null) ScreenDamageFX.Instance.TriggerShake(0.25f, 0.3f);

        foreach (Collider2D hit in Physics2D.OverlapCircleAll(center, ExplosionRadius))
        {
            if (hit.TryGetComponent(out SceneProp other))
            {
                other.Break(attackerSpeed, true);
                continue;
            }

            // O chefe nao cai para o cenario
            if (!hit.CompareTag("Enemy") || hit.GetComponent<BossGuard>() != null) continue;
            if (hit.TryGetComponent(out Health health)) health.TakeDamage(999, DeathType.Punch, attackerSpeed, false);
        }
    }

    private static void PlaySound(AudioClip clip)
    {
        if (AudioManager.Instance != null && clip != null) AudioManager.Instance.PlaySFX(clip, Random.Range(0.92f, 1.08f));
    }
}

/// <summary>Pedacos de uma caixa quebrada: animam uma vez e somem.</summary>
public class PropDebris : MonoBehaviour
{
    private const float FrameTime = 0.07f;
    private const float FadeTime = 0.8f;

    private Sprite[] frames;
    private SpriteRenderer sprite;
    private float time;

    public static void Spawn(Sprite[] frames, Vector3 position, float scale, SpriteRenderer style)
    {
        if (frames.Length == 0 || frames[0] == null) return;

        GameObject go = new GameObject("Pedacos");
        // Os pedacos ficam um pouco acima do fim do quadro
        go.transform.position = position + Vector3.down * (0.62f * scale);
        go.transform.localScale = new Vector3(scale, scale, 1f);

        PropDebris debris = go.AddComponent<PropDebris>();
        debris.frames = frames;
        debris.sprite = go.AddComponent<SpriteRenderer>();
        debris.sprite.sprite = frames[0];
        debris.sprite.sortingLayerID = style.sortingLayerID;
        debris.sprite.sortingOrder = style.sortingOrder;
    }

    private void Update()
    {
        time += Time.deltaTime;
        sprite.sprite = frames[Mathf.Min(frames.Length - 1, (int)(time / FrameTime))];

        float fade = Mathf.Clamp01((time - frames.Length * FrameTime) / FadeTime);
        sprite.color = new Color(1f, 1f, 1f, 1f - fade);
        if (fade >= 1f) Destroy(gameObject);
    }
}

/// <summary>Rato que corre rente ao chao, contra o jogador. Usa o Health comum dos inimigos.</summary>
public class RatEnemy : MonoBehaviour
{
    private const float Speed = 3.5f;

    private SpriteRenderer sprite;
    private Health health;
    private float frame;

    public static void Spawn(Vector3 position)
    {
        Sprite[] frames = PropArt.Rat;
        if (frames[0] == null) return;

        GameObject go = new GameObject("Rato") { tag = "Enemy" };
        go.transform.position = position;

        // O Health guarda o desenho e o colisor ao nascer
        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = frames[0];
        renderer.sortingLayerName = "Player";
        renderer.sortingOrder = -1;

        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(1.5f, 0.8f);
        box.offset = new Vector2(-0.2f, 0.4f);

        RatEnemy rat = go.AddComponent<RatEnemy>();
        rat.sprite = renderer;
        rat.health = go.AddComponent<Health>();
        go.AddComponent<Obstacle>();
    }

    private void Update()
    {
        if (PropSpawner.IsBehindScreen(transform.position.x))
        {
            Destroy(gameObject);
            return;
        }

        if (health.IsDying || PowerUpManager.TimeIsStopped) return;

        Sprite[] frames = PropArt.Rat;
        frame += Time.deltaTime * 12f;
        sprite.sprite = frames[(int)frame % frames.Length];

        // Na parede ou no buraco, espera
        Vector3 position = transform.position + Vector3.left * (Speed * Time.deltaTime);
        if (PropSpawner.TryGetSurface(position.x - 0.8f, position.y, out _)) transform.position = position;
    }

    private void OnDisable()
    {
        // Derrotado: o Health desativa o objeto no fim da animacao
        Destroy(gameObject);
    }
}
