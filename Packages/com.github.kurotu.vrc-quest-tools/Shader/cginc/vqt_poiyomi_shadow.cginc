// Shadow of the lighting type "Multilayer Math" of Poiyomi.
// The including shader must have the properties below. _ShadowColor is passed as an argument of the function.

float _ShadowBorder;
float _ShadowBlur;
float _Shadow2ndBorder;
float _Shadow2ndBlur;
float _Shadow3rdBorder;
float _Shadow3rdBlur;
float4 _ShadowBorderColor;
float _ShadowBorderRange;
float _LightingMulitlayerNonLinear; // The typo is Poiyomi's.

// Returns 0 in the shadow and 1 in the light.
float vqt_poiShadowRate(float light, float border, float blur, float borderRange)
{
    float borderMin = saturate(border - blur * 0.5 - borderRange);
    float borderMax = saturate(border + blur * 0.5);
    float rate = saturate((light - borderMin) / max(borderMax - borderMin, 0.0001));
    return _LightingMulitlayerNonLinear ? smoothstep(0, 1, rate) : rate;
}

// Returns the color to multiply the albedo by. Same composition as calculateShading() of Poiyomi: the 2nd and 3rd colors
// replace the previous one by their alpha, and the result is blended with the light at the 1st border.
// The alpha of the 1st color only enables it.
float3 vqt_poiMultilayerShadow(float light, float4 color1, float4 color2, float4 color3, float strength)
{
    float rate1 = vqt_poiShadowRate(light, _ShadowBorder, _ShadowBlur, 0);
    float rate2 = vqt_poiShadowRate(light, _Shadow2ndBorder, _Shadow2ndBlur, 0);
    float rate3 = vqt_poiShadowRate(light, _Shadow3rdBorder, _Shadow3rdBlur, 0);
    float borderRate = vqt_poiShadowRate(light, _ShadowBorder, _ShadowBlur, _ShadowBorderRange);

    float3 shadow = color1.a > 0 ? color1.rgb : float3(1, 1, 1);
    shadow = lerp(shadow, color2.rgb, color2.a * (1 - rate2));
    shadow = lerp(shadow, color3.rgb, color3.a * (1 - rate3));
    shadow = lerp(shadow, float3(1, 1, 1), borderRate * _ShadowBorderColor.rgb * _ShadowBorderColor.a);
    return lerp(float3(1, 1, 1), shadow, (1 - rate1) * strength);
}
