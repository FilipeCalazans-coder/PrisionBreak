using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Desenhos padrao dos poderes em pixel art, gerados por codigo (usados enquanto nao houver sprites proprios).
/// </summary>
public static class PowerUpArt
{
    private static readonly Dictionary<PowerUpType, Sprite> icons = new Dictionary<PowerUpType, Sprite>();
    private static Sprite ring;

    // K = contorno, W = branco, R = vermelho, B = azul, C = azul claro, Y = amarelo
    private static readonly string[] MagnetPixels =
    {
        "............",
        ".KKKK..KKKK.",
        ".KWWK..KWWK.",
        ".KWWK..KWWK.",
        ".KRRK..KRRK.",
        ".KRRK..KRRK.",
        ".KRRK..KRRK.",
        ".KRRKKKKRRK.",
        ".KRRRRRRRRK.",
        "..KRRRRRRK..",
        "...KKKKKK...",
        "............"
    };

    private static readonly string[] ShieldPixels =
    {
        "............",
        ".KKKKKKKKKK.",
        ".KCCCCBBBBK.",
        ".KCCCCBBBBK.",
        ".KCCCCBBBBK.",
        ".KBBBBCCCCK.",
        ".KBBBBCCCCK.",
        ".KBBBBCCCCK.",
        "..KBBBCCCK..",
        "...KBBCCK...",
        "....KBCK....",
        ".....KK....."
    };

    private static readonly string[] FuryPixels =
    {
        "......KKKKK.",
        ".....KYYYK..",
        "....KYYYK...",
        "...KYYYK....",
        "..KYYYKKKK..",
        "..KYYYYYYK..",
        "..KKKKYYK...",
        "....KYYK....",
        "...KYYK.....",
        "..KYYK......",
        "..KYK.......",
        "..KK........"
    };

    public static Sprite GetIcon(PowerUpType type, PowerUpSettings settings)
    {
        Sprite custom = null;
        if (settings != null)
        {
            custom = type == PowerUpType.Magnet ? settings.magnetSprite
                : type == PowerUpType.Shield ? settings.shieldSprite
                : settings.furySprite;
        }

        if (custom != null) return custom;

        if (!icons.TryGetValue(type, out Sprite icon) || icon == null)
        {
            icon = Build(type == PowerUpType.Magnet ? MagnetPixels : type == PowerUpType.Shield ? ShieldPixels : FuryPixels);
            icons[type] = icon;
        }

        return icon;
    }

    public static Color GetColor(PowerUpType type)
    {
        switch (type)
        {
            case PowerUpType.Magnet: return new Color(1f, 0.45f, 0.45f);
            case PowerUpType.Shield: return new Color(0.45f, 0.85f, 1f);
            default: return new Color(1f, 0.8f, 0.25f);
        }
    }

    public static string GetName(PowerUpType type)
    {
        switch (type)
        {
            case PowerUpType.Magnet: return "ÍMÃ!";
            case PowerUpType.Shield: return "ESCUDO!";
            default: return "FÚRIA!";
        }
    }

    /// <summary>Anel usado em volta do jogador e dos itens.</summary>
    public static Sprite Ring
    {
        get
        {
            if (ring != null) return ring;

            const int size = 32;
            Texture2D texture = CreateTexture(size, size);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f));
                    float alpha = distance > 15.5f ? 0f : distance > 13.5f ? 1f : 0.18f;
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            texture.Apply();
            ring = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 12f);
            return ring;
        }
    }

    private static Sprite Build(string[] rows)
    {
        int width = rows[0].Length;
        int height = rows.Length;
        Texture2D texture = CreateTexture(width, height);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                texture.SetPixel(x, height - 1 - y, ToColor(rows[y][x]));
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 9f);
    }

    private static Texture2D CreateTexture(int width, int height)
    {
        return new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
    }

    private static Color ToColor(char pixel)
    {
        switch (pixel)
        {
            case 'K': return new Color(0.08f, 0.06f, 0.12f);
            case 'W': return new Color(0.95f, 0.95f, 1f);
            case 'R': return new Color(0.9f, 0.2f, 0.25f);
            case 'B': return new Color(0.2f, 0.45f, 0.95f);
            case 'C': return new Color(0.5f, 0.85f, 1f);
            case 'Y': return new Color(1f, 0.82f, 0.2f);
            default: return Color.clear;
        }
    }
}
