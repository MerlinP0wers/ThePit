Shader "ThePit/Chasm Mist"
{
    Properties { _BaseColor ("Mist colour",Color)=(.07,.10,.16,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct appdata { float4 vertex:POSITION;float4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f {float4 position:SV_POSITION;float3 world:TEXCOORD0;float4 color:COLOR;UNITY_VERTEX_OUTPUT_STEREO};
            float4 _BaseColor;
            v2f vert(appdata v)
            {
                v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position=UnityObjectToClipPos(v.vertex);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.color=v.color;return o;
            }
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float noise(float2 p)
            {
                float2 a=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);
            }
            half4 frag(v2f i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float edge=smoothstep(18,25,abs(i.world.z))*(1-smoothstep(145,180,abs(i.world.z)))*(1-smoothstep(145,180,abs(i.world.x)));
                float central=1-smoothstep(10,38,abs(i.world.x));
                float n=noise(i.world.xz*.055+float2(_Time.y*.012,_Time.y*.004));
                float wisps=.65+.35*noise(i.world.xz*.14+float2(-_Time.y*.008,.7));
                float alpha=i.color.a*edge*lerp(.35,1,central)*lerp(.65,1,n)*wisps;
                return half4(_BaseColor.rgb,alpha);
            }
            ENDHLSL
        }
    }
}
