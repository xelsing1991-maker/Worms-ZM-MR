Shader "RoomBattle/CrewBadge"
{
    Properties
    {
        _Team ("Team", Vector) = (0.25,0.65,1,1)
        _Fraction ("Health", Range(0,1)) = 1
        _Active ("Active", Float) = 0
        _Before ("Before", Float) = 1
        _Ward ("Shield", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct Vertex { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            float4 _Team;
            float _Fraction, _Active, _Before, _Ward;
            Output vert(Vertex v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Output,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }
            float roundedRect(float2 p, float2 size, float radius)
            {
                float2 q = abs(p)-size+radius;
                return length(max(q,0))+min(max(q.x,q.y),0)-radius;
            }
            half4 frag(Output i) : SV_Target
            {
                float2 p = (i.uv-.5)*float2(200,72);
                float aa = max(.5, fwidth(p.x)*.65);
                float body = roundedRect(p-float2(0,5),float2(67,29),18);
                float tip = max(abs(p.x)*1.12-p.y-35,p.y+18);
                float shape = min(body,lerp(150,tip,_Active));
                half3 gold = half3(1,.82,.32);
                half3 team = lerp(_Team.rgb,half3(1,1,1),.13);
                half3 rim = lerp(team,gold,_Active);
                half3 ink = lerp(half3(.032,.06,.12),.34*team+half3(.02,.05,.11),i.uv.y);
                ink+=.08*smoothstep(.72,.97,i.uv.y);
                half3 col = lerp(ink,rim,smoothstep(-4.1-aa,-4.1+aa,body));
                if (_Active>.5 && p.y<-19) col=gold;
                float track = roundedRect(p+float2(0,14.4),float2(55,5.1),4);
                float tick = abs(frac((p.x+56)/28)-.5);
                float lit = 1-smoothstep(-aa,aa,p.x+56-112*_Fraction);
                half3 fill = _Fraction<=.25 ? half3(1,.39,.2) : team;
                float loss = 1-smoothstep(-aa,aa,p.x+56-112*_Before);
                half3 bar = lerp(lerp(half3(.18,.22,.35),half3(1,.68,.18),loss),fill,lit);
                bar *= 1-.42*smoothstep(.39,.5,tick);
                col = lerp(col,bar,1-smoothstep(-aa,aa,track));
                if (_Ward>0)
                {
                    float shield=roundedRect(p-float2(0,26),float2(48,3.8),3.7);
                    float remaining=1-smoothstep(-aa,aa,p.x+48-96*_Ward);
                    col=lerp(col,half3(.24,.98,1),remaining*(1-smoothstep(-aa,aa,shield)));
                }
                if (_Active>.5)
                {
                    float d = abs(p.x)-77-2.5*sin(_Time.y*4.6);
                    float v = abs(p.y-4);
                    float arrow = max(abs(d-v*.69)-4.5,v-14.5);
                    float border = arrow-2.2;
                    col = lerp(col,lerp(gold,half3(.09,.07,.15),smoothstep(-aa,aa,arrow)),
                        1-smoothstep(-aa,aa,border));
                    shape = min(shape,border);
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                col = GammaToLinearSpace(col);
                #endif
                return half4(col,1-smoothstep(-aa,aa,shape));
            }
            ENDCG
        }
    }
}
