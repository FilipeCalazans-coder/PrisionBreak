using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Guarda-chefe: corre a frente do jogador, arremessa cassetetes e, cansado, fica ao alcance do soco.
/// Adicionado em tempo de jogo ao prefab do guarda comum.
/// </summary>
public class BossGuard : MonoBehaviour
{
    private const float FarOffset = 9.5f;
    private const float NearOffset = 2.95f; // meio corpo + alcance do soco, sem encostar no jogador
    private const float Scale = 1.45f;
    private const float ThrowInterval = 1.15f;

    private enum State { Entering, Throwing, Approaching, Tired, Recoiling, Leaving }

    private static GameObject prefab;

    private PlayerController player;
    private Camera mainCamera;
    private RunEventSettings settings;
    private List<GameObject> spawned;
    private SpriteRenderer sprite;
    private Animator animator;
    private Health health;
    private Collider2D body;
    private Color baseColor;
    private State state = State.Entering;
    private float offset = 22f;
    private float timer;
    private int throwsLeft;
    private int round;
    private int lastHealth;
    private bool lowNext;
    private float tintTime;
    private VfxInstance stars;

    public bool IsDefeated => health != null && health.IsDying;
    public bool IsGone { get; private set; }

    /// <summary>Prefab do guarda comum, achado dentro dos blocos cadastrados no pool.</summary>
    public static GameObject FindPrefab()
    {
        if (prefab != null) return prefab;

        foreach (string tag in BiomeManager.Instance != null ? BiomeManager.Instance.AllChunkTags() : new List<string>())
        {
            GameObject chunk = ObjectPooler.Instance.GetPrefab(tag);
            RunnerEnemy runner = chunk != null ? chunk.GetComponentInChildren<RunnerEnemy>(true) : null;
            if (runner != null && runner.GetComponent<Health>() != null) return prefab = runner.gameObject;
        }

        return null;
    }

    public void Setup(PlayerController target, Camera cam, RunEventSettings eventSettings, List<GameObject> spawnedObjects)
    {
        player = target;
        mainCamera = cam;
        settings = eventSettings;
        spawned = spawnedObjects;

        sprite = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();
        health = GetComponent<Health>();
        body = GetComponent<Collider2D>();

        // Quem o move e este componente
        RunnerEnemy runner = GetComponent<RunnerEnemy>();
        if (runner != null) runner.enabled = false;

        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.linearVelocity = Vector2.zero;
        }

        if (body != null) body.isTrigger = true;

        // O perigo sao os cassetetes: encostar nele nao machuca
        Obstacle obstacle = GetComponent<Obstacle>();
        if (obstacle != null) Destroy(obstacle);

        transform.localScale = Vector3.one * Scale;
        if (sprite != null)
        {
            baseColor = new Color(1f, 0.55f, 0.5f);
            sprite.color = baseColor;
        }

