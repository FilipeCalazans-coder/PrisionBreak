using UnityEngine;

/// <summary>
/// Controla o comportamento de um inimigo que corre na direção oposta ao jogador.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class RunnerEnemy : MonoBehaviour
{
    [Header("Configurações de Movimento")]
    [Tooltip("Velocidade com que o inimigo corre para a esquerda.")]
    [SerializeField] private float moveSpeed = 4f;

    private Rigidbody2D rb;
    private float knockbackSpeed;
    private float knockbackTimer;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    private void OnEnable()
    {
        knockbackTimer = 0f;
    }

    /// <summary>
    /// Empurra o inimigo para a direita por um instante antes de voltar a correr.
    /// </summary>
    public void ApplyKnockback(float speed, float duration)
    {
        knockbackSpeed = speed;
        knockbackTimer = duration;
    }

    private void FixedUpdate()
    {
        if (knockbackTimer > 0f)
        {
            knockbackTimer -= Time.fixedDeltaTime;
            rb.linearVelocity = new Vector2(knockbackSpeed, rb.linearVelocity.y);
            return;
        }

        if (PowerUpManager.TimeIsStopped)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        // Move o inimigo continuamente para a esquerda (eixo X negativo)
        rb.linearVelocity = new Vector2(-moveSpeed, rb.linearVelocity.y);
    }
}