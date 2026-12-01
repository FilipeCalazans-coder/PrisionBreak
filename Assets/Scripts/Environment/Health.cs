using System.Collections;
using UnityEngine;

/// <summary>
/// Define a forma como o inimigo foi derrotado para aplicar a deformação correta.
/// </summary>
public enum DeathType
{
    Punch, // Soco (estica verticalmente)
    Stomp  // Pisão ou Ground Pound (estica horizontalmente)
}

/// <summary>
/// Gerencia a vida do inimigo, instancia partículas e executa o efeito de gamefeel
/// antes de devolver o objeto ao ObjectPooler.
/// </summary>
public class Health : MonoBehaviour
{
    [Header("Configurações de Vida")]
    [Tooltip("Quantidade máxima e inicial de vida.")]
    [SerializeField] private int maxHealth = 1;

    [Header("Efeitos Visuais de Morte")]
    [Tooltip("Prefab do sistema de partículas a ser emitido ao morrer.")]
    [SerializeField] private GameObject deathParticlesPrefab;

    [Header("Configurações de Gamefeel na Morte")]
    [Tooltip("Duração da animação de deformação antes de desativar o objeto.")]
    [SerializeField] private float deathDuration = 0.12f;

    [Tooltip("Deformação ao levar um soco (X = encolhe, Y = estica verticalmente).")]
    [SerializeField] private Vector3 punchSquashScale = new Vector3(0.5f, 1.8f, 1f);

    [Tooltip("Deformação ao levar pisão/ground pound (X = estica horizontalmente, Y = esmaga).")]
    [SerializeField] private Vector3 stompSquashScale = new Vector3(1.8f, 0.3f, 1f);

    [Header("Impacto (Game Feel)")]
    [Tooltip("Velocidade com que o inimigo e lancado ao morrer com um soco (X e somado a corrida do jogador).")]
    [SerializeField] private Vector2 launchBoost = new Vector2(8f, 9f);
    [Tooltip("Duracao do voo apos a deformacao (segundos).")]
    [SerializeField] private float launchDuration = 0.35f;
    [Tooltip("Rotacao do corpo durante o voo (graus por segundo).")]
    [SerializeField] private float launchSpin = -720f;
    [Tooltip("Duracao do piscar branco quando o golpe nao mata.")]
    [SerializeField] private float hitFlashDuration = 0.1f;
    [Tooltip("Duracao do empurrao quando o golpe nao mata.")]
    [SerializeField] private float knockbackDuration = 0.18f;
    [Tooltip("Som ao ser atingido sem morrer (opcional).")]
    [SerializeField] private AudioClip hitSFX;
    [Tooltip("Som ao ser derrotado (opcional).")]
    [SerializeField] private AudioClip deathSFX;

    private int currentHealth;
    private bool isDying = false;

    public bool IsDying => isDying;
    public int CurrentHealth => currentHealth;

    // Chefe: perde no maximo 1 de vida por golpe, com um intervalo entre eles
    private const float BossHitCooldown = 0.5f;
    private bool isBoss;
    private float nextBossHit;

    public void SetupBoss(int bossHealth)
    {
        isBoss = true;
        maxHealth = bossHealth;
        currentHealth = bossHealth;
    }

    // Cache de componentes originais
    private SpriteRenderer spriteRenderer;
    private Collider2D col2D;
    private Rigidbody2D body;
    private RunnerEnemy runner;
    private Quaternion originalRotation;
    private float attackerSpeed;
    private Vector3 originalScale;
    private Color originalColor;
    private Material originalMaterial;

    private static Material whiteFlashMaterial;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        col2D = GetComponent<Collider2D>();
        body = GetComponent<Rigidbody2D>();
        runner = GetComponent<RunnerEnemy>();
        originalRotation = transform.localRotation;
        originalScale = transform.localScale;

        if (spriteRenderer != null)
        {
            originalColor = spriteRenderer.color;
            originalMaterial = spriteRenderer.material;
        }

