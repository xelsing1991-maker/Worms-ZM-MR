Shader "RoomBattle/Tide"
{
    Properties
    {
        _Surface("Отражение",Vector)=(.055,.66,.79,1)
        _Wind("Ветер",Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Transparent-5" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            half4 _Surface;
            half _Wind;
            struct App { float4 vertex:POSITION; float2 uv:TEXCOORD0; float3 normal:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Out { float4 vertex:SV_POSITION; float4 data:TEXCOORD0; float fade:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Out vert(App v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Out o;
                UNITY_INITIALIZE_OUTPUT(Out,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex=UnityObjectToClipPos(v.vertex);
                float3 scaleX=mul((float3x3)unity_ObjectToWorld,float3(1,0,0));
                o.fade=v.uv.y;
                float up=abs(UnityObjectToWorldNormal(v.normal).y);
                float height=length(mul((float3x3)unity_ObjectToWorld,float3(0,1,0)));
                float depth=up>.5 ? v.uv.y : .92+(v.uv.y-.92)*height/.38;
                o.data=float4((v.uv.x-.5)*length(scaleX),depth,up,v.uv.x);
                return o;
            }
            half4 frag(Out i):SV_Target
            {
                float x=i.data.x, v=i.data.y, t=_Time.y;
                float a=sin(x*12.7+t*1.7), b=sin(x*21.3-t*2.15);
                float d=.92-v+(.021*a+.013*b)*(1+.39*abs(_Wind));
                float aa=max(.003,fwidth(d));
                float crest=1-smoothstep(.015,.021+aa,abs(d));
                float gleam=smoothstep(.24,.96,lerp(a,b,.5+_Wind*.43));
                float film=1-smoothstep(.005,.011+aa,abs(d-.102-.017*b));
                half3 col=lerp(half3(.035,.145,.32),_Surface.rgb,smoothstep(.07,.96,v));
                col+=half3(.12,.23,.22)*smoothstep(.62,.95,v+.032*b);
                col=lerp(col,half3(.75,1,1),saturate(crest+film*gleam));
                float rays=sin(x*17+.9*a+v*1.4+t*.61)+sin(x*9-v*2.7-t*.55);
                col+=half3(.01,.08,.105)*max(0,rays-.86)*smoothstep(0,.35,d)*(1-smoothstep(.38,1.65,d));
                col=lerp(col,half3(.026,.046,.128),smoothstep(.85,2.4,d));
                float alpha=smoothstep(.0,.26,i.fade)*smoothstep(-aa,aa,d)*.94;
                if(i.data.z>.5)
                {
                    float ripple=sin(v*34+x*4+1.6*t+.9*a);
                    float fleck=smoothstep(.85,1,ripple)*gleam;
                    col=lerp(_Surface.rgb*half3(.63,.55,.80),_Surface.rgb+half3(.245,.21,.11),v*.64+.17*a);
                    col=lerp(col,half3(.91,.99,1),fleck);
                    alpha=.56+.25*fleck;
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                col=GammaToLinearSpace(col);
                #endif
                return half4(col,alpha*smoothstep(0,.026,min(i.data.w,1-i.data.w)));
            }
            ENDCG
        }
    }
}
