using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Reprodutor dos efeitos animados de Resources/VFX (PVFX Foundry, CC0).
/// Reaproveita os objetos e carrega cada folha uma vez.
/// </summary>
public class Vfx : MonoBehaviour
{
    [Serializable]
    private class FrameData
    {
        public int x;
        public int y;
        public int ms;
    }

    [Serializable]
    private class ClipData
    {
        public string id;
        public int width;
        public int height;
        public int pivotX;
        public int pivotY;
        public bool loop;
        public bool glow;
        public FrameData[] frames;
    }

    [Serializable]
    private class ClipList
    {
        public ClipData[] clips;
    }

    /// <summary>Animacao pronta para tocar.</summary>
    public class Clip
    {
        public Sprite[] sprites;
        public float[] durations;
        public bool loop;
        public bool glow;
    }

    private const float PixelsPerUnit = 16f; // como os sprites do projeto
    private const int SafetyLimit = 80;

    private static Vfx instance;

    private readonly Dictionary<string, Clip> clips = new Dictionary<string, Clip>();
    private readonly Stack<VfxInstance> pool = new Stack<VfxInstance>();
    private Material litMaterial;
    private int activeCount;

    private static Vfx Instance
    {
        get
        {
            if (instance == null)
            {
                instance = new GameObject("Vfx").AddComponent<Vfx>();
                instance.Load();
            }
            return instance;
        }
    }

    private void Load()
    {
        TextAsset list = Resources.Load<TextAsset>("VFX/clips");
        if (list == null) return;

        foreach (ClipData data in JsonUtility.FromJson<ClipList>(list.text).clips)
        {
            Texture2D texture = Resources.Load<Texture2D>("VFX/" + data.id);
            if (texture == null) continue;

            Clip clip = new Clip
            {
                sprites = new Sprite[data.frames.Length],
                durations = new float[data.frames.Length],
                loop = data.loop,
                glow = data.glow
            };

            Vector2 pivot = new Vector2((float)data.pivotX / data.width, 1f - (float)data.pivotY / data.height);
            for (int i = 0; i < data.frames.Length; i++)
            {
                // A folha conta de cima para baixo
                Rect rect = new Rect(data.frames[i].x, texture.height - data.frames[i].y - data.height, data.width, data.height);
                clip.sprites[i] = Sprite.Create(texture, rect, pivot, PixelsPerUnit, 0, SpriteMeshType.FullRect);
                clip.durations[i] = data.frames[i].ms / 1000f;
            }

            clips[data.id] = clip;
        }
    }

    /// <summary>Carrega tudo antes da corrida, para o primeiro efeito nao engasgar.</summary>
    public static void Preload()
    {
        _ = Instance;
    }

    /// <summary>Toca um efeito numa posicao.</summary>
    public static VfxInstance Play(string id, Vector3 position, float scale = 1f, bool flip = false, int order = 4)
    {
        return Instance.Spawn(id, null, position, scale, flip, order);
    }

    /// <summary>Toca um efeito preso a um objeto (os que repetem ficam ate Stop).</summary>
    public static VfxInstance Attach(string id, Transform parent, Vector3 offset, float scale = 1f, bool flip = false, int order = 4)
    {
        return parent != null ? Instance.Spawn(id, parent, offset, scale, flip, order) : null;
    }

    private VfxInstance Spawn(string id, Transform parent, Vector3 position, float scale, bool flip, int order)
    {
        // Muitos efeitos ao mesmo tempo: os avulsos a mais sao descartados
        if (!clips.TryGetValue(id, out Clip clip) || (activeCount >= SafetyLimit && !clip.loop)) return null;

        VfxInstance effect = null;
        while (pool.Count > 0 && effect == null) effect = pool.Pop();
        if (effect == null) effect = VfxInstance.Create(this);

        if (litMaterial == null) litMaterial = effect.DefaultMaterial;
        Material glow = clip.glow ? PrisonLighting.GlowMaterial : null;

        activeCount++;
        effect.Begin(clip, parent, position, scale, flip, order, glow != null ? glow : litMaterial);
        return effect;
    }

    internal void Recycle(VfxInstance effect)
    {
        activeCount--;
        pool.Push(effect);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}

/// <summary>
/// Um efeito em andamento.
/// </summary>
public class VfxInstance : MonoBehaviour
{
    private Vfx owner;
    private SpriteRenderer sprite;
    private Vfx.Clip clip;
    private Transform follow;
    private Vector3 offset;
    private bool following;
    private int frame;
    private float timer;

    public Material DefaultMaterial { get; private set; }
    public bool IsPlaying { get; private set; }

