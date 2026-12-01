using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sons da interface, exibidos no Inspector do GameManager.
/// </summary>
[Serializable]
public class UISoundSettings
{
    [Tooltip("Som ao clicar em qualquer botao.")]
    public AudioClip clickSFX;
    [Tooltip("Som ao tentar comprar sem moedas.")]
    public AudioClip deniedSFX;
}

/// <summary>
/// Toca os sons dos botoes. Sobrevive a troca de cena, para o clique de "Tentar novamente" e "Menu" nao ser cortado.
/// </summary>
public class UISounds : MonoBehaviour
{
    private static UISounds instance;

    private AudioSource source;
    private UISoundSettings settings;

    /// <summary>Liga o som de clique em todos os botoes da cena, inclusive os dos paineis escondidos.</summary>
    public static void Setup(UISoundSettings settings)
    {
        if (instance == null)
        {
            GameObject go = new GameObject("SonsDaInterface");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<UISounds>();
            instance.source = go.AddComponent<AudioSource>();
            instance.source.playOnAwake = false;
            instance.source.spatialBlend = 0f;
        }

        instance.settings = settings;

        foreach (Button button in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            button.onClick.AddListener(PlayClick);
        }
    }

    public static void PlayClick()
    {
        if (instance != null) instance.Play(instance.settings.clickSFX);
    }

    public static void PlayDenied()
    {
        if (instance != null) instance.Play(instance.settings.deniedSFX);
    }

    private void Play(AudioClip clip)
    {
        if (clip == null) return;

        source.volume = AudioManager.Instance != null ? AudioManager.Instance.SFXOutputVolume : 1f;
        source.PlayOneShot(clip);
    }
}
