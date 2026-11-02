Shader "ThePit/Prototype Night Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (.012,.018,.045,1)
        _Horizon ("Horizon", Color) = (.10,.14,.23,1)
        _PlanetTex ("Native planet", 2D) = "white" {}
        _CloudTex ("Native cloud mask", 2D) = "black" {}
        _NativePlanet ("Use planet texture", Float) = 0
        _NativeClouds ("Use cloud texture", Float) = 0
        _MoonDirection ("Moon direction", Vector) = (0,1,0,0)
        _MoonRadius ("Moon angular radius", Float) = .14
        _MoonBrightness ("Moon brightness", Float) = 2.2
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct appdata { float4 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 position:SV_POSITION; float3 direction:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            sampler2D _PlanetTex, _CloudTex;
            float4 _Zenith, _Horizon, _MoonDirection;
            float _NativePlanet, _NativeClouds, _MoonRadius, _MoonBrightness;
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position=UnityObjectToClipPos(v.vertex); o.direction=v.vertex.xyz;
                return o;
            }
            half4 frag(v2f i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 ray=normalize(i.direction), moon=normalize(_MoonDirection.xyz);
                float3 sky=lerp(_Horizon.rgb,_Zenith.rgb,pow(saturate(ray.y),.45));
                float alignment=saturate(dot(ray,moon));
                sky+=float3(.055,.08,.17)*pow(alignment,36);
                // Stable sparse stars; clouds and planet are composited afterward.
                float3 p=ray*440, cell=floor(p), f=frac(p)-.5;
                float hash=frac(sin(dot(cell,float3(127.1,311.7,74.7)))*43758.5453);
                float star=step(.9987,hash)*pow(saturate(1-length(f)*2.8),3)*smoothstep(.1,.4,ray.y);
                sky+=star*float3(.4,.5,.7);
                float3 reference=abs(moon.y)>.98?float3(0,0,1):float3(0,1,0);
                float3 right=normalize(cross(reference,moon)), up=cross(moon,right);
                float2 disc=float2(dot(ray,right),dot(ray,up))/max(dot(ray,moon),.01)/tan(_MoonRadius);
                float radius=length(disc);
                float mask=(1-smoothstep(.985,1,radius))*step(0,dot(ray,moon));
                float2 uv=disc*.5+.5;
                float3 planet=tex2D(_PlanetTex,uv).rgb;
                // Fallback is only used while the native texture is loading.
                float bands=.8+.08*sin(disc.y*45+sin(disc.x*12)*2);
                planet=lerp(bands.xxx,planet,_NativePlanet);
                // Retain the native bands with a luminous, cool moon palette.
                float luminance=dot(planet,float3(.2126,.7152,.0722));
                float brightness=pow(saturate(luminance),.65);
                planet=brightness.xxx;
                float limb=sqrt(saturate(1-radius*radius));
                planet*=float3(.72,.82,1)*_MoonBrightness*lerp(.35,1,limb);
                sky=lerp(sky,planet,mask);
                float longitude=atan2(ray.z,ray.x)/6.2831853+.5;
                float2 cloudUV=float2(longitude*3+_Time.y*.0018,ray.y*1.6+.08*sin(longitude*19));
                float cloudA=tex2D(_CloudTex,frac(cloudUV)).r;
                float cloudB=tex2D(_CloudTex,frac(cloudUV*float2(1.7,.65)+float2(-_Time.y*.001, .37))).r;
                float clouds=smoothstep(.28,.85,cloudA*.7+cloudB*.3)*.48*_NativeClouds*smoothstep(.015,.18,ray.y);
                float3 cloudColor=lerp(float3(.035,.05,.09),float3(.16,.2,.31),pow(alignment,12));
                sky=lerp(sky,cloudColor,clouds);
                return half4(sky,1);
            }
            ENDCG
        }
    }
}
