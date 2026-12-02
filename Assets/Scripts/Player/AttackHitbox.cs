using UnityEngine;

/// <summary>
/// Aplica dano ao inimigo e aciona a animacao de soco caso o golpe seja fatal.
/// </summary>
public class AttackHitbox : MonoBehaviour
{
    [Header("Configuracoes do Golpe")]
    [Tooltip("Dano padrao caso o UpgradeManager nao esteja ativo.")]
    [SerializeField] private int fallbackDamage = 1;

    [Tooltip("Tag obrigatoria do alvo para receber o dano.")]
    [SerializeField] private string enemyTag = "Enemy";

    [Header("Impacto (Game Feel)")]
    [Tooltip("Congelamento do jogo ao acertar (segundos).")]
    [SerializeField] private float hitStopDuration = 0.05f;
    [Tooltip("Velocidade extra do empurrao (alem da corrida do jogador) em quem sobrevive ao golpe.")]
    [SerializeField] private float knockbackSpeed = 6f;

    private PlayerController player;

    private void Awake()
    {
        player = GetComponentInParent<PlayerController>();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // Objetos do cenario nao sao inimigos, mas quebram com o soco
        if (other.TryGetComponent(out SceneProp prop))
        {
            prop.Break((player != null) ? player.CurrentMoveSpeed : 0f, true);
            return;
        }

        if (!other.CompareTag(enemyTag)) return;

        Health enemyHealth = other.GetComponent<Health>();
        if (enemyHealth != null && !enemyHealth.IsDying)
        {
            int finalDamage = (UpgradeManager.Instance != null) ? UpgradeManager.Instance.CurrentDamage : fallbackDamage;

            float runSpeed = (player != null) ? player.CurrentMoveSpeed : 0f;

            // Passa o dano informando que a origem e um Soco (DeathType.Punch)
            enemyHealth.TakeDamage(finalDamage, DeathType.Punch, runSpeed);

            Vector3 contact = Vector3.Lerp(transform.position, other.bounds.center, 0.35f);
            if (other.GetComponent<BossGuard>() != null) Vfx.Play("crit-hit", contact, 0.8f, false, 6);
            else Vfx.Play(enemyHealth.IsDying ? "punch-hit" : "hit-spark", contact, enemyHealth.IsDying ? 1.2f : 0.7f, false, 6);

            if (enemyHealth.IsDying) MissionManager.Report(MissionType.PunchKills);

            // Quem sobreviveu e empurrado para frente, mais rapido que o jogador
            if (!enemyHealth.IsDying) enemyHealth.Knockback(runSpeed + knockbackSpeed);

            GameFeel.Instance.HitStop(hitStopDuration);

            // Dispara tremor na tela
            if (ScreenDamageFX.Instance != null)
            {
                ScreenDamageFX.Instance.TriggerShake(0.12f, 0.15f);
            }

            Debug.Log($"Ataque acertou {other.gameObject.name} causando {finalDamage} de dano!");
        }
    }
}