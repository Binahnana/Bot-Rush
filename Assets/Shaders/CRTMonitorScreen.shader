Shader "Phosphor94/CRTMonitorScreen"
{
    Properties
    {
        [PerRendererData] _MainTex ("Screen Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        _Curvature ("Barrel Curvature", Range(0, 0.25)) = 0.055
        _CornerRadius ("Tube Corner Radius", Range(0.01, 0.15)) = 0.040
        _ScanlineStrength ("Scanline Strength", Range(0, 0.6)) = 0.24
        _ScanlineCount ("Scanline Count", Float) = 216.0
        _PhosphorMask ("Phosphor Grille", Range(0, 0.3)) = 0.07
        _GlowStrength ("Phosphor Halation", Range(0, 0.8)) = 0.28
        _VignetteStrength ("Vignette", Range(0, 0.8)) = 0.24
        _GlassGlare ("Glass Glare", Range(0, 0.25)) = 0.028
        _GlitchIntensity ("Glitch Intensity", Range(0, 1)) = 0.0
        _RedFlash ("Red Flash", Range(0, 1)) = 0.0
        _BootExpand ("Boot Expand", Range(0, 1)) = 1.0
        _Degauss ("Degauss Wave", Range(0, 1)) = 0.0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "CRTMonitorScreenPass"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;

            float _Curvature;
            float _CornerRadius;
            float _ScanlineStrength;
            float _ScanlineCount;
            float _PhosphorMask;
            float _GlowStrength;
            float _VignetteStrength;
            float _GlassGlare;
            float _GlitchIntensity;
            float _RedFlash;
            float _BootExpand;
            float _Degauss;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = v.texcoord;
                OUT.color = v.color * _Color;
                return OUT;
            }

            float hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            float2 BarrelDistort(float2 uv, float k)
            {
                float2 c = uv * 2.0 - 1.0;
                float r2 = dot(c, c);
                c *= 1.0 + k * r2 * 0.72 + (k * k) * r2 * r2 * 0.12;
                return c * 0.5 + 0.5;
            }

            float RoundedBoxSDF(float2 p, float2 b, float r)
            {
                float2 q = abs(p) - b + r;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 rawUv = IN.texcoord;

                // Subtle CRT barrel curvature
                float2 uv = BarrelDistort(rawUv, _Curvature);

                // Smooth rounded glass tube mask (fills curved bezel cavity dark instead of transparent)
                float3 cavityCol = float3(0.030, 0.029, 0.025);
                float clipAlpha = IN.color.a * UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                float2 centered = uv - 0.5;
                float dist = RoundedBoxSDF(centered, float2(0.5, 0.5), _CornerRadius);
                float edgeMask = 1.0 - smoothstep(-0.008, 0.006, dist);
                if (edgeMask <= 0.001)
                {
                    return fixed4(cavityCol, clipAlpha);
                }

                // Degauss wave ripple
                if (_Degauss > 0.001)
                {
                    float wave = sin(uv.y * 28.0 + _Time.y * 22.0) * _Degauss * 0.025;
                    float radial = sin(length(uv - 0.5) * 20.0 - _Time.y * 18.0) * _Degauss * 0.015;
                    uv.x += wave;
                    uv += (uv - 0.5) * radial;
                }

                // CRT boot horizontal line expand animation
                float boot = saturate(_BootExpand);
                float bootGlowLine = 0.0;
                if (boot < 0.999)
                {
                    float hScale = max(0.015, pow(boot, 1.8));
                    float wScale = saturate(boot * 4.5);
                    float yRel = (uv.y - 0.5) / hScale;
                    float xRel = (uv.x - 0.5) / max(0.01, wScale);
                    float insideBoot = step(abs(yRel), 0.5) * step(abs(xRel), 0.5);
                    uv = float2(xRel + 0.5, yRel + 0.5);
                    float lineDist = abs(rawUv.y - 0.5);
                    bootGlowLine = exp(-lineDist * 90.0 * max(0.25, boot)) * (1.0 - boot) * 2.2;
                    if (insideBoot < 0.5)
                    {
                        float3 bootBg = float3(0.012, 0.032, 0.012) + float3(0.32, 1.0, 0.30) * bootGlowLine;
                        return fixed4(lerp(cavityCol, bootBg, edgeMask), clipAlpha);
                    }
                }

                // Scanline glitch tear (SEGFAULT)
                float2 sampleUv = uv;
                float splitOffset = 0.0;
                if (_GlitchIntensity > 0.001)
                {
                    float band = floor(uv.y * 38.0);
                    float tick = floor(_Time.y * 42.0);
                    float rnd = hash11(band * 17.3 + tick * 91.7);
                    float tearMask = step(0.62 - _GlitchIntensity * 0.35, rnd);
                    float shift = (hash11(band * 3.1 + tick * 11.9) - 0.5) * 0.14 * _GlitchIntensity;
                    sampleUv.x += shift * tearMask;
                    splitOffset = _GlitchIntensity * 0.0085 * (0.6 + rnd);
                }

                float2 clampedUv = clamp(sampleUv, float2(0.001, 0.001), float2(0.999, 0.999));

                float3 baseCol;
                if (splitOffset > 0.0001)
                {
                    // Warm amber/crimson/green phosphor tear split (no cyan)
                    float r = tex2D(_MainTex, clamp(clampedUv + float2(splitOffset, 0), 0.0, 1.0)).r;
                    float g = tex2D(_MainTex, clampedUv).g;
                    float b = tex2D(_MainTex, clamp(clampedUv - float2(splitOffset * 0.6, 0), 0.0, 1.0)).b;
                    baseCol = float3(r, g, b) + _TextureSampleAdd.rgb;
                }
                else
                {
                    baseCol = tex2D(_MainTex, clampedUv).rgb + _TextureSampleAdd.rgb;
                }

                // 5-tap phosphor halation glow
                float2 texel = (_MainTex_TexelSize.x <= 0.0 || _MainTex_TexelSize.y <= 0.0) ? float2(1.0 / 768.0, 1.0 / 432.0) : _MainTex_TexelSize.xy;
                float2 glowStep = texel * 1.65;
                float3 bloom = tex2D(_MainTex, clamp(clampedUv + float2( glowStep.x, 0), 0.0, 1.0)).rgb;
                bloom       += tex2D(_MainTex, clamp(clampedUv + float2(-glowStep.x, 0), 0.0, 1.0)).rgb;
                bloom       += tex2D(_MainTex, clamp(clampedUv + float2(0,  glowStep.y), 0.0, 1.0)).rgb;
                bloom       += tex2D(_MainTex, clamp(clampedUv + float2(0, -glowStep.y), 0.0, 1.0)).rgb;
                bloom *= 0.25;

                // Emphasize bright phosphor green, amber, and crimson pixels
                float lum = dot(bloom, float3(0.30, 0.59, 0.11));
                float3 col = baseCol + bloom * smoothstep(0.08, 0.85, lum) * _GlowStrength * 1.35;

                // 216-row sinusoidal scanlines (exact half of 432p RT)
                float scan = sin(uv.y * _ScanlineCount * 6.2831853);
                float scanFactor = 1.0 - _ScanlineStrength * (0.5 - 0.5 * scan);
                col *= scanFactor;

                // Subtle vertical phosphor aperture grille (warm phosphor tint, zero cyan)
                float grille = sin(uv.x * 768.0 * 3.14159265);
                float grilleMask = 1.0 - _PhosphorMask * (0.5 + 0.5 * grille);
                col *= grilleMask;

                // Slow descending CRT refresh bar
                float sweepPos = frac(_Time.y * 0.11);
                float sweepDist = abs(uv.y - sweepPos);
                sweepDist = min(sweepDist, 1.0 - sweepDist);
                float sweepBand = exp(-sweepDist * 26.0) * 0.055;
                col += float3(0.08, 0.26, 0.06) * sweepBand;

                // Subtle curved glass glare tightly confined to upper-left corner
                float2 glarePos = (uv - float2(0.18, 0.84)) * float2(1.25, 1.85);
                float glare = exp(-dot(glarePos, glarePos) * 11.0) * _GlassGlare;
                col += float3(0.75, 0.88, 0.68) * glare;

                // Boot expand flash line
                if (bootGlowLine > 0.001)
                {
                    col += float3(0.35, 1.0, 0.30) * bootGlowLine;
                }

                // Red flash on SEGFAULT death
                if (_RedFlash > 0.001)
                {
                    float3 crimson = float3(1.0, 0.22, 0.22);
                    col = lerp(col, crimson * (0.55 + lum * 0.65), saturate(_RedFlash * 0.72));
                }

                // Corner vignette
                float2 vUv = uv * (1.0 - uv);
                float vig = clamp(pow(vUv.x * vUv.y * 16.0, 0.32), 0.0, 1.0);
                col *= lerp(1.0 - _VignetteStrength, 1.0, vig);

                // Inner dark glass bezel feather + top/left recessed overhang shadow from 3D plastic frame!
                float innerShade = smoothstep(0.0, -0.022, dist);
                col *= lerp(0.55, 1.0, innerShade);

                float topOverhang = smoothstep(0.915, 1.0, uv.y);
                float leftOverhang = smoothstep(0.065, 0.0, uv.x);
                col *= (1.0 - max(topOverhang * 0.42, leftOverhang * 0.26));

                // Deep P1/P39 phosphor tube black-green floor lift
                col = max(col, float3(0.004, 0.012, 0.004));
                col *= IN.color.rgb;
                col = lerp(cavityCol, col, edgeMask);

                return fixed4(col, clipAlpha);
            }
            ENDHLSL
        }
    }
}
