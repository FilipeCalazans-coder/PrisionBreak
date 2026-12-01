using UnityEngine;

/// <summary>
/// Adereco de cada poder do Arsenal visto no jogador: quepe do disfarce, bola presa ao pe e carrinho.
/// Adicionado pelo PowerUpManager.
/// </summary>
public class PowerUpFormVisuals : MonoBehaviour
{
    private const int ChainLinks = 3;
    private static readonly Vector2 BallOffset = new Vector2(-1.55f, -0.58f);
    private static readonly Vector2 CapOffset = new Vector2(0.38f, 0.74f);
    private static readonly Vector2 CartOffset = new Vector2(0.1f, -0.4f);

    private PowerUpManager powers;
    private SpriteRenderer player;
    private CapsuleCollider2D body;
    private SpriteRenderer cap;
    private SpriteRenderer ball;
    private SpriteRenderer cart;
    private readonly SpriteRenderer[] chain = new SpriteRenderer[ChainLinks];
    private float standingHeight;

    public void Setup(PowerUpManager manager, SpriteRenderer playerSprite, PowerUpSettings settings)
    {
        powers = manager;
        player = playerSprite;
        body = GetComponent<CapsuleCollider2D>();
        standingHeight = body != null ? body.size.y : 1.7f;

        cap = CreateSprite("Quepe", PowerUpArt.GetWorldSprite(PowerUpType.Disguise, settings), 1);
        cart = CreateSprite("Carrinho", PowerUpArt.GetWorldSprite(PowerUpType.Cart, settings), 1);
        cart.transform.localScale = new Vector3(1.2f, 1.2f, 1f);
        ball = CreateSprite("BolaDeFerro", PowerUpArt.GetWorldSprite(PowerUpType.IronBall, settings), 1);

        for (int i = 0; i < ChainLinks; i++)
        {
            chain[i] = CreateSprite("Corrente_" + i, PowerUpArt.GetWorldSprite(PowerUpType.IronBall, settings), 0);
            chain[i].transform.localScale = new Vector3(0.28f, 0.28f, 1f);
        }
    }

    private SpriteRenderer CreateSprite(string spriteName, Sprite sprite, int order)
    {
        GameObject go = new GameObject(spriteName);
        go.transform.SetParent(transform, false);

        SpriteRenderer spriteRenderer = go.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = sprite;
        spriteRenderer.enabled = false;

        if (player != null)
        {
            spriteRenderer.sharedMaterial = player.sharedMaterial;
            spriteRenderer.sortingLayerID = player.sortingLayerID;
            spriteRenderer.sortingOrder = player.sortingOrder + order;
        }

        return spriteRenderer;
    }

    private void LateUpdate()
    {
        if (powers == null || player == null) return;

        bool visible = powers.FormVisible && player.enabled;
        bool crouched = body != null && body.size.y < standingHeight * 0.9f;

        // O quepe so combina com o corpo em pe
        cap.enabled = visible && powers.IsDisguised && !crouched;
        cap.transform.localPosition = CapOffset;

        cart.enabled = visible && powers.IsInCart;
        float rattle = Mathf.Abs(Mathf.Sin(Time.time * 28f)) * 0.04f;
        cart.transform.localPosition = CartOffset + new Vector2(0f, rattle);

        bool showBall = visible && powers.IsIronBall;
        ball.enabled = showBall;
        ball.transform.localPosition = BallOffset + new Vector2(0f, Mathf.Abs(Mathf.Sin(Time.time * 9f)) * 0.12f);
        ball.transform.Rotate(0f, 0f, -540f * Time.deltaTime);

        Vector2 foot = new Vector2(-0.2f, BallOffset.y);
        for (int i = 0; i < ChainLinks; i++)
        {
            chain[i].enabled = showBall;
            chain[i].transform.localPosition = Vector2.Lerp(foot, ball.transform.localPosition, (i + 1f) / (ChainLinks + 1.6f));
        }
    }
}
