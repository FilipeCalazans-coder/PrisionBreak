using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gerencia a criacao procedural de blocos e garante que o jogador
/// seja posicionado exatamente no centro horizontal do primeiro chunk.
/// </summary>
public class ChunkSpawner : MonoBehaviour
{
    public static ChunkSpawner Instance;

    [Header("Referencias Principais")]
    [Tooltip("Transform do jogador para monitorar o avanco horizontal.")]
    [SerializeField] private Transform playerTransform;

    [Header("Configuracao do Bloco Inicial")]
    [Tooltip("Tag no ObjectPooler correspondente ao Chunk inicial.")]
    [SerializeField] private string startingChunkTag = "StartingChunk";

    [Header("Configuracoes de Geracao")]
    [Tooltip("Largura de seguranca caso o Chunk nao tenha o script Chunk anexado.")]
    [SerializeField] private float fallbackChunkWidth = 20f;
    [Tooltip("Quantidade de blocos mantidos ativos simultaneamente.")]
    [SerializeField] private int initialChunksCount = 5;
    [Tooltip("Distancia a frente do jogador para acionar a criacao do proximo bloco.")]
    [SerializeField] private float spawnDistanceThreshold = 30f;

    [Header("Dificuldade Progressiva")]
    [Tooltip("Distancia em que os blocos dificeis atingem a frequencia maxima.")]
    [SerializeField] private float fullDifficultyDistance = 800f;
    [Tooltip("Chance relativa do bloco menos favorecido (os dificeis no comeco, os faceis no fim). 1 = todos iguais.")]
    [Range(0.02f, 1f)]
    [SerializeField] private float minChunkWeight = 0.15f;

    // Os ultimos blocos nao se repetem (e assim nenhum bloco do pool e reusado na tela)
    private const int RecentCount = 3;
    private readonly List<string> recentTags = new List<string>();

    private struct BiomeStart
    {
        public float x;
        public int index;
    }

    private readonly List<BiomeStart> biomeStarts = new List<BiomeStart>();
    private float startX;
    private readonly Dictionary<string, int> difficultyCache = new Dictionary<string, int>();
    private readonly List<string> candidateTags = new List<string>();

    // Coordenada horizontal onde o ultimo bloco gerado terminou (por rota)
    private float currentGroundEndX = 0f;
    private float currentRoofEndX = 0f;

    // Fila para reaproveitamento de memoria (pooling)
    private Queue<GameObject> activeChunks = new Queue<GameObject>();

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    private void Start()
    {
        // Garante a busca do jogador caso a referencia nao tenha sido colocada no Inspector
        if (playerTransform == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                playerTransform = playerObj.transform;
            }
        }

        currentGroundEndX = 0f;
        currentRoofEndX = 0f;

        // 1. Gera o primeiro bloco de seguranca
        GameObject firstChunk = SpawnSpecificChunk(startingChunkTag, GetHeightForRoute(RouteLayer.Default), ref currentGroundEndX);

        // 2. Posiciona o jogador com precisao no meio horizontal desse bloco inicial
        PositionPlayerAtChunkCenter(firstChunk);

