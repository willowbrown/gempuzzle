// Faceted glass gem for the built-in render pipeline.
//  pass 1  back faces  : light bouncing around inside the stone (tinted twice = deep colour)
//  pass 2  front faces : fresnel reflection of the environment, refraction with dispersion ("fire"),
//                        and razor-sharp specular glints from two studio lights.
Shader "GemPuzzle/GemGlass"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.85, 0.1, 0.2, 1)
        _Cube ("Environment", Cube) = "" {}
        _IOR ("Index of refraction", Range(1.1, 2.6)) = 2.1
        _Disp ("Dispersion", Range(0, 0.2)) = 0.07
        _Bright ("Brightness", Range(0, 4)) = 1.3
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        Pass
        {
            Cull Front
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            samplerCUBE _Cube;
            fixed4 _Tint;
            float _Bright;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 wpos : TEXCOORD0; float3 wn : TEXCOORD1; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.wn = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 V = normalize(i.wpos - _WorldSpaceCameraPos);
                float3 N = normalize(i.wn);
                float3 R = reflect(V, N);
                float3 t = _Tint.rgb;
                float e = saturate(dot(texCUBE(_Cube, R).rgb, float3(.33,.33,.33)) * 1.2);
                float3 col = t * 0.82;
                return fixed4(col, 1);
            }
            ENDCG
        }

        Pass
        {
            Cull Back
            ZWrite Off
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            samplerCUBE _Cube;
            fixed4 _Tint;
            float _IOR, _Disp, _Bright;
            float4 _GemL0, _GemL1;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 wpos : TEXCOORD0; float3 wn : TEXCOORD1; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.wn = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            float3 Refr (float3 V, float3 N, float eta, float3 fallback)
            {
                float3 r = refract(V, N, 1.0 / eta);
                return dot(r, r) < 1e-4 ? fallback : r;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 V = normalize(i.wpos - _WorldSpaceCameraPos);
                float3 N = normalize(i.wn);
                float cosT = saturate(dot(-V, N));
                float F = 0.09 + 0.91 * pow(1.0 - cosT, 5.0);

                float3 R = reflect(V, N);
                float3 refl = texCUBE(_Cube, R).rgb;

                // refraction with per-channel dispersion
                float3 rr = Refr(V, N, _IOR - _Disp, R);
                float3 rg = Refr(V, N, _IOR,         R);
                float3 rb = Refr(V, N, _IOR + _Disp, R);
                float3 refr = float3(texCUBE(_Cube, rr).r, texCUBE(_Cube, rg).g, texCUBE(_Cube, rb).b);
                float lum = saturate(dot(refr, float3(.33,.33,.33)) * 1.3);
                refr = _Tint.rgb * lerp(0.92, 1.22, lum);

                // sharp glints: only the facet that mirrors a studio light flashes
                float g = pow(saturate(dot(R, normalize(_GemL0.xyz))), 260.0)
                        + 0.8 * pow(saturate(dot(R, normalize(_GemL1.xyz))), 160.0);

                float3 col = refl * 0.10 + refr * 0.95 + g * 2.0;
                float a = 0.95;
                return fixed4(col, a);
            }
            ENDCG
        }
    }
}
