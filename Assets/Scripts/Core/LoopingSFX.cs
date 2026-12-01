using UnityEngine;

/// <summary>
/// Som continuo com entrada e saida suaves, que respeita o volume de efeitos e se cala com o jogo parado.
/// </summary>
public class LoopingSFX : MonoBehaviour
{
    private const float FadeInTime = 0.2f;
    private const float FadeOutTime = 0.4f;
    private const float PauseFadeTime = 0.12f;

    private AudioSource source;
    private float volume;
    private float current;

    /// <summary>Intensidade desejada, de 0 (parado) a 1.</summary>
    public float Level { get; set; }

    /// <summary>Cria o som no objeto indicado. Retorna null se nao houver clip.</summary>
    public static LoopingSFX Create(GameObject owner, AudioClip clip, float volume)
    {
        if (clip == null) return null;

        LoopingSFX loop = owner.AddComponent<LoopingSFX>();
        loop.volume = volume;
        loop.source = owner.AddComponent<AudioSource>();
        loop.source.clip = clip;
        loop.source.loop = true;
        loop.source.playOnAwake = false;
        loop.source.spatialBlend = 0f;
        loop.source.volume = 0f;
        return loop;
    }

    private void Update()
    {
        // Menu, pausa e Game Over congelam o tempo: o som some, mesmo que o efeito continue ativo
        bool frozen = Time.timeScale <= 0f;
        float target = frozen ? 0f : Mathf.Clamp01(Level);
        float fade = frozen ? PauseFadeTime : target > current ? FadeInTime : FadeOutTime;
        current = Mathf.MoveTowards(current, target, Time.unscaledDeltaTime / fade);

        if (current <= 0f)
        {
            if (source.isPlaying) source.Stop();
            return;
        }

        source.volume = current * volume * (AudioManager.Instance != null ? AudioManager.Instance.SFXOutputVolume : 1f);
        if (!source.isPlaying) source.Play();
    }

    private void OnDisable()
    {
        current = 0f;
        if (source != null) source.Stop();
    }
}
