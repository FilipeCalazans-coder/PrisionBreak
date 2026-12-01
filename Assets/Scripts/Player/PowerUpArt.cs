using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Desenhos padrao dos poderes em pixel art, gerados por codigo (usados enquanto nao houver sprites proprios).
/// </summary>
public static class PowerUpArt
{
    private static readonly Dictionary<PowerUpType, Sprite> icons = new Dictionary<PowerUpType, Sprite>();
    private static Sprite ring;

    // K = contorno, W = branco, R = vermelho, B = azul, C = azul claro, Y = amarelo, G = cinza, L = cinza claro, N = azul-marinho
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

    private static readonly string[] DisguisePixels =
    {
        "............",
        "............",
        "..KKKKKKKK..",
        ".KBBBBBBBBK.",
        "KBBBBYYBBBBK",
        "KBBBYYYYBBBK",
        ".KBBBYYBBBK.",
        "..KNNNNNNK..",
        "..KNNNNNNK..",
        "..KKKKKKKKK.",
        "...KGGGGGGGK",
        "....KKKKKKK."
    };

    private static readonly string[] IronBallPixels =
    {
        "KK..........",
        "KLK.........",
        ".KLKKKKKK...",
        "..KKGGGGGK..",
        "..KGLLGGGGK.",
        ".KGLWLGGGGGK",
        ".KGLLGGGGGGK",
        ".KGGGGGGGGGK",
        ".KGGGGGGGGNK",
        "..KGGGGGNNK.",
        "...KGGNNNK..",
        "....KKKKK..."
    };

    private static readonly string[] CartPixels =
    {
        "............",
        "KKK.........",
        "..KK........",
        "..KWWWWWWWWK",
        "..KKKKKKKKKK",
        "..KLLLLLLLLK",
        "..KLCLCLCLCK",
        "..KLLLLLLLLK",
        "...KLLLLLLK.",
        "...KKKKKKKK.",
        "...KGK..KGK.",
        "...KKK..KKK."
    };

    private static readonly string[] SmokePixels =
    {
        "............",
        "....KKKK....",
        "...KWWWWKK..",
        "..KWWWWLWWK.",
        ".KKWWLWWWWK.",
        "KWWWWWWWLWWK",
        "KWLWWWWWWWWK",
        "KLWWWLLWWWLK",
        ".KLLWWWWLLK.",
        "..KKLLLLKK..",
        "....KKKK....",
        "............"
    };

    private static readonly string[] ClockPixels =
    {
        "...KKKKKK...",
        ".KKYYYYYYKK.",
        ".KYWWKKWWYK.",
        "KYWWWKWWWWYK",
        "KYWWWKWWWWYK",
        "KYKWWKWWWKYK",
        "KYKWWKKKWKYK",
        "KYWWWWWWWWYK",
        "KYWWWWWWWWYK",
        ".KYWWKKWWYK.",
        ".KKYYYYYYKK.",
        "...KKKKKK..."
    };

    private static readonly string[] RiotPixels =
    {
        "............",
        "..KKKK......",
        ".KKRRKK.KKK.",
        ".KRRRRKKRRK.",
        ".KRRRRRRRRK.",
        ".KRRRRRRRRK.",
        ".KRRRRRRRRK.",
        ".KKRRRRRRK..",
        "..KKRRRRK...",
        "...KWWWWK...",
        "...KWWWWK...",
        "...KKKKKK..."
    };

    // Desenhos vistos em jogo (16 pixels por unidade, como os sprites do projeto)
    private static readonly string[] CapWorldPixels =
    {
        "...KKKKKKKKKK....",
        "..KBBBBBBBBBBK...",
        ".KBBBBBBYYBBBBK..",
        ".KBBBBBBYYBBBBK..",
        "..KBBBBBBBBBBK...",
        "..KNNNNNNNNNNK...",
        "..KKKKKKKKKKKKKK.",
        "........KGGGGGGGK",
        ".........KKKKKKK."
    };

    private static readonly string[] CartWorldPixels =
    {
        "KKKK..........................",
        "KLLK..........................",
        ".KLK..........................",
        ".KKWWWWWWWWWWWWWWWWWWWWWWWWKK.",
        ".KWWLWWWLWWWWWLWWWWLWWWWLWWWK.",
        ".KKKKKKKKKKKKKKKKKKKKKKKKKKKK.",
        ".KLLLLLLLLLLLLLLLLLLLLLLLLLLK.",
        ".KLCCLLCCLLCCLLCCLLCCLLCCLLLK.",
        ".KLCCLLCCLLCCLLCCLLCCLLCCLLLK.",
        ".KLLLLLLLLLLLLLLLLLLLLLLLLLLK.",
        "..KLCCLLCCLLCCLLCCLLCCLLCCLK..",
        "..KLCCLLCCLLCCLLCCLLCCLLCCLK..",
        "..KLLLLLLLLLLLLLLLLLLLLLLLLK..",
        "..KKKKKKKKKKKKKKKKKKKKKKKKKK..",
        "...KGGGK..............KGGGK...",
        "...KGLGK..............KGLGK...",
        "...KKKKK..............KKKKK..."
    };