        health.SetupBoss(settings.bossHealth);
        lastHealth = settings.bossHealth;
        Place(0f);
    }

    private void Update()
    {
        if (player == null || Time.deltaTime <= 0f || IsDefeated) return;

        // Com o tempo parado, ele congela onde esta
        if (PowerUpManager.TimeIsStopped)
        {
            if (animator != null) animator.speed = 0f;
            return;
        }

        if (animator != null) animator.speed = state == State.Tired ? 0.45f : 1f;

        CheckHit();
        if (sprite != null && tintTime > 0f && Time.time >= tintTime)
        {
            tintTime = 0f;
            sprite.color = baseColor;
        }

        UpdateState();
        Place(Time.deltaTime);
    }

    private void CheckHit()
    {
        if (health.CurrentHealth >= lastHealth) return;

        lastHealth = health.CurrentHealth;
        tintTime = Time.time + 0.15f; // depois do clarao do golpe
        if (AudioManager.Instance != null && settings.bossHitSFX != null) AudioManager.Instance.PlaySFX(settings.bossHitSFX);
        if (ScreenDamageFX.Instance != null) ScreenDamageFX.Instance.TriggerShake(0.2f, 0.25f);
        ScoreManager.Instance.ShowWorldText(transform.position, $"{lastHealth}/{settings.bossHealth}", new Color(1f, 0.4f, 0.35f));
        Enter(State.Recoiling);
    }

    private void Enter(State next)
    {
        state = next;
        timer = 0f;
        if (stars != null && stars.IsAttachedTo(transform)) stars.Stop();
        stars = null;

        switch (next)
        {
            case State.Throwing:
                throwsLeft = settings.bossThrows;
                Vfx.Attach("boss-roar-wave", transform, Vector3.zero, 1f, false, 7);
                Vfx.Attach("danger-exclamation", transform, new Vector3(-0.6f, 2.6f, 0f), 1f, false, 8);
                timer = -0.3f;
                break;
            case State.Tired:
                stars = Vfx.Attach("stun-stars", transform, new Vector3(-0.7f, 2.3f, 0f), 1.1f, false, 8);
                ScoreManager.Instance.ShowWorldText(transform.position, "CANSOU! SOCO!", new Color(1f, 0.85f, 0.3f));
                break;
        }
    }

    private void UpdateState()
    {
        timer += Time.deltaTime;

        switch (state)
        {
            case State.Entering:
                offset = Mathf.MoveTowards(offset, FarOffset, 12f * Time.deltaTime);
                if (offset <= FarOffset) Enter(State.Throwing);
                break;

            case State.Throwing:
                if (timer >= ThrowInterval)
                {
                    timer = 0f;
                    if (throwsLeft > 0) Throw();
                    else Enter(State.Approaching);
                }
                break;

            case State.Approaching:
                offset = Mathf.MoveTowards(offset, NearOffset, 7f * Time.deltaTime);
                if (offset <= NearOffset) Enter(State.Tired);
                break;

            case State.Tired:
                if (timer < settings.bossTiredTime) break;

                round++;
                Enter(round >= settings.bossRounds ? State.Leaving : State.Recoiling);
                break;

            case State.Recoiling:
                offset = Mathf.MoveTowards(offset, FarOffset, 16f * Time.deltaTime);
                if (offset >= FarOffset) Enter(State.Throwing);
                break;

            case State.Leaving:
                offset += 10f * Time.deltaTime;
                if (offset > 24f) IsGone = true;
                break;
        }
    }

    private void Throw()
    {
        throwsLeft--;

        // Alterna para cima (deslize) e para baixo (pule), com alguma surpresa
        lowNext = Random.value < 0.25f ? lowNext : !lowNext;

        float floor = transform.position.y - 1.6f;
        if (RunEvents.TryGetFloor(transform.position.x, out float y)) floor = y;

        Vector3 position = new Vector3(transform.position.x - 1.2f, floor + (lowNext ? 0.4f : 1.45f), 0f);
        GameObject baton = BossBaton.Spawn(position, sprite, lowNext);
        spawned.Add(baton);

        if (AudioManager.Instance != null && settings.throwSFX != null) AudioManager.Instance.PlaySFX(settings.throwSFX);
    }

    private void Place(float dt)
    {
        Vector3 position = transform.position;
        position.x = player.transform.position.x + offset;

        // Pes no chao, mesmo com degraus
        // Pes desenhados no chao: a base do colisor fica abaixo deles e ele pareceria flutuar
        float feet = sprite != null && sprite.sprite != null ? (transform.position.y - sprite.bounds.min.y) : 1.7f;
        float target = player.transform.position.y;
        if (RunEvents.TryGetFloor(position.x, out float floor)) target = floor + feet;
        position.y = dt > 0f ? Mathf.MoveTowards(position.y, target, 18f * dt) : target;
        transform.position = position;
    }

    private void OnDisable()
    {
        if (animator != null) animator.speed = 1f;
    }
}

/// <summary>
/// Cassetete arremessado pelo guarda-chefe.
/// </summary>
public class BossBaton : MonoBehaviour
{
    private const float Speed = 5f;

    private float spin;

    public static GameObject Spawn(Vector3 position, SpriteRenderer style, bool low)
    {
        GameObject go = new GameObject(low ? "Cassetete_Baixo" : "Cassetete_Alto");
        go.transform.position = position;

        SpriteRenderer sprite = go.AddComponent<SpriteRenderer>();
        sprite.sprite = RunEventArt.Baton;
        sprite.sharedMaterial = style.sharedMaterial;
        sprite.sortingLayerID = style.sortingLayerID;
        sprite.sortingOrder = style.sortingOrder + 1;

        CircleCollider2D trigger = go.AddComponent<CircleCollider2D>();
        trigger.isTrigger = true;
        trigger.radius = 0.3f;

        // O contato segue as regras dos demais obstaculos (furia, disfarce, ground pound...)
        go.AddComponent<Obstacle>();

        // Sem Rigidbody o gatilho so dispara porque o do jogador se move
        go.AddComponent<BossBaton>().spin = low ? 540f : 720f;
        return go;
    }

    private void Update()
    {
        if (PowerUpManager.TimeIsStopped) return;

        transform.position += Vector3.left * (Speed * Time.deltaTime);
        transform.Rotate(0f, 0f, spin * Time.deltaTime);

        if (PowerUpManager.Instance != null && transform.position.x < PowerUpManager.Instance.transform.position.x - 20f) Destroy(gameObject);
    }
}
