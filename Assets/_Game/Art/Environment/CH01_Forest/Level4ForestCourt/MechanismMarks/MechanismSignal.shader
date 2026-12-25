Shader "CuteDefense/Level4/Mechanism Signal"
{
    Properties
    {
        _Rotary ("Rotary symbol", Float) = 0
        _Ink ("Contrast backing", Color) = (.025,.16,.18,1)
        [HDR] _Glow ("Signal glow", Color) = (.3,1.2,1.05,1)
        _Core ("Arrow core", Color) = (1,.98,.79,1)
        _PulseSpeed ("Breathing cycles per second", Range(.1,1)) = .45
        _PreviewTime ("Preview time override (-1 = live)", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "MechanismSignal"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Ink, _Glow, _Core;
                float _Rotary, _PulseSpeed, _PreviewTime;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS=TransformObjectToHClip(v.positionOS.xyz);
                o.uv=v.uv;
                return o;
            }
            float Segment(float2 p,float2 a,float2 b)
            {
                float2 d=b-a;
                return length(p-a-d*saturate(dot(p-a,d)/dot(d,d)));
            }
            float Cross(float2 a,float2 b) { return a.x*b.y-a.y*b.x; }
            float Triangle(float2 p,float2 a,float2 b,float2 c)
            {
                float d=min(Segment(p,a,b),min(Segment(p,b,c),Segment(p,c,a)));
                float3 signs=float3(Cross(b-a,p-a),Cross(c-b,p-b),Cross(a-c,p-c));
                bool inside=all(signs>=0)||all(signs<=0);
                return inside?-d:d;
            }
            half4 Frag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p=i.uv-.5;
                float r=length(p);
                float d;
                if(_Rotary>.5)
                {
                    // A 285 degree arc ending in a clear tangential arrowhead.
                    float a=atan2(p.y,p.x);
                    float arc=abs(r-.255)-.030;
                    float opening=(a>0 && a<1.309)?1:0;
                    float ends=min(length(p-float2(.255,0)),length(p-float2(.066,.2463)))-.030;
                    d=lerp(arc,ends,opening);
                    d=min(d,Triangle(p,float2(.305,.115),float2(.145,-.018),float2(.335,-.060)));
                }
                else
                {
                    d=Segment(p,float2(-.24,0),float2(.24,0))-.032;
                    d=min(d,Triangle(p,float2(-.355,0),float2(-.18,.115),float2(-.18,-.115)));
                    d=min(d,Triangle(p,float2(.355,0),float2(.18,-.115),float2(.18,.115)));
                }
                float aa=max(fwidth(d),.002);
                float core=1-smoothstep(-aa,aa,d);
                float time=_PreviewTime>=0?_PreviewTime:_Time.y;
                float pulse=.5+.5*sin(time*6.2831853*_PulseSpeed);
                float glow=exp(-max(d,0)*36)*(.24+.24*pulse);
                float backing=(1-smoothstep(.405,.465,r))*.76;
                float rim=(1-smoothstep(.006,.015,abs(r-.418)))*(.30+.12*pulse);
                float alpha=max(backing,max(core,max(glow*.55,rim)));
                half3 color=_Ink.rgb;
                color=lerp(color,_Glow.rgb,glow*.66);
                color=lerp(color,half3(.9,.72,.36),rim);
                color=lerp(color,_Core.rgb*(1+.14*pulse),core);
                return half4(color,alpha);
            }
            ENDHLSL
        }
    }
}