    private static Sprite capWorld;
    private static Sprite ballWorld;
    private static Sprite cartWorld;

    /// <summary>Quepe, bola ou carrinho mostrados no jogador.</summary>
    public static Sprite GetWorldSprite(PowerUpType type, PowerUpSettings settings)
    {
        switch (type)
        {
            case PowerUpType.Disguise:
                if (settings != null && settings.disguiseWorldSprite != null) return settings.disguiseWorldSprite;
                if (capWorld == null) capWorld = Build(CapWorldPixels, 16f);
                return capWorld;
            case PowerUpType.IronBall:
                if (settings != null && settings.ironBallWorldSprite != null) return settings.ironBallWorldSprite;
                if (ballWorld == null) ballWorld = BuildBall(14);
                return ballWorld;
            default:
                if (settings != null && settings.cartWorldSprite != null) return settings.cartWorldSprite;
                if (cartWorld == null) cartWorld = Build(CartWorldPixels, 16f);
                return cartWorld;
        }
    }

    private static Sprite BuildBall(int size)
    {
        Texture2D texture = CreateTexture(size, size);
        Vector2 center = new Vector2(size / 2f, size / 2f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 point = new Vector2(x + 0.5f, y + 0.5f);
                float distance = Vector2.Distance(point, center);
                float light = Vector2.Distance(point, center + new Vector2(-size * 0.2f, size * 0.2f));
                char pixel = distance > size * 0.5f ? '.' : distance > size * 0.5f - 1.2f ? 'K' : light < size * 0.12f ? 'W' : light < size * 0.28f ? 'L' : light > size * 0.52f ? 'N' : 'G';
                texture.SetPixel(x, y, ToColor(pixel));
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
    }

    public static Sprite GetIcon(PowerUpType type, PowerUpSettings settings)
    {
        Sprite custom = null;
        if (settings != null)
        {
            switch (type)
            {
                case PowerUpType.Magnet: custom = settings.magnetSprite; break;
                case PowerUpType.Shield: custom = settings.shieldSprite; break;
                case PowerUpType.Fury: custom = settings.furySprite; break;
                case PowerUpType.Disguise: custom = settings.disguiseSprite; break;
                case PowerUpType.IronBall: custom = settings.ironBallSprite; break;
                case PowerUpType.Cart: custom = settings.cartSprite; break;
                case PowerUpType.Smoke: custom = settings.smokeSprite; break;
                case PowerUpType.Clock: custom = settings.clockSprite; break;
                case PowerUpType.Riot: custom = settings.riotSprite; break;
            }
        }

        if (custom != null) return custom;

        if (!icons.TryGetValue(type, out Sprite icon) || icon == null)
        {
            icon = Build(GetPixels(type), 9f);
            icons[type] = icon;
        }

        return icon;
    }

    private static string[] GetPixels(PowerUpType type)
    {
        switch (type)
        {
            case PowerUpType.Magnet: return MagnetPixels;
            case PowerUpType.Shield: return ShieldPixels;
            case PowerUpType.Disguise: return DisguisePixels;
            case PowerUpType.IronBall: return IronBallPixels;
            case PowerUpType.Cart: return CartPixels;
            case PowerUpType.Smoke: return SmokePixels;
            case PowerUpType.Clock: return ClockPixels;
            case PowerUpType.Riot: return RiotPixels;
            default: return FuryPixels;
        }
    }

    public static Color GetColor(PowerUpType type)
    {
        switch (type)
        {
            case PowerUpType.Magnet: return new Color(1f, 0.45f, 0.45f);
            case PowerUpType.Shield: return new Color(0.45f, 0.85f, 1f);
            case PowerUpType.Disguise: return new Color(0.45f, 0.58f, 1f);
            case PowerUpType.IronBall: return new Color(0.7f, 0.72f, 0.8f);
            case PowerUpType.Cart: return new Color(0.85f, 0.95f, 1f);
            case PowerUpType.Smoke: return new Color(0.8f, 0.82f, 0.88f);
            case PowerUpType.Clock: return new Color(0.4f, 0.75f, 1f);
            case PowerUpType.Riot: return new Color(1f, 0.4f, 0.35f);
            default: return new Color(1f, 0.8f, 0.25f);
        }
    }

    public static string GetName(PowerUpType type)
    {
        switch (type)
        {
            case PowerUpType.Magnet: return "ÍMÃ!";
            case PowerUpType.Shield: return "ESCUDO!";
            case PowerUpType.Disguise: return "DISFARCE!";
            case PowerUpType.IronBall: return "BOLA DE FERRO!";
            case PowerUpType.Cart: return "CARRINHO!";
            case PowerUpType.Smoke: return "FUMAÇA!";
            case PowerUpType.Clock: return "TEMPO PARADO!";
            case PowerUpType.Riot: return "MOTIM!";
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

    private static Sprite Build(string[] rows, float pixelsPerUnit)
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
        return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), pixelsPerUnit);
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
            case 'G': return new Color(0.4f, 0.41f, 0.48f);
            case 'L': return new Color(0.68f, 0.7f, 0.78f);
            case 'N': return new Color(0.2f, 0.2f, 0.36f);
            default: return Color.clear;
        }
    }
}
