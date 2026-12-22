Shader "MUD/SelectionBox/Rect"
{
    // Single-pass axis-aligned rect + outline. One 4-vertex quad, one draw call.
    // Fill and stroke are composited in the fragment shader (stroke over fill), then blended over the scene.
    Properties
    {
        _FillColor ("Fill Color", Color) = (0.2,0.7,1,0.12)
        _StrokeColor ("Stroke Color", Color) = (0.2,0.7,1,1)
        _FillEnabled ("Fill Enabled", Float) = 1
        _StrokeEnabled ("Stroke Enabled", Float) = 1
        _StrokeWidth ("Stroke Width (rect units)", Float) = 0.01
        _StrokeOffset ("Stroke Offset (0 touch, - overlap, + gap)", Float) = 0
        _CornerRadius ("Corner Radius (rect units)", Float) = 0
        _RectSize ("Rect Size", Vector) = (1,1,0,0)
        _DashParams ("Dash Params (length,gap,offset,enabled)", Vector) = (0.1,0.1,0,0)
        _DashScale ("Dash Scale", Float) = 1
        _DashShape ("Dash Shape (0 basic,1 rounded)", Float) = 0
        _LineMode ("Line Mode (0 solid,1 dashed,2 dotted,3 custom)", Float) = 0
        _Mode ("Mode 0=fill 1=stroke 2=both", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "Queue"="Transparent"
            "RenderType"="Transparent"
            "IgnoreProjector"="True"
        }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            Name "SelectionBoxRect"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.mud.modules.selectionbox.core/Runtime/Shaders/SelectionBoxOutline.cginc"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionHCS : SV_POSITION; float2 uv : TEXCOORD0; };

            CBUFFER_START(UnityPerMaterial)
                half4 _FillColor;
                half4 _StrokeColor;
                float _FillEnabled;
                float _StrokeEnabled;
                float _StrokeWidth;
                float _CornerRadius;
                float4 _RectSize;
                float4 _DashParams;
                float _DashScale;
                float _DashShape;
                float _LineMode;
                float _StrokeOffset;
                float _Mode;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            // signed distance / perimeter math lives in SelectionBoxOutline.cginc (shared by every backend)

            half4 frag(Varyings input) : SV_Target
            {
                float2 size = max(_RectSize.xy, float2(0.0001, 0.0001));
                float2 halfSize = size * 0.5;
                float2 p = (input.uv - 0.5) * size;
                float r = clamp(_CornerRadius, 0.0, min(halfSize.x, halfSize.y));
                float d = SelectionBoxSdRoundRect(p, halfSize, r);

                float aa = max(fwidth(d) * 1.5, 1e-5);
                float inside = 1.0 - smoothstep(-aa, aa, d);

                float strokeW = max(_StrokeWidth, 0.00001);
                // --- inside stroke ring [d in (-strokeW, 0)] ---
                float ringInner = smoothstep(-strokeW - aa, -strokeW + aa, d);
                float strokeMask = inside * ringInner;

                // --- fill: edge sits at the stroke inner edge plus _StrokeOffset (0 touch, - overlap, + gap) ---
                float fillEdge = _StrokeEnabled > 0.5 ? -(strokeW + _StrokeOffset) : 0.0;
                float fillMask = inside * (1.0 - smoothstep(fillEdge - aa, fillEdge + aa, d));

                // --- dashed / dotted (marching ants) along perimeter ---
                if (_DashParams.w > 0.5 && strokeMask > 0.001)
                {
                    float scale = max(_DashScale, 0.0001);
                    float dashLen = max(_DashParams.x * scale, 0.0001);
                    float gapLen = max(_DashParams.y * scale, 0.0001);
                    float cycle = dashLen + gapLen;

                    float phase = _DashParams.z;
                    float per = SelectionBoxPerimeterPos(p, halfSize, r);
                    float u = per - phase;
                    if (_LineMode > 1.5 && _LineMode < 2.5)
                    {
                        float period = dashLen + gapLen;
                        float x = u - round(u / period) * period;
                        float dc = d + strokeW * 0.5;
                        float dotDist = sqrt(x * x + dc * dc);
                        float aaD = max(fwidth(dotDist), 1e-5);
                        float radius = strokeW * 0.5;
                        strokeMask *= 1.0 - smoothstep(radius - aaD, radius + aaD, dotDist);
                    }
                    else
                    {
                        float tt = u - floor(u / cycle) * cycle;
                        float aaS = max(fwidth(u), 1e-5);
                        float dashMask = smoothstep(-aaS, aaS, tt) * smoothstep(-aaS, aaS, dashLen - tt);
                        if (_DashShape > 0.5)
                        {
                            // Capsule SDF: exact round caps at both dash ends, wrap-safe and antialiased.
                            float y = d + strokeW * 0.5;
                            float x = 0.0;
                            if (tt > dashLen)
                            {
                                float pastEnd = tt - dashLen;
                                float toStart = cycle - tt;
                                x = pastEnd <= toStart ? pastEnd : -toStart;
                            }
                            float capDist = sqrt(x * x + y * y);
                            float aaC = max(fwidth(capDist), 1e-5);
                            dashMask = max(dashMask, 1.0 - smoothstep(strokeW * 0.5 - aaC, strokeW * 0.5 + aaC, capDist));
                        }
                        strokeMask *= dashMask;
                    }
                }

                // --- composite: stroke over fill, output straight alpha ---
                float aFill = _FillColor.a * fillMask * (_FillEnabled > 0.5 ? 1.0 : 0.0);
                float aStroke = _StrokeColor.a * strokeMask * (_StrokeEnabled > 0.5 ? 1.0 : 0.0);

                if (_Mode < 0.5) { aStroke = 0.0; }              // fill only
                else if (_Mode < 1.5) { aFill = 0.0; }           // stroke only

                float a = aFill + aStroke - aFill * aStroke;
                float3 rgb = (_FillColor.rgb * aFill * (1.0 - aStroke) + _StrokeColor.rgb * aStroke) / max(a, 1e-5);

                half4 col = half4(rgb, a);
                clip(col.a - 0.001);
                return col;
            }
            ENDHLSL
        }
    }

    // Minimal Built-in Render Pipeline fallback: fill + stroke only (no dashes, offset or rounded corners).
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Packages/com.mud.modules.selectionbox.core/Runtime/Shaders/SelectionBoxOutline.cginc"

            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };

            half4 _FillColor; half4 _StrokeColor; float _FillEnabled; float _StrokeEnabled;
            float _StrokeWidth; float _CornerRadius; float4 _RectSize; float4 _DashParams;
            float _Mode;

            v2f vert(appdata v){ v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv; return o; }

            fixed4 frag(v2f i):SV_Target
            {
                float2 size=max(_RectSize.xy,float2(0.0001,0.0001)); float2 h=size*0.5; float2 p=(i.uv-0.5)*size;
                float r=clamp(_CornerRadius,0,min(h.x,h.y)); float d=SelectionBoxSdRoundRect(p,h,r);
                float aa=max(fwidth(d)*1.5,1e-5); float inside=1-smoothstep(-aa,aa,d);
                float fillMask=inside; float strokeW=max(_StrokeWidth,0.00001);
                float strokeMask=inside*smoothstep(-strokeW-aa,-strokeW+aa,d);
                float aFill=_FillColor.a*fillMask*(_FillEnabled>0.5?1:0); float aStroke=_StrokeColor.a*strokeMask*(_StrokeEnabled>0.5?1:0);
                if(_Mode<0.5)aStroke=0; else if(_Mode<1.5)aFill=0;
                float a=aFill+aStroke-aFill*aStroke;
                float3 rgb=(_FillColor.rgb*aFill*(1-aStroke)+_StrokeColor.rgb*aStroke)/max(a,1e-5);
                if(a<=0.001)discard; return fixed4(rgb,a);
            }
            ENDCG
        }
    }
}