    public Color Color
    {
        set => sprite.color = value;
    }

    /// <summary>Posicao em relacao ao objeto seguido.</summary>
    public Vector3 Offset
    {
        set => offset = value;
    }

    public static VfxInstance Create(Vfx owner)
    {
        GameObject go = new GameObject("Efeito");
        go.transform.SetParent(owner.transform, false);

        VfxInstance effect = go.AddComponent<VfxInstance>();
        effect.owner = owner;
        effect.sprite = go.AddComponent<SpriteRenderer>();
        effect.sprite.sortingLayerName = "Player";
        effect.DefaultMaterial = effect.sprite.sharedMaterial;
        return effect;
    }

    internal void Begin(Vfx.Clip newClip, Transform parent, Vector3 position, float scale, bool flip, int order, Material material)
    {
        clip = newClip;
        follow = parent;
        following = parent != null;
        offset = position;
        frame = 0;
        timer = 0f;
        IsPlaying = true;

        sprite.sharedMaterial = material;
        sprite.color = Color.white;
        sprite.sortingOrder = order;
        sprite.flipX = flip;
        sprite.sprite = clip.sprites[0];
        sprite.enabled = true;
        transform.localScale = new Vector3(scale, scale, 1f);
        transform.rotation = Quaternion.identity;
        Place();
        gameObject.SetActive(true);
    }

    public bool IsAttachedTo(Transform target)
    {
        return IsPlaying && follow == target;
    }

    /// <summary>Encerra um efeito que repete.</summary>
    public void Stop()
    {
        if (!IsPlaying) return;

        IsPlaying = false;
        follow = null;
        gameObject.SetActive(false);
        owner.Recycle(this);
    }

    private void Place()
    {
        transform.position = follow != null ? follow.position + offset : offset;
    }

    private void LateUpdate()
    {
        // O objeto seguido sumiu (inimigo derrotado, item pego, bloco reciclado)
        if (following)
        {
            if (follow == null || !follow.gameObject.activeInHierarchy)
            {
                Stop();
                return;
            }
            Place();
        }

        timer += Time.deltaTime;
        while (timer >= clip.durations[frame])
        {
            timer -= clip.durations[frame];
            frame++;
            if (frame < clip.sprites.Length) continue;

            if (!clip.loop)
            {
                Stop();
                return;
            }
            frame = 0;
        }

        sprite.sprite = clip.sprites[frame];
    }
}

/// <summary>
/// Efeitos continuos do jogador: passos, deslize, faiscas na parede e chamas da furia.
/// Adicionado pelo PlayerController.
/// </summary>
public class PlayerVfx : MonoBehaviour
{
    private const float StepInterval = 0.27f;

    private PlayerController player;
    private Rigidbody2D body;
    private float feet;
    private float stepTimer;
    private VfxInstance slide;
    private VfxInstance wall;
    private VfxInstance streaks;

    public void Setup(PlayerController owner, float feetOffset)
    {
        player = owner;
        body = owner.GetComponent<Rigidbody2D>();
        feet = feetOffset;
        Vfx.Preload();
    }

    private void Update()
    {
        if (Time.deltaTime <= 0f) return;

        bool active = !player.IsCaptured && body.simulated;
        bool grounded = active && player.IsGrounded;

        stepTimer -= Time.deltaTime;
        if (grounded && !player.IsSliding && body.linearVelocity.x > 3f && stepTimer <= 0f)
        {
            stepTimer = StepInterval;
            Vfx.Play("footstep-puff", transform.position + new Vector3(-0.35f, feet, 0f), 0.75f, false, -1);
        }

        slide = Toggle(slide, grounded && player.IsSliding, "ground-slide-trail", new Vector3(-0.95f, feet - 0.1f, 0f), 0.9f, -1);
        wall = Toggle(wall, active && player.IsWallSliding, "wall-slide-sparks", new Vector3(0.55f, -0.4f, 0f), 1f, 3);
        // Furia: rajadas de velocidade atras do corpo
        bool furious = active && PowerUpManager.Instance != null && PowerUpManager.Instance.IsFurious;
        streaks = Toggle(streaks, furious, "fury-streaks", new Vector3(-0.25f, feet, 0f), 0.9f, -2);
    }

    private VfxInstance Toggle(VfxInstance current, bool on, string id, Vector3 offset, float scale, int order)
    {
        // Ja foi encerrado e reaproveitado por outro efeito
        if (current != null && !current.IsAttachedTo(transform)) current = null;

        if (on && current == null) return Vfx.Attach(id, transform, offset, scale, false, order);

        if (!on && current != null)
        {
            current.Stop();
            return null;
        }

        return current;
    }
}
