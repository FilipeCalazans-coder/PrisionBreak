using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Recortes das folhas de objetos em Resources/Props (origem e licencas em CREDITOS.txt).
/// Os sprites tem o pivo na base, para apoiar direto no chao.
/// </summary>
public static class PropArt
{
    private const float PixelsPerUnit = 16f; // como os sprites do projeto

    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
    private static Sprite[] woodBreak;
    private static Sprite[] rat;

    /// <summary>Recorte com as coordenadas da imagem (y contado de cima para baixo). Null se a folha nao existir.</summary>
    private static Sprite Get(string sheet, int x, int y, int width, int height)
    {
        string key = $"{sheet}:{x},{y},{width},{height}";
        if (cache.TryGetValue(key, out Sprite sprite) && sprite != null) return sprite;

        Texture2D texture = Resources.Load<Texture2D>("Props/" + sheet);
        if (texture == null) return null;

        Rect rect = new Rect(x, texture.height - y - height, width, height);
        sprite = Sprite.Create(texture, rect, new Vector2(0.5f, 0f), PixelsPerUnit, 0, SpriteMeshType.FullRect);
        sprite.name = key;
        cache[key] = sprite;
        return sprite;
    }

    private static Sprite[] Strip(ref Sprite[] frames, string sheet, int x, int y, int step, int width, int height, int count)
    {
        if (frames != null && frames[0] != null) return frames;

        frames = new Sprite[count];
        for (int i = 0; i < count; i++) frames[i] = Get(sheet, x + i * step, y, width, height);
        return frames;
    }

    // Obstaculos
    public static Sprite BigCrate => Get("warehouse", 256, 96, 32, 32);
    public static Sprite SmallCrate => Get("destructible", 26, 153, 17, 21);
    public static Sprite Bucket => Get("warehouse", 588, 11, 43, 53);
    public static Sprite FuelBarrel => Get("rough", 91, 71, 23, 34);
    public static Sprite HandTruck => Get("warehouse", 543, 12, 35, 52);
    public static Sprite Cardboard => Get("warehouse", 672, 96, 32, 32);

    // Madeira se partindo, 4 quadros (sem o ponto vermelho que marca o canto das celulas)
    public static Sprite[] WoodBreak => Strip(ref woodBreak, "destructible", 64 * 3, 64 * 3, 64, 62, 56, 4);
    public static Sprite[] Rat => Strip(ref rat, "rat-run", 0, 0, 64, 64, 48, 6);

    // Decoracao
    public static Sprite Scaffold => Get("warehouse", 64, 0, 64, 128);
    public static Sprite Forklift => Get("warehouse", 384, 0, 112, 64);
    public static Sprite PalletJack => Get("warehouse", 576, 64, 68, 64);
    public static Sprite Pallet => Get("warehouse", 288, 112, 64, 16);
    public static Sprite Toolbox => Get("warehouse", 288, 80, 32, 16);
    public static Sprite Canister => Get("warehouse", 517, 38, 21, 26);
    public static Sprite RustyBarrel => Get("warehouse", 420, 89, 25, 39);
    public static Sprite YellowBarrel => Get("warehouse", 388, 89, 25, 39);
    public static Sprite BoxTower => Get("warehouse", 672, 17, 32, 111);
    public static Sprite Cage => Get("rough", 104, 6, 48, 49);
    public static Sprite MetalBox => Get("rough", 160, 7, 41, 41);
}
