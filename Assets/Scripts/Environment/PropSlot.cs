using UnityEngine;

public enum SlotKind
{
    SmallCrate,
    BigCrate,
    Bucket,
    Barrel,
    Cart,
    Rat
}

/// <summary>
/// Ponto fixo de um bloco da fase onde nasce um objeto (caixa, barril, carrinho, rato...).
/// Fica no chao: a base do objeto e a posicao deste ponto.
/// </summary>
public class PropSlot : MonoBehaviour
{
    // Um pouco antes dos obstaculos sorteados, para eles nao cairem em cima
    private const float Margin = 9f;

    [SerializeField] private SlotKind kind;

    private bool pending;

    public SlotKind Kind
    {
        get => kind;
        set => kind = value;
    }

    private void OnEnable()
    {
        // O bloco ainda vai ser posicionado pelo ChunkSpawner
        pending = true;
    }

    private void Update()
    {
        if (!pending) return;

        Camera view = Camera.main;
        if (view == null) return;

        float right = view.transform.position.x + view.orthographicSize * view.aspect;
        if (transform.position.x > right + Margin) return;

        pending = false;
        if (PropSpawner.Instance != null) PropSpawner.Instance.Spawn(kind, transform.position);
    }

    private void OnDrawGizmos()
    {
        Vector3 size = kind == SlotKind.BigCrate ? new Vector3(2f, 2f, 0f) : new Vector3(1.2f, 1.6f, 0f);
        Gizmos.color = kind == SlotKind.Barrel ? Color.red : kind == SlotKind.Cart ? Color.cyan : kind == SlotKind.Rat ? Color.magenta : Color.yellow;
        Gizmos.DrawWireCube(transform.position + Vector3.up * (size.y * 0.5f), size);
    }
}
