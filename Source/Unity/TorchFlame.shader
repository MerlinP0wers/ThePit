Shader "ThePit/Torch Flame"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct Attributes
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                float phase : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Varyings, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 origin = mul(unity_ObjectToWorld, float4(0,0,0,1)).xyz;
                float phase = dot(origin, float3(1.9,2.7,1.1)) + _Time.y * 8.0;
                float rise = v.uv.y;
                float3 p = v.vertex.xyz;
                p.xz *= 1.0 + 0.17*sin(phase*1.43 + rise*9.0);
                p.x += rise*rise*0.055*sin(phase + rise*4.0);
                p.z += rise*rise*0.037*cos(phase*1.26 + rise*5.0);
                p.y *= 1.0 + 0.12*sin(phase*1.1);
                o.clip = UnityObjectToClipPos(float4(p,1));
                o.uv = v.uv;
                o.phase = phase;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float height = saturate(i.uv.y + 0.12*sin(i.uv.x*18.85 + i.phase - i.uv.y*11.0));
                float3 hot = float3(4.0,2.1,0.42);
                float3 orange = float3(2.8,0.42,0.04);
                float3 red = float3(1.5,0.078,0.008);
                float3 color = lerp(hot,orange,smoothstep(0.22,0.65,height));
                color = lerp(color,red,smoothstep(0.56,1.0,height));
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
