Shader "RoomBattle/Cliff"
{
    Properties { _Rock("Rock",Vector)=(.48,.29,.2,1) _Turf("Turf",Vector)=(.58,.78,.28,1) }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct App { float4 vertex:POSITION; float3 normal:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Out { float4 vertex:SV_POSITION; float3 pos:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            float4 _Rock, _Turf;
            Out vert(App v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Out o;
                UNITY_INITIALIZE_OUTPUT(Out,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex=UnityObjectToClipPos(v.vertex);
                float3 w=mul(unity_ObjectToWorld,v.vertex).xyz;
                float3 n=UnityObjectToWorldNormal(v.normal);
                o.pos=float3(w.x+w.z,v.vertex.y+.5,.89+.18*dot(n,normalize(float3(-.6,.8,-.4))));
                return o;
            }
            half4 frag(Out i):SV_Target
            {
                float x=i.pos.x, y=i.pos.y;
                float n=sin(27*x)+.44*sin(61*x+2)+.32*sin(115*x);
                float seam=y+.07*n;
                float strip=frac(x*6.7+.12*y+.043*n);
                float facet=smoothstep(.15,.83,strip);
                half3 col=lerp(_Rock.rgb*half3(.45,.44,.67),_Rock.rgb*1.49,saturate(y));
                col*=.83+.28*facet+.16*smoothstep(.39,.46,seam);
                col=lerp(col,_Rock.rgb*.42,smoothstep(.58,.68,seam)*.88);
                col=lerp(col,_Turf.rgb*float3(.70,.65,.53),smoothstep(.73,.79,seam));
                col=lerp(col,_Turf.rgb*1.1,smoothstep(.89,.97,y));
                col*=i.pos.z;
                #ifndef UNITY_COLORSPACE_GAMMA
                col=GammaToLinearSpace(col);
                #endif
                return half4(col,1);
            }
            ENDCG
        }
    }
}
