// Converts a normal map to plain RGB (x, y, z) in the same way as Unity reads it in the current build target.
// Where x is stored depends on the texture format and on how the texture was made, e.g. (1, y, 1, x), (x, y, 0, 1) or (x, y, z, 1).
Shader "Hidden/VRCQuestTools/UnpackNormal"
{
    Properties
    {
        [Normal] _MainTex ("Normal Map", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 100

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag

            #include "UnityCG.cginc"

            sampler2D _MainTex;

            float4 frag (v2f_img i) : SV_Target
            {
                float3 normal = UnpackNormal(tex2D(_MainTex, i.uv));
                return float4(normal * 0.5 + 0.5, 1);
            }
            ENDCG
        }
    }
}
