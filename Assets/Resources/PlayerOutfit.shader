// Troca a cor do uniforme (pixels cinzas e brancos) e preserva pele, mascara e contorno.
// Versao para o personagem em jogo, no mesmo formato do Sprite-Unlit do URP (compativel com o SRP Batcher).
Shader "PrisonBreak/PlayerOutfit"
{
    Properties
    {
        _MainTex ("Sprite", 2D) = "white" {}
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        _ColorA ("Listra clara", Color) = (1,1,1,1)
        _ColorB ("Listra escura", Color) = (0.28,0.28,0.28,1)
        _Mode ("0 normal, 1 metalico, 2 arco-iris", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex OutfitVertex
            #pragma fragment OutfitFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"
            #include "PlayerOutfitCommon.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _ColorA;
                half4 _ColorB;
                float _Mode;
            CBUFFER_END

            Varyings OutfitVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 OutfitFragment(Varyings input) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                c.rgb = DyeOutfit(c.rgb, input.uv, _ColorA.rgb, _ColorB.rgb, _Mode, _Time.y);
                return c * input.color;
            }
            ENDHLSL
        }
    }
}
