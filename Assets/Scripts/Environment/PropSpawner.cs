using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Ajustes dos objetos de cenario, exibidos no Inspector do GameManager.
/// </summary>
[Serializable]
public class PropSettings
{
    [Header("Obstaculos")]
    public bool obstacles = true;
    [Tooltip("Distancia ate o primeiro obstaculo.")]
    public float firstDistance = 60f;
    [Tooltip("Distancia minima e maxima entre um obstaculo e outro.")]
    public Vector2 interval = new Vector2(28f, 46f);
    [Tooltip("Moedas de uma caixa quebrada (minimo e maximo).")]
    public Vector2Int crateCoins = new Vector2Int(2, 5);
    [Tooltip("Duracao do tropeco em caixas e baldes (segundos).")]
    public float stumbleDuration = 0.45f;
    [Tooltip("Velocidade durante o tropeco (1 = normal).")]
    [Range(0.2f, 1f)]
    public float stumbleSpeed = 0.6f;

    [Header("Chance de cada um")]
    public float crateWeight = 4f;
    public float bucketWeight = 2f;
    public float ratWeight = 2f;
    public float barrelWeight = 1.5f;
    public float cartWeight = 1.5f;

    [Header("Decoracao")]
    public bool decoration = true;
    public Vector2 decorationInterval = new Vector2(10f, 22f);
    [Tooltip("Cor da decoracao, para ela ficar ao fundo e nao parecer obstaculo.")]
    public Color decorationTint = new Color(0.46f, 0.44f, 0.6f);

    [Header("Sons (opcionais)")]
    public AudioClip breakSFX;
    public AudioClip crashSFX;
}

/// <summary>
/// Coloca os objetos na fase logo antes de entrarem na tela, so em trechos planos e livres.
/// Adicionado pelo GameManager.
/// </summary>
public class PropSpawner : MonoBehaviour
{
    private const float Margin = 5f;
    private const float RetryStep = 0.75f;

    public static PropSpawner Instance;

    private static readonly Vector2 SmallCrateSize = new Vector2(0.9f, 1.15f);

    private static Camera view;

    private readonly List<Collider2D> hits = new List<Collider2D>();
    private readonly List<GameObject> decorations = new List<GameObject>();
    private PropSettings settings = new PropSettings();
    private PlayerController player;
    private RunEvents events;
    private float nextObstacle;
    private float nextDecoration;
    private bool started;

