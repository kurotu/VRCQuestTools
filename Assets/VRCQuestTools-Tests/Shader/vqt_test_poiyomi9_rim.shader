// Minimal test fixture: the rim properties of Poiyomi 9, which has _RimSharpness (and _RimBlur for the lilToon style).
Shader "Hidden/VRCQuestTools/Test/Poiyomi9Rim"
{
    Properties
    {
        _EnableRimLighting ("Enable", Float) = 0
        _RimStyle ("Style", Float) = 0
        _RimWidth ("Width", Range(0, 1)) = 0.8
        _RimBlur ("Blur", Range(0, 1)) = 0.65
        _RimSharpness ("Sharpness", Range(0, 1)) = 0.25
        _EnableRim2Lighting ("Enable", Float) = 0
        _Rim2Style ("Style", Float) = 0
        _Rim2Width ("Width", Range(0, 1)) = 0.8
        _Rim2Blur ("Blur", Range(0, 1)) = 0.65
        _Rim2Sharpness ("Sharpness", Range(0, 1)) = 0.25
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
