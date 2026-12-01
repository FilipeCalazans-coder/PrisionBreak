using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Detentos do motim: correm perto do jogador, derrubam o que encontram e tomam golpes no lugar dele.
/// Adicionado pelo PowerUpManager.
/// </summary>
public class RiotCrew : MonoBehaviour
{
    // Posicoes em relacao ao jogador; os da frente abrem caminho
    private static readonly float[] Offsets = { 2.4f, 4.6f, -1.9f, 6.8f, -3.6f };
    private static readonly Color[] Tints =
    {
        new Color(1f, 0.82f, 0.62f), new Color(0.7f, 0.86f, 1f), new Color(0.76f, 1f, 0.72f),
        new Color(1f, 0.75f, 0.85f), new Color(0.95f, 0.95f, 0.65f)
    };

    private const float CrushRadius = 1f;
    private const float CrushInterval = 0.05f;
    private const float EntryDistance = 9f;
    private const float CatchUpSpeed = 11f;
    private const float StepSpeed = 22f;

    private class Member
    {
        public SpriteRenderer sprite;
        public float offset;
        public float targetOffset;
    }

    private readonly List<Member> members = new List<Member>();
    private readonly Collider2D[] hits = new Collider2D[16];

    private PlayerController player;
    private SpriteRenderer playerSprite;
    private float feetHeight;
    private int groundMask;
    private float crushTimer;

    public int Count => members.Count;

    public void Setup(PlayerController owner, SpriteRenderer sprite)
    {
        player = owner;
        playerSprite = sprite;
        groundMask = LayerMask.GetMask("Ground");

        CapsuleCollider2D body = owner.GetComponent<CapsuleCollider2D>();
        feetHeight = body != null ? body.size.y * 0.5f - body.offset.y : 0.93f;
    }

    public void Begin(int count)
    {
        Clear(false);

        for (int i = 0; i < Mathf.Min(count, Offsets.Length); i++)
        {
            GameObject go = new GameObject("Detento_" + i);
            SpriteRenderer sprite = go.AddComponent<SpriteRenderer>();
            sprite.sharedMaterial = playerSprite.sharedMaterial;
            sprite.sortingLayerID = playerSprite.sortingLayerID;
            sprite.sortingOrder = playerSprite.sortingOrder - 1;
            sprite.color = Tints[i];
            sprite.sprite = playerSprite.sprite;

            // Entram correndo por tras
            Member member = new Member { sprite = sprite, offset = -EntryDistance - i * 1.5f, targetOffset = Offsets[i] };
            go.transform.position = transform.position + Vector3.right * member.offset;
            members.Add(member);
        }
    }

    /// <summary>Um detento toma o golpe no lugar do jogador.</summary>
    /// <returns>True se havia alguem para isso.</returns>
    public bool Sacrifice()
    {
        if (members.Count == 0) return false;

        Member member = members[members.Count - 1];
        members.RemoveAt(members.Count - 1);
        Dismiss(member);
        return true;
    }

    public void Clear(bool animated)
    {
        foreach (Member member in members)
        {
            if (animated) Dismiss(member);
            else if (member.sprite != null) Destroy(member.sprite.gameObject);
        }

        members.Clear();
    }

    private void Dismiss(Member member)
    {
        if (member.sprite == null) return;

        FadingGhost.Spawn(member.sprite, member.sprite.color, 0.35f);
        GameFeel.Instance.Dust(member.sprite.transform.position, 8, 4f, playerSprite);
        Destroy(member.sprite.gameObject);
    }

    private void Update()
    {
        if (members.Count == 0 || Time.deltaTime <= 0f) return;

        foreach (Member member in members)
        {
            member.offset = Mathf.MoveTowards(member.offset, member.targetOffset, CatchUpSpeed * Time.deltaTime);

            Vector3 position = member.sprite.transform.position;
            position.x = transform.position.x + member.offset;
            position.y = Mathf.MoveTowards(position.y, GetGroundedHeight(position), StepSpeed * Time.deltaTime);
            position.z = transform.position.z;
            member.sprite.transform.position = position;
            member.sprite.sprite = playerSprite.sprite;
        }

        crushTimer -= Time.deltaTime;
        if (crushTimer > 0f) return;

        crushTimer = CrushInterval;
        foreach (Member member in members) CrushAround(member.sprite.transform.position);
    }

    private void CrushAround(Vector2 position)
    {
        int count = Physics2D.OverlapCircle(position, CrushRadius, ContactFilter2D.noFilter, hits);
        for (int i = 0; i < count; i++)
        {
            // Quem ataca e o motim: nao entrega o disfarce do jogador
            if (hits[i].TryGetComponent(out Obstacle obstacle)) obstacle.Crush(player.CurrentMoveSpeed, false);
        }
    }

    // Chao logo abaixo, a partir da altura do jogador
    private float GetGroundedHeight(Vector3 position)
    {
        Vector2 origin = new Vector2(position.x, Mathf.Max(position.y, transform.position.y) + 0.8f);
        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, 16f, groundMask);
        return hit.collider != null ? hit.point.y + feetHeight : transform.position.y;
    }

    private void OnDestroy()
    {
        Clear(false);
    }
}
