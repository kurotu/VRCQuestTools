Shader "Hidden/VRCQuestTools/Tests/GammaPropertyProbe"
{
    // Outputs a [Gamma] float in R and a plain float in G, to observe how Unity uploads [Gamma] properties.
    Properties
    {
        [Gamma] _GammaValue ("Gamma Value", Range(0, 1)) = 0.5
        _PlainValue ("Plain Value", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _GammaValue;
            float _PlainValue;

            float4 frag (v2f_img i) : SV_Target
            {
                return float4(_GammaValue, _PlainValue, 0, 1);
            }
            ENDCG
        }
    }
}