    public void Setup(PropSettings newSettings)
    {
        Instance = this;
        if (newSettings != null) settings = newSettings;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Cria um objeto apoiado numa posicao do chao.</summary>
    public void Spawn(SlotKind kind, Vector3 position)
    {
        if (!settings.obstacles) return;

        switch (kind)
        {
            case SlotKind.SmallCrate:
                // Sem a arte da caixa pequena, vem a grande
                if (PropArt.SmallCrate != null) SceneProp.Spawn(PropKind.Crate, PropArt.SmallCrate, position, SmallCrateSize, settings);
                else Spawn(SlotKind.BigCrate, position);
                break;
            case SlotKind.BigCrate:
                SceneProp.Spawn(PropKind.Crate, PropArt.BigCrate, position, new Vector2(1.7f, 1.85f), settings);
                break;
            case SlotKind.Bucket:
                SceneProp.Spawn(PropKind.Bucket, PropArt.Bucket, position, new Vector2(1.4f, 1.2f), settings);
                break;
            case SlotKind.Barrel:
                SceneProp.Spawn(PropKind.Barrel, PropArt.FuelBarrel, position, new Vector2(1.1f, 1.9f), settings);
                break;
            case SlotKind.Cart:
                SceneProp.Spawn(PropKind.Cart, PropArt.HandTruck, position, new Vector2(1.5f, 1.8f), settings);
                break;
            default:
                RatEnemy.Spawn(position);
                break;
        }
    }

    /// <summary>Ja saiu pela esquerda da tela, com folga.</summary>
    public static bool IsBehindScreen(float x)
    {
        return view != null && x < view.transform.position.x - view.orthographicSize * view.aspect - 8f;
    }

    /// <summary>Confirma que o chao continua na mesma altura (nem parede, nem degrau, nem buraco).</summary>
    public static bool TryGetSurface(float x, float expected, out float y)
    {
        RaycastHit2D hit = Physics2D.Raycast(new Vector2(x, expected + 1f), Vector2.down, 1.5f, LayerMask.GetMask("Ground", "Wall"));
        y = hit.point.y;
        return hit.collider != null && Mathf.Abs(y - expected) < 0.15f;
    }

    private void Update()
    {
        if (GameManager.Instance == null || !GameManager.Instance.IsGameStarted || GameManager.Instance.IsGameOver) return;

        if (view == null) view = Camera.main;
        if (player == null) player = FindFirstObjectByType<PlayerController>();
        if (events == null) events = FindFirstObjectByType<RunEvents>();
        if (view == null || player == null) return;

        float right = view.transform.position.x + view.orthographicSize * view.aspect;
        if (!started)
        {
            started = true;
            nextObstacle = player.transform.position.x + settings.firstDistance;
            nextDecoration = right;
        }

        RecycleDecoration();

        float x = right + Margin;
        if (settings.obstacles && x >= nextObstacle)
        {
            // Durante eventos e chefe a fase ja tem perigo suficiente
            bool placed = (events == null || !events.IsRunning) && PlaceObstacle(x);
            nextObstacle = x + (placed ? Random.Range(settings.interval.x, settings.interval.y) : RetryStep);
        }

        if (settings.decoration && x >= nextDecoration)
        {
            bool placed = PlaceDecoration(x);
            float spacing = BiomeVisuals.Current != null ? BiomeVisuals.Current.decorationSpacing : 1f;
            nextDecoration = x + (placed ? Random.Range(settings.decorationInterval.x, settings.decorationInterval.y) * spacing : RetryStep);
        }
    }

    // Trecho plano, com espaco para pular, sem parede nem outro perigo por perto
    private bool IsClear(float x, float before, float after, float height, float width, out float floor)
    {
        if (!RunEvents.TryGetFloor(x, out floor)) return false;

        for (float offset = -before; offset <= after; offset += 1f)
        {
            if (!TryGetSurface(x + offset, floor, out _)) return false;
        }

        int solid = LayerMask.GetMask("Ground", "Wall");
        Physics2D.OverlapArea(new Vector2(x - before, floor + 0.15f), new Vector2(x + after, floor + height), ContactFilter2D.noFilter, hits);
        foreach (Collider2D hit in hits)
        {
            if ((solid & (1 << hit.gameObject.layer)) != 0) return false;
            if (hit.GetComponent<Obstacle>() != null || hit.GetComponentInParent<Health>() != null) return false;

            // Moeda ou poder dentro do objeto
            bool pickup = hit.GetComponent<Coin>() != null || hit.GetComponent<PowerUpPickup>() != null;
            if (pickup && Mathf.Abs(hit.transform.position.x - x) < width && hit.transform.position.y < floor + 2.6f) return false;
        }

        return true;
    }

    #region OBSTACULOS

    private bool PlaceObstacle(float x)
    {
        if (!IsClear(x, 4f, 3f, 4.2f, 1.6f, out float floor)) return false;

        Vector3 position = new Vector3(x, floor, 0f);
        float[] weights = { settings.crateWeight, settings.bucketWeight, settings.ratWeight, settings.barrelWeight, settings.cartWeight };
        BiomeTheme theme = BiomeVisuals.Current;
        if (theme != null)
        {
            weights[0] *= theme.crates;
            weights[1] *= theme.buckets;
            weights[2] *= theme.rats;
            weights[3] *= theme.barrels;
            weights[4] *= theme.carts;
        }

        // Arte que nao vai para o repositorio publico: sem ela, o rato fica de fora
        if (PropArt.Rat[0] == null) weights[2] = 0f;

        switch (Choose(weights))
        {
            case 0:
                PlaceCrates(position);
                break;
            case 1:
                Spawn(SlotKind.Bucket, position);
                break;
            case 2:
                Spawn(SlotKind.Rat, position);
                break;
            case 3:
                Spawn(SlotKind.Barrel, position);
                break;
            default:
                Vfx.Play("danger-exclamation", new Vector3(x - Margin - 1.6f, floor + 2f, 0f), 1.2f, false, 8);
                Spawn(SlotKind.Cart, position);
                break;
        }

        return true;
    }

    private void PlaceCrates(Vector3 position)
    {
        // Sem a arte da caixa pequena, vem sempre a grande
        switch (PropArt.SmallCrate != null ? Random.Range(0, 3) : 0)
        {
            case 0:
                Spawn(SlotKind.BigCrate, position);
                break;
            case 1:
                Spawn(SlotKind.SmallCrate, position + Vector3.left * 0.6f);
                Spawn(SlotKind.SmallCrate, position + Vector3.right * 0.6f);
                break;
            default:
                Spawn(SlotKind.SmallCrate, position);
                break;
        }
    }

    private static int Choose(float[] weights)
    {
        float total = 0f;
        foreach (float weight in weights) total += Mathf.Max(0f, weight);

        float roll = Random.value * total;
        for (int i = 0; i < weights.Length; i++)
        {
            roll -= Mathf.Max(0f, weights[i]);
            if (roll < 0f) return i;
        }
        return 0;
    }

    #endregion

    #region DECORACAO

    private bool PlaceDecoration(float x)
    {
        if (!IsClear(x, 3f, 3f, 4f, 0f, out float floor)) return false;

        GameObject group = new GameObject("Decoracao");
        group.transform.position = new Vector3(x, floor, 0f);
        decorations.Add(group);

        switch (BiomeVisuals.Current != null ? BiomeVisuals.Current.props : PropSet.Cells)
        {
            case PropSet.Storage: DecorateStorage(group); break;
            case PropSet.Yard: DecorateYard(group); break;
            default: DecorateCells(group); break;
        }

        return true;
    }

    private void DecorateCells(GameObject group)
    {
        switch (Random.Range(0, 5))
        {
            case 0: Barrels(group); break;
            case 1: LoadedPallet(group); break;
            case 2: Cages(group); break;
            case 3:
                Add(group, PropArt.BigCrate, 0f, 0f, 0);
                Add(group, PropArt.Toolbox, 0f, 2f, 0);
                break;
            default:
                Add(group, PropArt.BoxTower, 0f, 0f, 0);
                Add(group, PropArt.RustyBarrel, 1.9f, 0f, 1);
                break;
        }
    }

    // Sem caixas nem conteineres: nesses biomas eles sao solidos e o jogador confundiria
    private void DecorateStorage(GameObject group)
    {
        switch (Random.Range(0, 6))
        {
            case 0: Add(group, PropArt.Forklift, 0f, 0f, 0); break;
            case 1:
                Add(group, PropArt.PalletJack, 0f, 0f, 0);
                Add(group, PropArt.Cardboard, -0.9f, 0.45f, 1);
                break;
            case 2:
                Add(group, PropArt.BoxTower, -1.1f, 0f, 0);
                Add(group, PropArt.Cardboard, 1f, 0f, 0);
                break;
            case 3: LoadedPallet(group); break;
            case 4: Cages(group); break;
            default:
                Add(group, PropArt.Scaffold, 0f, 0f, 0);
                Add(group, PropArt.Cardboard, 0f, 0f, 1);
                break;
        }
    }

    private void DecorateYard(GameObject group)
    {
        switch (Random.Range(0, 5))
        {
            case 0: Barrels(group); break;
            case 1: LoadedPallet(group); break;
            case 2: Add(group, PropArt.Forklift, 0f, 0f, 0); break;
            case 3: Add(group, PropArt.Scaffold, 0f, 0f, 0); break;
            default:
                Add(group, PropArt.Pallet, 0f, 0f, 0);
                Add(group, PropArt.Toolbox, 0.6f, 1f, 1);
                Add(group, PropArt.RustyBarrel, 2.9f, 0f, 1);
                break;
        }
    }

    private void Barrels(GameObject group)
    {
        Add(group, PropArt.RustyBarrel, -0.8f, 0f, 0);
        Add(group, PropArt.YellowBarrel, 0.8f, 0f, 0);
    }

    private void LoadedPallet(GameObject group)
    {
        Add(group, PropArt.Pallet, 0f, 0f, 0);
        Add(group, PropArt.Canister, -0.8f, 1f, 1);
        Add(group, PropArt.Canister, 0.7f, 1f, 1);
    }

    private void Cages(GameObject group)
    {
        Add(group, PropArt.Cage, -0.9f, 0f, 0);
        Add(group, PropArt.MetalBox, 2.1f, 0f, 1);
    }

    private void Add(GameObject group, Sprite art, float x, float y, int order)
    {
        if (art == null) return;

        GameObject go = new GameObject("Peca");
        go.transform.SetParent(group.transform, false);
        go.transform.localPosition = new Vector3(x, y, 0f);

        SpriteRenderer sprite = go.AddComponent<SpriteRenderer>();
        sprite.sprite = art;
        sprite.color = settings.decorationTint;
        sprite.sortingLayerName = "Cenario";
        sprite.sortingOrder = 6 + order;
    }

    private void RecycleDecoration()
    {
        for (int i = decorations.Count - 1; i >= 0; i--)
        {
            if (!IsBehindScreen(decorations[i].transform.position.x)) continue;

            Destroy(decorations[i]);
            decorations.RemoveAt(i);
        }
    }

    #endregion
}