        if (whiteFlashMaterial == null)
        {
            Shader flashShader = Shader.Find("GUI/Text Shader");
            if (flashShader != null)
            {
                whiteFlashMaterial = new Material(flashShader);
            }
        }
    }

    private void OnEnable()
    {
        currentHealth = maxHealth;
        isDying = false;
        transform.localScale = originalScale;
        transform.localRotation = originalRotation;

        if (body != null)
        {
            body.simulated = true;
        }

        if (col2D != null)
        {
            col2D.enabled = true;
        }

        if (spriteRenderer != null)
        {
            spriteRenderer.color = originalColor;
            spriteRenderer.material = originalMaterial;
        }
    }

    public void TakeDamage(int damageAmount, DeathType deathType = DeathType.Punch, float attackerRunSpeed = 0f, bool byPlayer = true)
    {
        if (isDying) return;

        if (isBoss)
        {
            if (Time.time < nextBossHit) return;

            nextBossHit = Time.time + BossHitCooldown;
            damageAmount = 1;
        }

        if (byPlayer && PowerUpManager.Instance != null) PowerUpManager.Instance.RegisterAttackHit();

        attackerSpeed = attackerRunSpeed;

        currentHealth -= damageAmount;

        if (currentHealth <= 0)
        {
            Die(deathType);
        }
        else
        {
            PlaySound(hitSFX);
            StopAllCoroutines();
            StartCoroutine(HitFlashRoutine());
        }
    }

    /// <summary>
    /// Empurra o inimigo para frente quando o golpe nao o derrota.
    /// </summary>
    public void Knockback(float speed)
    {
        if (isDying || body == null) return;

        if (runner != null) runner.ApplyKnockback(speed, knockbackDuration);
        else body.linearVelocity = new Vector2(speed, body.linearVelocity.y);
    }

    private IEnumerator HitFlashRoutine()
    {
        SetWhite(true);
        yield return new WaitForSeconds(hitFlashDuration);
        SetWhite(false);
    }

    private void SetWhite(bool white)
    {
        if (spriteRenderer == null) return;

        if (white && whiteFlashMaterial != null) spriteRenderer.material = whiteFlashMaterial;
        else spriteRenderer.material = originalMaterial;

        spriteRenderer.color = white ? Color.white : originalColor;
    }

    private static void PlaySound(AudioClip clip)
    {
        if (AudioManager.Instance != null && clip != null) AudioManager.Instance.PlaySFX(clip, Random.Range(0.93f, 1.07f));
    }

    public void Die(DeathType deathType = DeathType.Punch)
    {
        if (isDying) return;
        isDying = true;
        StopAllCoroutines();
        PlaySound(deathSFX);

        // 1. Desativa a colisão imediatamente
        if (col2D != null)
        {
            col2D.enabled = false;
        }

        Vfx.Play("death-poof", transform.position, 1.1f);

        // 2. Dispara a explosão de partículas brancas
        SpawnDeathParticles();

        // 3. Notifica o sistema de pontuação
        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.AddDefeatedEnemy(transform.position);
            if (deathType == DeathType.Stomp) MissionManager.Report(MissionType.PoundKills);
        }

        // 4. Derrotar inimigos faz o guarda perder terreno
        if (PursuerGuard.Instance != null)
        {
            PursuerGuard.Instance.RegisterEnemyDefeated();
        }

        // 5. Executa o efeito de Squash & Stretch
        StartCoroutine(DeathFeedbackRoutine(deathType));
    }

    private void SpawnDeathParticles()
    {
        if (deathParticlesPrefab != null)
        {
            Instantiate(deathParticlesPrefab, transform.position, Quaternion.identity);
        }
    }

    private IEnumerator DeathFeedbackRoutine(DeathType deathType)
    {
        SetWhite(true);

        // Espera sair do callback de colisao para desligar a fisica do corpo
        yield return null;
        if (body != null) body.simulated = false;

        Vector3 targetScale;
        if (deathType == DeathType.Punch)
        {
            targetScale = new Vector3(
                originalScale.x * punchSquashScale.x,
                originalScale.y * punchSquashScale.y,
                originalScale.z
            );
        }
        else
        {
            targetScale = new Vector3(
                originalScale.x * stompSquashScale.x,
                originalScale.y * stompSquashScale.y,
                originalScale.z
            );
        }

        // Soco: ja sai voando durante a deformacao, para o jogador nao atravessar o corpo
        Vector3 velocity = new Vector3(attackerSpeed + launchBoost.x, launchBoost.y, 0f);
        float elapsed = 0f;
        Vector3 initialScale = transform.localScale;

        while (elapsed < deathDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / deathDuration;

            transform.localScale = Vector3.Lerp(initialScale, targetScale, t);
            if (deathType == DeathType.Punch) Fly(ref velocity);
            yield return null;
        }

        // Soco: o corpo voa girando e some. Pisao: apenas fica esmagado
        if (deathType == DeathType.Punch)
        {
            yield return LaunchRoutine(targetScale, velocity);
        }

        transform.localScale = originalScale;
        transform.localRotation = originalRotation;
        if (spriteRenderer != null)
        {
            spriteRenderer.material = originalMaterial;
            spriteRenderer.color = originalColor;
        }

        gameObject.SetActive(false);
    }

    private void Fly(ref Vector3 velocity)
    {
        velocity.y -= 40f * Time.deltaTime;
        transform.position += velocity * Time.deltaTime;
    }

    private IEnumerator LaunchRoutine(Vector3 fromScale, Vector3 velocity)
    {
        SetWhite(false);

        float elapsed = 0f;

        while (elapsed < launchDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / launchDuration);

            Fly(ref velocity);
            transform.Rotate(0f, 0f, launchSpin * Time.deltaTime);

            // Volta da deformacao ao tamanho normal e encolhe no final
            Vector3 scale = Vector3.Lerp(fromScale, originalScale, Mathf.Clamp01(t * 4f));
            transform.localScale = scale * (1f - Mathf.InverseLerp(0.6f, 1f, t));
            yield return null;
        }
    }
}