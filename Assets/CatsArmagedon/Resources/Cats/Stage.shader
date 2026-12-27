Shader "Cats/Stage"
{
    Properties { _MainTex("Atlas",2D)="white"{} }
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
            struct App { float4 vertex:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Out { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; half3 tint:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            sampler2D _MainTex;
            float4 _Pose, _Face, _Condition;
            Out vert(App a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                Out o;
                UNITY_INITIALIZE_OUTPUT(Out,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float2 p=a.vertex.xy;
                float limb=(1-smoothstep(18,96,p.y))*smoothstep(8,65,abs(p.x));
                float step=sign(p.x)*_Pose.x*limb;
                float tail=(1-smoothstep(-154,-96,p.x))*smoothstep(42,172,p.y)*(1-smoothstep(190,241,p.y));
                float ear=smoothstep(324,439,p.y)*smoothstep(40,128,abs(p.x));
                float head=smoothstep(114,270,p.y);
                float2 eyes=float2(p.x-45,p.y-272);
                float lid=(1-smoothstep(21,51,abs(eyes.y))) * (1-smoothstep(34,58,abs(eyes.x)));
                float farLid=(1-smoothstep(19,43,abs(eyes.y)))*(1-smoothstep(12,26,abs(p.x-103)));
                p.x += _Pose.y*tail*13 + _Pose.z*ear*9 + step*16 + head*_Face.x;
                p.y += max(0,step)*22 + tail*_Pose.y*9 + ear*_Pose.z*4 + head*_Face.y;
                p.y += _Face.w*p.x*(1-smoothstep(12,86,p.y));
                p.y -= eyes.y * _Pose.w * max(lid,farLid) * .93;
                a.vertex.xy=p;
                o.vertex=UnityObjectToClipPos(a.vertex);
                o.uv=a.uv;
                // Цвет только на самом коте. Для атласа по-прежнему нужна одна выборка.
                half foot=1-smoothstep(29,270,p.y);
                half face=smoothstep(283,398,p.y);
                half sweep=1-smoothstep(0,.1,abs(frac(.0017*p.y-.0008*p.x-_Time.y*.64)-.5));
                o.tint=half3((_Condition.x*.67+_Condition.z*.19)*foot+_Condition.x*sweep*.19,
                    _Condition.y*foot*.58,_Condition.w*face*(.35+.15*sin(_Time.y*4)));
                return o;
            }
            fixed4 frag(Out i):SV_Target
            {
                fixed4 c=tex2D(_MainTex,i.uv);
                c.rgb=lerp(c.rgb,fixed3(.24,.81,1),i.tint.x);
                c.rgb=lerp(c.rgb,fixed3(.36,1,.48),i.tint.y);
                c.rgb=lerp(c.rgb,fixed3(1,.66,.29),i.tint.z);
                c.rgb=lerp(c.rgb,fixed3(1,.3,.22),_Face.z);
                return c;
            }
            ENDCG
        }
    }
}
