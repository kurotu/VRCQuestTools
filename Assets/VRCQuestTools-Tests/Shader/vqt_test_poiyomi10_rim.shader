// Minimal test fixture: the rim properties of Poiyomi 10, which replaced _RimSharpness with _RimBlur.
Shader "Hidden/VRCQuestTools/Test/Poiyomi10Rim"
{
    Properties
    {
        _EnableRimLighting ("Enable", Float) = 0
        _RimStyle ("Style", Float) = 0
        _RimWidth ("Width", Range(0, 1)) = 0.8
        _RimBlur ("Blur", Range(0, 1)) = 0.65
        [HDR][Gamma]_RimColor ("Rim Color", Color) = (1, 1, 1, 1)
        _RimColorTex ("Color / Mask", 2D) = "white" { }
        _RimMaskOnlyMask ("Mask Only", Float) = 0
        _RimBorder ("Border", Range(0, 1)) = 0.5
        _RimFresnelPower ("Fresnel Power", Range(0.01, 50)) = 3.5
        _RimEnableLighting ("Enable Lighting", Range(0, 1)) = 1
        _RimBlendMode ("Blend Mode", Int) = 1
        _EnableRim2Lighting ("Enable", Float) = 0
        _Rim2Style ("Style", Float) = 0
        _Rim2Width ("Width", Range(0, 1)) = 0.8
        _Rim2Blur ("Blur", Range(0, 1)) = 0.65
        [HDR][Gamma]_Rim2Color ("Rim Color", Color) = (1, 1, 1, 1)
        _Rim2ColorTex ("Color / Mask", 2D) = "white" { }
        _Rim2MaskOnlyMask ("Mask Only", Float) = 0
        _Rim2Border ("Border", Range(0, 1)) = 0.5
        _Rim2FresnelPower ("Fresnel Power", Range(0.01, 50)) = 3.5
        _Rim2EnableLighting ("Enable Lighting", Range(0, 1)) = 1
        _Rim2BlendMode ("Blend Mode", Int) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 100

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                return 0;
            }

            ENDCG
        }
    }
}
