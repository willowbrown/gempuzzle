// Simple lit surface with environment reflections (used for tiles, board and frame).
Shader "GemPuzzle/BoardLit"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _Emit ("Emission", Color) = (0, 0, 0, 1)
        _Cube ("Environment", Cube) = "" {}
        _Tint ("Reflection tint", Color) = (1, 1, 1, 1)
        _Refl ("Reflectivity", Range(0, 1)) = 0.3
        _Rough ("Roughness", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert
        samplerCUBE _Cube;
        fixed4 _Color, _Emit, _Tint;
        half _Refl, _Rough;
        struct Input { float3 worldPos; float3 worldNormal; };
        void surf (Input IN, inout SurfaceOutput o)
        {
            o.Albedo = _Color.rgb;
            float3 N = normalize(IN.worldNormal);
            float3 V = normalize(IN.worldPos - _WorldSpaceCameraPos);
            float3 R = reflect(V, N);
            half3 e = texCUBElod(_Cube, float4(R, _Rough * 6.0)).rgb;
            half fr = pow(1.0 - saturate(dot(-V, N)), 3.0);
            o.Emission = _Emit.rgb + e * _Tint.rgb * (_Refl + (1.0 - _Refl) * fr * 0.5);
        }
        ENDCG
    }
}
