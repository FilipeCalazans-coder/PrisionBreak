using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Pos-processamento: liga o perfil da prisao na camera e reage a dano, perigo e poderes.
/// Adicionado pelo GameManager.
/// </summary>
public class PrisonPostFX : MonoBehaviour
{
    public static PrisonPostFX Instance;

    private AmbienceSettings settings;
    private VolumeProfile reactionProfile;
    private ChromaticAberration chromatic;
    private LensDistortion distortion;
    private ColorAdjustments color;
    private Vignette vignette;
    private float hit;
    private float impact;
    private float fury;
    private float frozen;
    private float dark;
    private float danger;
    private float baseVignette = 0.3f;
    private Color baseVignetteColor = Color.black;
    private float baseContrast;
    private float baseSaturation;
    private float baseExposure;

    public void Setup(AmbienceSettings newSettings)
    {
        Instance = this;
        settings = newSettings ?? new AmbienceSettings();

        Camera mainCamera = Camera.main;
        VolumeProfile profile = Resources.Load<VolumeProfile>("PrisonPostProcess");
        if (!settings.postProcessing || mainCamera == null || profile == null)
        {
            enabled = false;
            return;
        }

        mainCamera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

        CreateVolume("PosProcessamento", profile, 0f);
        ReadBase(profile);

        // Por cima do perfil fixo, um que muda durante a partida
        reactionProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        chromatic = reactionProfile.Add<ChromaticAberration>(false);
        distortion = reactionProfile.Add<LensDistortion>(false);
        color = reactionProfile.Add<ColorAdjustments>(false);
        vignette = reactionProfile.Add<Vignette>(false);
        CreateVolume("Reacoes", reactionProfile, 10f);
    }

    private void CreateVolume(string volumeName, VolumeProfile profile, float priority)
    {
        GameObject go = new GameObject(volumeName);
        go.transform.SetParent(transform, false);

        Volume volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = priority;
        volume.sharedProfile = profile;
    }

    private void ReadBase(VolumeProfile profile)
    {
        if (profile.TryGet(out Vignette baseVig))
        {
            baseVignette = baseVig.intensity.value;
            baseVignetteColor = baseVig.color.value;
        }

        if (profile.TryGet(out ColorAdjustments baseAdjust))
        {
            baseContrast = baseAdjust.contrast.value;
            baseSaturation = baseAdjust.saturation.value;
            baseExposure = baseAdjust.postExposure.value;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (reactionProfile != null) Destroy(reactionProfile);
    }

    /// <summary>Golpe no jogador.</summary>
    public static void Hit(float strength)
    {
        if (Instance != null) Instance.hit = Mathf.Max(Instance.hit, strength);
    }

    /// <summary>Impacto forte (ground pound, queda do chefe).</summary>
    public static void Impact(float strength)
    {
        if (Instance != null) Instance.impact = Mathf.Max(Instance.impact, strength);
    }

    private void Update()
    {
        if (reactionProfile == null) return;

        float dt = Time.unscaledDeltaTime;
        PowerUpManager powers = PowerUpManager.Instance;

        hit = Mathf.MoveTowards(hit, 0f, dt * 2.2f);
        impact = Mathf.MoveTowards(impact, 0f, dt * 5f);
        fury = Approach(fury, powers != null && (powers.IsFurious || powers.IsInCart), dt * 3f);
        frozen = Approach(frozen, PowerUpManager.TimeIsStopped, dt * 4f);
        dark = Approach(dark, PrisonLighting.Instance != null && PrisonLighting.Instance.Power < 0.5f, dt * 2f);

        float threat = PursuerGuard.Instance != null ? PursuerGuard.Instance.ThreatLevel : 0f;
        danger = Mathf.MoveTowards(danger, threat, dt * 1.5f);

        Apply(settings.reactions);
    }

    private static float Approach(float value, bool on, float step)
    {
        return Mathf.MoveTowards(value, on ? 1f : 0f, step);
    }

    private void Apply(float amount)
    {
        chromatic.intensity.Override(amount * Mathf.Clamp01(hit * 0.7f + fury * 0.22f + impact * 0.3f));
        distortion.intensity.Override(-amount * (impact * 0.22f + hit * 0.12f));

        color.contrast.Override(baseContrast + amount * (frozen * 10f + dark * 6f));
        color.saturation.Override(baseSaturation + amount * (fury * 14f - frozen * 55f - dark * 12f - hit * 25f));
        color.postExposure.Override(baseExposure + amount * (fury * 0.12f - dark * 0.05f));
        color.colorFilter.Override(Color.Lerp(Color.white, new Color(0.78f, 0.9f, 1f), frozen * amount));

        // Perigo: as bordas escurecem em vermelho, pulsando como um coracao
        float pulse = danger * (0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f));
        vignette.intensity.Override(Mathf.Clamp(baseVignette + amount * (pulse * 0.12f + hit * 0.16f + dark * 0.12f), 0f, 0.6f));
        vignette.color.Override(Color.Lerp(baseVignetteColor, new Color(0.35f, 0.02f, 0.04f), amount * Mathf.Clamp01(pulse * 0.6f + hit)));
        vignette.smoothness.Override(0.45f);
    }
}
