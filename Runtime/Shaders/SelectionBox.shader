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
        _DashAnimated ("Dash Animated", Float) = 0
        _DashSpeed ("Dash Speed", Float) = 24
        _DashDirection ("Dash Direction", Float) = 1
        _DashTimeSource ("Dash Time Source (0 scaled,1 unscaled,2 manual)", Float) = 1
        _DashShape ("Dash Shape (0 basic,1 rounded)", Float) = 0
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
                float _DashAnimated;
                float _DashSpeed;
                float _DashDirection;
                float _DashTimeSource;
                float _DashShape;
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

            // signed distance to a rounded rect centered at origin
            float sdRoundRect(float2 p, float2 halfSize, float r)
            {
                float2 q = abs(p) - halfSize + r;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            // continuous perimeter coordinate, traversal: top -> right -> bottom(reversed) -> left
            float perimeterPos(float2 p, float2 halfSize)
            {
                float w = halfSize.x * 2.0;
                float h = halfSize.y * 2.0;
                float2 local = p + halfSize;
                float dl = local.x;
                float dr = w - local.x;
                float db = local.y;
                float dt = h - local.y;
                float m = min(min(dl, dr), min(db, dt));
                const float eps = 1e-4;

                bool onTop = (m >= dt - eps);
                bool onRight = (m >= dr - eps);
                bool onBottom = (m >= db - eps);

                if (onTop) return local.x;                                  // 0..w
                if (onRight) return w + (h - local.y);                      // w..w+h
                if (onBottom) return w + h + (w - local.x);                 // w+h..w+h+w
                return w + h + w + local.y;                                 // w+h+w..total
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 size = max(_RectSize.xy, float2(0.0001, 0.0001));
                float2 halfSize = size * 0.5;
                float2 p = (input.uv - 0.5) * size;
                float r = clamp(_CornerRadius, 0.0, min(halfSize.x, halfSize.y));
                float d = sdRoundRect(p, halfSize, r);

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
                    if (_DashAnimated > 0.5)
                    {
                        float t;
                        if (_DashTimeSource < 0.5) t = _Time.y;
                        else if (_DashTimeSource < 1.5) t = _Time.y;
                        else t = 0.0;
                        phase += t * _DashSpeed * _DashDirection;
                    }

                    float per = perimeterPos(p, halfSize);
                    float tt = fmod(per + phase + cycle * 1000.0, cycle);
                    float dashMask = step(tt, dashLen);
                    if (_DashShape > 0.5)
                    {
                        float q = saturate(-d / strokeW);
                        float k = 2.0 * q - 1.0;
                        float ext = strokeW * 0.5 * sqrt(saturate(1.0 - k * k));
                        dashMask = max(step(tt, dashLen + ext), step(cycle - tt, ext));
                    }
                    strokeMask *= dashMask;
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

    // Minimal Built-in Render Pipeline fallback (same math).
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

            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };

            half4 _FillColor; half4 _StrokeColor; float _FillEnabled; float _StrokeEnabled;
            float _StrokeWidth; float _CornerRadius; float4 _RectSize; float4 _DashParams;
            float _DashScale; float _DashAnimated; float _DashSpeed; float _DashDirection; float _DashTimeSource; float _Mode;

            v2f vert(appdata v){ v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv; return o; }

            float sdRoundRect(float2 p, float2 h, float r){ float2 q=abs(p)-h+r; return length(max(q,0))+min(max(q.x,q.y),0)-r; }

            fixed4 frag(v2f i):SV_Target
            {
                float2 size=max(_RectSize.xy,float2(0.0001,0.0001)); float2 h=size*0.5; float2 p=(i.uv-0.5)*size;
                float r=clamp(_CornerRadius,0,min(h.x,h.y)); float d=sdRoundRect(p,h,r);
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



