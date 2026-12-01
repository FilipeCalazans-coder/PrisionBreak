// Tintura do uniforme, comum ao personagem em jogo e as imagens da loja.
#ifndef PLAYER_OUTFIT_COMMON
#define PLAYER_OUTFIT_COMMON

float3 OutfitHue(float h)
{
    return saturate(abs(frac(h + float3(0.0, 0.667, 0.333)) * 6.0 - 3.0) - 1.0);
}

float3 DyeOutfit(float3 source, float2 uv, float3 a, float3 b, float mode, float time)
{
    float high = max(source.r, max(source.g, source.b));
    float low = min(source.r, min(source.g, source.b));

    // Tecido = sem saturacao; a pele e bege e fica de fora
    float cloth = 1.0 - smoothstep(0.06, 0.15, high - low);
    float isLight = step(0.45, high);

    // Arco-iris
    if (mode > 1.5)
    {
        float h = time * 0.35 + uv.y * 2.0 + uv.x * 3.0;
        a = OutfitHue(h);
        b = OutfitHue(h + 0.12) * 0.45;
    }

    float3 lightTone = a * lerp(0.72, 1.0, saturate((high - 0.6) / 0.4));
    float3 darkTone = b * saturate(high / 0.28);
    float3 dyed = lerp(darkTone, lightTone, isLight);

    // Metalico: brilho que passa pela roupa
    if (mode > 0.5 && mode < 1.5)
    {
        float shine = saturate(1.0 - abs(frac(time * 0.5 - uv.x * 2.5 - uv.y) - 0.5) * 8.0);
        dyed += shine * 0.55 * isLight;
    }

    return lerp(source, dyed, cloth);
}

#endif
