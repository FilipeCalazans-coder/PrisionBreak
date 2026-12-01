using UnityEngine;

/// <summary>
/// Gerencia a colisao entre o jogador e obstaculos/inimigos.
/// Agora os inimigos so sao derrotados de cima quando o jogador executa o Ground Pound.
/// </summary>
public class Obstacle : MonoBehaviour
{
    [Header("Configuracoes de Colisao")]
    [Tooltip("Tag para identificar o jogador.")]
    [SerializeField] private string playerTag = "Player";

    [Header("Dano Causado ao Jogador")]
    [Tooltip("Dano aplicado ao jogador caso colida sem usar Ground Pound.")]
    [SerializeField] private int damageToPlayer = 1;

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag(playerTag))
        {
            HandleCollision(collision.gameObject);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag(playerTag))
        {
            HandleCollision(other.gameObject);
        }
    }

    /// <summary>
    /// Processa a interacao entre o jogador e o inimigo/obstaculo.
    /// </summary>
    /// <param name="playerObj">GameObject do jogador envolvido no contato.</param>
    private void HandleCollision(GameObject playerObj)
    {
        PlayerController player = playerObj.GetComponent<PlayerController>();
        if (player == null) return;

        // 1. Caso exclusivo de derrota por cima: Ground Pound ativo
        if (player.IsGroundPounding)
        {
            // Conclui o impacto no solo/alvo e gera a resposta visual do jogador
            player.TriggerGroundPoundImpact();
            
            // Elimina o obstaculo aplicando a deformacao de esmagamento (Stomp)
            DefeatObstacle(player, DeathType.Stomp);
            return;
        }

        // 2. Poderes que mudam o contato
        PowerUpManager powers = PowerUpManager.Instance;
        if (powers != null)
        {
            // Bola de ferro: destroi o que tocar
            if (powers.IsIronBall)
            {
                Crush(player.CurrentMoveSpeed);
                return;
            }

            // Furia e carrinho: derrotam inimigos. Nos demais obstaculos a furia passa ilesa e o carrinho bate
            if (powers.IsFurious || powers.IsInCart)
            {
                if (GetComponent<Health>() != null) Crush(player.CurrentMoveSpeed);
                else powers.CrashCart();
                return;
            }

            // Disfarce: ninguem reconhece o jogador
            if (powers.IsDisguised)
            {
                powers.PassThrough(GetComponent<Collider2D>());
                return;
            }
        }

        // 3. Qualquer outro contato (incluindo cair em cima com pulo normal) causa dano ao jogador
        player.TakeDamage(damageToPlayer);
    }

    /// <summary>
    /// Derrota o inimigo (arremessado a frente) ou quebra o obstaculo, sem ferir o jogador.
    /// </summary>
    public void Crush(float attackerSpeed)
    {
        Health enemyHealth = GetComponent<Health>();
        if (enemyHealth != null)
        {
            if (enemyHealth.IsDying) return;
            enemyHealth.TakeDamage(999, DeathType.Punch, attackerSpeed);
        }
        else
        {
            GameFeel.Instance.Burst(transform.position, 12, 7f, new Color(0.8f, 0.8f, 0.9f), GetComponent<SpriteRenderer>());
            gameObject.SetActive(false);
        }

        GameFeel.Instance.HitStop(0.03f);
        if (ScreenDamageFX.Instance != null) ScreenDamageFX.Instance.TriggerShake(0.12f, 0.2f);
    }

    /// <summary>
    /// Faz o jogador quicar e causa dano letal ao inimigo com feedback de gamefeel.
    /// </summary>
    private void DefeatObstacle(PlayerController player, DeathType deathType)
    {
        // Impulsiona o jogador para cima apos o acerto
        player.Bounce();

        Health health = GetComponent<Health>();
        if (health != null)
        {
            // Aplica dano total acionando a deformacao visual configurada no Health
            health.TakeDamage(999, deathType);
        }
        else
        {
            // Se nao tiver o script Health, apenas desativa o objeto no pool
            gameObject.SetActive(false);
        }
    }
}