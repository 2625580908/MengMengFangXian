Shader "CuteDefense/Monument Court/Architectural Color"
{
    Properties
    {
        _TopColor ("Top face", Color) = (1,.88,.65,1)
        _WarmColor ("Warm face", Color) = (.87,.59,.46,1)
        _CoolColor ("Cool face", Color) = (.66,.43,.48,1)
        _BottomColor ("Underside", Color) = (.35,.34,.43,1)
        _Gradient ("Height tint strength", Range(0,1)) = .12
        _GradientColor ("Lower wall color", Color) = (.5,.47,.66,1)
        _GradientBase ("Height gradient base", Float) = 0
        _GradientHeight ("Height range in model units", Float) = 12
        _PlanarGradient ("Lagoon depth gradient", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ArchitecturalColor"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor, _WarmColor, _CoolColor, _BottomColor, _GradientColor;
                half _Gradient, _PlanarGradient;
                float _GradientHeight, _GradientBase;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION; half3 color:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS=TransformObjectToHClip(v.positionOS.xyz);
                float3 n=normalize(TransformObjectToWorldNormal(v.normalOS));
                half side=saturate(.5+dot(n,normalize(float3(-1,0,.4)))*.5);
                half3 c=lerp(_CoolColor.rgb,_WarmColor.rgb,side);
                c=lerp(c,_TopColor.rgb,saturate(n.y));
                c=lerp(c,_BottomColor.rgb,saturate(-n.y));
                half h=saturate((v.positionOS.y-_GradientBase)/max(.001,_GradientHeight));
                // Vertical walls fade toward the base; horizontal walking faces stay clear.
                o.color=lerp(c,_GradientColor.rgb,_Gradient*(1-h)*(1-abs(n.y)));
                o.color=lerp(o.color,lerp(_CoolColor.rgb,_TopColor.rgb,saturate(v.positionOS.z/43+.5)),_PlanarGradient);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return half4(i.color,1);
            }
            ENDHLSL
        }
    }
}