        // 3. Preenche os blocos seguintes da esteira
        for (int i = 1; i < initialChunksCount; i++)
        {
            SpawnNextChunkInActiveRoute();
        }
    }

    /// <summary>
    /// Calcula o ponto central exato do primeiro bloco e reposiciona o jogador e sua fisica.
    /// </summary>
    /// <param name="chunkObj">GameObject do primeiro chunk instanciado.</param>
    private void PositionPlayerAtChunkCenter(GameObject chunkObj)
    {
        if (chunkObj == null || playerTransform == null) return;

        Chunk chunkComponent = chunkObj.GetComponent<Chunk>();
        float minX = -fallbackChunkWidth / 2f;
        float maxX = fallbackChunkWidth / 2f;

        // Obtem as bordas reais do colisor do chunk se o script existir
        if (chunkComponent != null)
        {
            chunkComponent.GetLocalHorizontalBounds(out minX, out maxX);
        }

        // Formula correta do centro horizontal: posicao X do objeto somada a media dos limites locais
        float middleX = chunkObj.transform.position.x + ((minX + maxX) / 2f);
        startX = middleX;

        // Reposiciona o jogador no eixo X mantendo a sua altura Y original da cena
        Vector3 newPlayerPosition = new Vector3(middleX, playerTransform.position.y, playerTransform.position.z);
        playerTransform.position = newPlayerPosition;

        // Atualiza tambem o Rigidbody2D para evitar conflito de teletransporte na fisica da Unity
        Rigidbody2D playerRb = playerTransform.GetComponent<Rigidbody2D>();
        if (playerRb != null)
        {
            playerRb.position = new Vector2(middleX, playerTransform.position.y);
            playerRb.linearVelocity = Vector2.zero;
        }

        Debug.Log($"[ChunkSpawner] Jogador reposicionado com sucesso no meio da primeira chunk: X = {middleX}");
    }

    private void Update()
    {
        if (playerTransform == null) return;

        RouteLayer currentRoute = GetCurrentActiveRoute();
        float currentEndX = (currentRoute == RouteLayer.UpperRoof) ? currentRoofEndX : currentGroundEndX;

        // Gera novos blocos na rota ativa conforme o jogador se aproxima do final do chao
        // (ou da tela, que segue sozinha quando o jogador fica travado)
        float referenceX = playerTransform.position.x;
        if (CameraFollowTarget.Instance != null)
        {
            referenceX = Mathf.Max(referenceX, CameraFollowTarget.Instance.transform.position.x);
        }

        if (currentEndX - referenceX < spawnDistanceThreshold)
        {
            SpawnNextChunkInActiveRoute();
            RecycleOldestChunk();
        }
    }

    /// <summary>
    /// Bioma do bloco que esta numa coordenada.
    /// </summary>
    public int BiomeAt(float x)
    {
        int index = 0;
        foreach (BiomeStart start in biomeStarts)
        {
            if (x >= start.x) index = start.index;
        }
        return index;
    }

    private int EnterBiome(float x)
    {
        int index = BiomeManager.Instance.GetBiomeIndex(x - startX);
        if (biomeStarts.Count == 0 || biomeStarts[biomeStarts.Count - 1].index != index)
        {
            biomeStarts.Add(new BiomeStart { x = x, index = index });
        }
        return index;
    }

    public void SwitchRouteAndSpawnImmediate(RouteLayer newRoute, float transitionX)
    {
        float targetY = GetHeightForRoute(newRoute);

        if (newRoute == RouteLayer.UpperRoof)
        {
            if (currentRoofEndX < transitionX)
            {
                currentRoofEndX = transitionX;
            }

            for (int i = 0; i < 3; i++)
            {
                SpawnChunkForRoute(newRoute, targetY, ref currentRoofEndX);
            }
        }
        else
        {
            if (currentGroundEndX < transitionX)
            {
                currentGroundEndX = transitionX;
            }

            for (int i = 0; i < 3; i++)
            {
                SpawnChunkForRoute(newRoute, targetY, ref currentGroundEndX);
            }
        }
    }

    private void SpawnNextChunkInActiveRoute()
    {
        RouteLayer currentRoute = GetCurrentActiveRoute();
        float targetY = GetHeightForRoute(currentRoute);

        if (currentRoute == RouteLayer.UpperRoof)
        {
            SpawnChunkForRoute(currentRoute, targetY, ref currentRoofEndX);
        }
        else
        {
            SpawnChunkForRoute(currentRoute, targetY, ref currentGroundEndX);
        }
    }

    private void SpawnChunkForRoute(RouteLayer route, float targetY, ref float endXReference)
    {
        List<string> currentTags = null;
        if (BiomeManager.Instance != null)
        {
            currentTags = route == RouteLayer.Default
                ? BiomeManager.Instance.GetGroundChunkTags(EnterBiome(endXReference))
                : BiomeManager.Instance.GetCurrentGroundChunkTags();
        }

        if (currentTags == null || currentTags.Count == 0) return;

        string selectedTag = ChooseChunkTag(currentTags, endXReference);

        SpawnSpecificChunk(selectedTag, targetY, ref endXReference);
    }

    /// <summary>
    /// Sorteia o proximo bloco: nunca repete os ultimos e favorece os dificeis conforme a distancia.
    /// </summary>
    private string ChooseChunkTag(List<string> tags, float distance)
    {
        candidateTags.Clear();
        int easiest = int.MaxValue;
        int hardest = int.MinValue;

        foreach (string tag in tags)
        {
            if (recentTags.Contains(tag)) continue;

            int difficulty = GetDifficulty(tag);
            easiest = Mathf.Min(easiest, difficulty);
            hardest = Mathf.Max(hardest, difficulty);
            candidateTags.Add(tag);
        }

        // Poucos tipos de bloco: nao ha como evitar a repeticao
        if (candidateTags.Count == 0) return Remember(tags[Random.Range(0, tags.Count)]);

        float progress = Mathf.Clamp01(distance / Mathf.Max(1f, fullDifficultyDistance));
        float total = 0f;
        foreach (string tag in candidateTags) total += GetWeight(tag, easiest, hardest, progress);

        float roll = Random.value * total;
        string chosen = candidateTags[candidateTags.Count - 1];
        foreach (string tag in candidateTags)
        {
            roll -= GetWeight(tag, easiest, hardest, progress);
            if (roll <= 0f)
            {
                chosen = tag;
                break;
            }
        }

        return Remember(chosen);
    }

    private string Remember(string tag)
    {
        recentTags.Add(tag);
        if (recentTags.Count > RecentCount) recentTags.RemoveAt(0);
        return tag;
    }

    private float GetWeight(string tag, int easiest, int hardest, float progress)
    {
        if (hardest <= easiest) return 1f;

        float difficulty = (GetDifficulty(tag) - easiest) / (float)(hardest - easiest);
        float startWeight = Mathf.Lerp(1f, minChunkWeight, difficulty);
        float endWeight = Mathf.Lerp(minChunkWeight, 1f, difficulty);
        return Mathf.Lerp(startWeight, endWeight, progress);
    }

    private int GetDifficulty(string tag)
    {
        if (difficultyCache.TryGetValue(tag, out int cached)) return cached;

        GameObject prefab = ObjectPooler.Instance != null ? ObjectPooler.Instance.GetPrefab(tag) : null;
        Chunk chunk = prefab != null ? prefab.GetComponent<Chunk>() : null;
        int difficulty = chunk != null ? chunk.GetDifficulty() : 0;
        difficultyCache[tag] = difficulty;
        return difficulty;
    }

    /// <summary>
    /// Encaixa o Chunk na posicao horizontal continua da rota indicada e devolve a instancia gerada.
    /// </summary>
    private GameObject SpawnSpecificChunk(string chunkTag, float targetY, ref float endXReference)
    {
        if (ObjectPooler.Instance == null) return null;

        GameObject newChunk = ObjectPooler.Instance.SpawnFromPool(chunkTag, Vector3.zero, Quaternion.identity);
        if (newChunk == null) return null;

        activeChunks.Enqueue(newChunk);
        PrisonLighting.PrepareChunk(newChunk);

        Chunk chunkComponent = newChunk.GetComponent<Chunk>();
        float minX = -fallbackChunkWidth / 2f;
        float maxX = fallbackChunkWidth / 2f;

        if (chunkComponent != null)
        {
            chunkComponent.GetLocalHorizontalBounds(out minX, out maxX);
        }

        // Encaixa a borda esquerda do novo chunk no ponto onde o anterior terminou
        float spawnCenterX = endXReference - minX;
        newChunk.transform.position = new Vector3(spawnCenterX, targetY, 0f);

        // Atualiza a coordenada final do chao
        endXReference = spawnCenterX + maxX;

        return newChunk;
    }

    private RouteLayer GetCurrentActiveRoute()
    {
        if (BiomeManager.Instance != null)
        {
            return BiomeManager.Instance.CurrentRoute;
        }

        return RouteLayer.Default;
    }

    private float GetHeightForRoute(RouteLayer route)
    {
        if (BiomeManager.Instance != null)
        {
            return BiomeManager.Instance.GetCurrentRouteHeight();
        }

        return 0f;
    }

    private void RecycleOldestChunk()
    {
        if (activeChunks.Count > initialChunksCount * 2)
        {
            GameObject chunkToRecycle = activeChunks.Dequeue();
            chunkToRecycle.SetActive(false);
        }
    }
}