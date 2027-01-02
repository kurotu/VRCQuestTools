Shader "Hidden/VRCQuestTools/lilToon/Occlusion"
{
    // Generates an occlusion map from lilToon's shadow parameters, in the texture space of the main texture UV.
    // lilToon's AO map (_ShadowBorderMask) moves shadow borders instead of darkening the color, so the brightness of the
    // resulting shadow is baked to G. R and B are the products to fit the strength of the original AO map, whose average is
    // taken afterwards: R = (1 - AO map) * (1 - occlusion), B = (1 - AO map)^2. The AO map is its original G channel.
    Properties
    {
        _ShadowStrength ("Strength", Range(0, 1)) = 1
        _ShadowBorderMask ("AO Map", 2D) = "white" {}
        _ShadowAOShift ("1st Scale|1st Offset|2nd Scale|2nd Offset", Vector) = (1,0,1,0)
        _ShadowAOShift2 ("3rd Scale|3rd Offset", Vector) = (1,0,1,0)
        _ShadowPostAO ("Ignore Border Properties", Int) = 0
        _ShadowColor ("Shadow Color", Color) = (0.82,0.76,0.85,1.0)
        _ShadowBorder ("Border", Range(0, 1)) = 0.5
        _ShadowBlur ("Blur", Range(0, 1)) = 0.1
        _Shadow2ndColor ("2nd Color", Color) = (0.68,0.66,0.79,1)
        _Shadow2ndBorder ("Border", Range(0, 1)) = 0.15
        _Shadow2ndBlur ("Blur", Range(0, 1)) = 0.1
        _Shadow3rdColor ("3rd Color", Color) = (0,0,0,0)
        _Shadow3rdBorder ("Border", Range(0, 1)) = 0.25
        _Shadow3rdBlur ("Blur", Range(0, 1)) = 0.1
        _ShadowBorderColor ("Border Color", Color) = (1,0.1,0,1)
        _ShadowBorderRange ("Border Range", Range(0, 1)) = 0.08
        _ShadowMainStrength ("Contrast", Range(0, 1)) = 0
        _VQT_AlbedoTex ("Albedo", 2D) = "white" {}
        _VQT_IncludeShadowTint ("Include Shadow Tint", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"

            #define LIGHT_SAMPLES 32

            float _ShadowStrength;
            sampler2D _ShadowBorderMask;
            float4 _ShadowAOShift;
            float4 _ShadowAOShift2;
            float _ShadowPostAO;
            float4 _ShadowColor;
            float _ShadowBorder;
            float _ShadowBlur;
            float4 _Shadow2ndColor;
            float _Shadow2ndBorder;
            float _Shadow2ndBlur;
            float4 _Shadow3rdColor;
            float _Shadow3rdBorder;
            float _Shadow3rdBlur;
            float4 _ShadowBorderColor;
            float _ShadowBorderRange;
            float _ShadowMainStrength;
            sampler2D _VQT_AlbedoTex;
            float _VQT_IncludeShadowTint;

            // Same as lilTooningNoSaturateScale of lilToon without anti-aliasing.
            float toon(float value, float border, float blur, float borderRange)
            {
                float borderMin = saturate(border - blur * 0.5 - borderRange);
                float borderMax = saturate(border + blur * 0.5);
                return (value - borderMin) / max(borderMax - borderMin, 0.0001);
            }

            // Brightness of the shaded color relative to the lit color. light is the half Lambert value.
            // _ShadowMainStrength multiplies the shadow color by the albedo. tint is the albedo to include it in the brightness,
            // or 0 to leave it to the target shader, such as _ShadowAlbedo of Toon Standard.
            float shade(float light, float3 ao, float3 tint, float3 luminance)
            {
                float4 lns = _ShadowPostAO ? light : (light * ao).rgbr;
                lns.x = toon(lns.x, _ShadowBorder, _ShadowBlur, 0);
                lns.y = toon(lns.y, _Shadow2ndBorder, _Shadow2ndBlur, 0);
                lns.z = toon(lns.z, _Shadow3rdBorder, _Shadow3rdBlur, 0);
                lns.w = toon(lns.w, _ShadowBorder, _ShadowBlur, _ShadowBorderRange);
                lns = saturate(_ShadowPostAO ? lns * ao.rgbr : lns);
                lns.x = lerp(1, lns.x, _ShadowStrength);

                float3 shadow = _ShadowColor.rgb;
                shadow = lerp(shadow, _Shadow2ndColor.rgb, _Shadow2ndColor.a * (1 - lns.y));
                shadow = lerp(shadow, _Shadow3rdColor.rgb, _Shadow3rdColor.a * (1 - lns.z));
                shadow = saturate(shadow * lerp(1, tint, _ShadowMainStrength));
                shadow = lerp(shadow, 1, lns.w * _ShadowBorderColor.rgb);

                return dot(lerp(shadow, 1, lns.x), luminance);
            }

            float4 frag(v2f_img i) : SV_Target
            {
                // Mipmaps would blend pixels before the shadow is calculated.
                float3 mask = tex2Dlod(_ShadowBorderMask, float4(i.uv, 0, 0)).rgb;
                float3 ao = saturate(mask * float3(_ShadowAOShift.xz, _ShadowAOShift2.x) + float3(_ShadowAOShift.yw, _ShadowAOShift2.y));

                float3 tint = 0;
                float3 luminance = float3(0.2126, 0.7152, 0.0722);
                if (_VQT_IncludeShadowTint)
                {
                    // The target multiplies the albedo by the occlusion, so weight the brightness by the albedo.
                    // Black is the same with any occlusion, but must not divide by zero.
                    tint = tex2Dlod(_VQT_AlbedoTex, float4(i.uv, 0, 0)).rgb;
                    luminance *= max(tint, 0.001);
                    luminance /= dot(luminance, 1);
                }

                // Toon Standard multiplies the shadow ramp by the occlusion, while the effect of lilToon's AO map depends on the
                // light direction. Fit the occlusion by least squares over the directions in which the surface faces the light.
                float numerator = 0;
                float denominator = 0;
                for (int k = 0; k < LIGHT_SAMPLES; k++)
                {
                    float light = lerp(0.5, 1, (k + 0.5) / LIGHT_SAMPLES);
                    float ramp = shade(light, 1, tint, luminance);
                    numerator += shade(light, ao, tint, luminance) * ramp;
                    denominator += ramp * ramp;
                }

                // The ramp can be black everywhere. There is nothing to darken then.
                float occlusion = denominator > 0 ? saturate(numerator / denominator) : 1;
                float dark = 1 - mask.g;
                return float4(dark * (1 - occlusion), occlusion, dark * dark, 1);
            }
            ENDCG
        }
    }
}
