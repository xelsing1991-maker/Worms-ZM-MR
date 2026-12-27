Shader "RoomBattle/Twilight"
{
    Properties
    {
        _Night("Зенит",Vector)=(.033,.064,.175,1)
        _SkyTint("Небо",Vector)=(.31,.44,.69,1)
        _Haze("Заря",Vector)=(.97,.54,.42,1)
        _Hills("Горы",Vector)=(.30,.31,.52,1)
        _Orb("Светило",Vector)=(.1,.33,1,0)
        _Air("Перенос ветром",Vector)=(0,0,0,0)
        _Flat("Экран ПК",Float)=0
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
            half4 _Night,_SkyTint,_Haze,_Hills;
            float4 _Orb,_Air;
            half _Flat;
            struct Vertex { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Sky { float4 pos : SV_POSITION; float3 ray : TEXCOORD0; float3 diskPlane : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Sky vert(Vertex v)
            {
                Sky o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Sky,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.ray = v.vertex.xyz;
                float3 view=mul((float3x3)UNITY_MATRIX_V,o.ray);
                float3 sun=mul((float3x3)UNITY_MATRIX_V,_Orb.xyz);
                o.diskPlane=float3(view.xy-view.z*sun.xy/min(-.01,sun.z),-view.z);
                return o;
            }
            float hash(float3 v)
            {
                v = frac(v*float3(.1031,.11369,.13787));
                v += dot(v,v.yzx+19.19);
                return frac((v.x+v.y)*v.z);
            }
            half4 frag(Sky i) : SV_Target
            {
                float3 d = normalize(i.ray);
                float y = d.y;
                float2 p = d.xz;
                half3 col = lerp(_SkyTint.rgb,_Night.rgb,smoothstep(-.19,.37,y));
                col = lerp(col,_Haze.rgb,.72*(1-smoothstep(-.21,.06,y)));
                // В ледяном биоме небо подсвечивают две плавные полосы сияния.
                if (_Orb.w==2)
                {
                    float curve=.19+.072*sin(p.x*7+p.y+_SinTime.y)+.05*cos(p.x*13-_SinTime.z*.67);
                    float v=y-curve;
                    float glow=saturate(1-abs(v-.043)*8)*smoothstep(-.05,.006,v);
                    float curtain=.77+.23*sin(63*p.x-28*y+_SinTime.y*2);
                    col+=half3(.034,.32,.21)*glow*curtain;
                    col+=half3(.11,.091,.23)*saturate(1-abs(v-.12)*9);
                }
                float3 moon = d-_Orb.xyz;
                float r2 = dot(moon,moon);
                // На плоском экране круг у края кадра иначе растягивается по диагонали.
                if (_Flat>.5 && _Orb.w>0 && i.diskPlane.z>.01)
                {
                    float2 offset=i.diskPlane.xy/i.diskPlane.z;
                    r2=.81*dot(offset,offset);
                }
                half3 glowColor=_Orb.w==2 ? half3(.14,.25,.38) :
                    _Orb.w>2 ? half3(.58,.17,.08) : half3(.39,.25,.13);
                col+=glowColor*(.009/(r2+.009));
                float3 shadow = moon - float3(.026,.019,-.020);
                float crescent = (1-smoothstep(.00280,.00313,r2))*smoothstep(.0021,.0024,dot(shadow,shadow));
                float disk=1-smoothstep(.0037,.0041,r2);
                if (_Orb.w==0) col=lerp(col,half3(1,.92,.72),crescent);
                else if (_Orb.w==3)
                {
                    col=lerp(col,half3(1,.68,.39),disk);
                    col=lerp(col,_Night.rgb,1-smoothstep(.00288,.00332,r2));
                }
                else col=lerp(col,_Orb.w==2 ? half3(.81,1,1) : half3(1,.88,.57),disk);
                float3 cell = d*54;
                float3 f = frac(cell)-.5;
                float star = max(0,1.0-dot(f,f)*26);
                float visibleSky=smoothstep(.0041,.0046,r2);
                col+=smoothstep(.86,1,hash(floor(cell)))*star*(.59+.12*_SinTime.w)*smoothstep(-.1,.19,y)*visibleSky;
                // Дальний план. Частицы движутся в мировом пространстве, не привязаны к повороту головы.
                if (_Air.w>.5)
                {
                    float3 cloud=(d-_Air.xyz)*24;
                    float3 q=frac(cloud)-.5;
                    float seed=hash(floor(cloud));
                    q.y*=(_Orb.w==3 ? .62 : 1);
                    half fleck=saturate(1-dot(q,q)*57)*smoothstep(.54,.89,seed);
                    half3 hue=_Orb.w==2 ? half3(.61,.85,1) : _Orb.w==3 ? half3(1,.32,.07) :
                        _Orb.w==1 ? half3(1,.69,.32) : half3(.92,1,.41);
                    col+=hue*fleck*(.51+.18*_SinTime.z)*visibleSky;
                }
                float farLine = -.104+.064*sin(12*p.x+7*p.y)+.022*cos(39*p.y-17*p.x);
                float ridge = -.196+.046*cos(9*p.y-10*p.x)+.036*sin(23*p.x+15*p.y);
                float nearLine = -.322+.06*sin(14*p.x+6*p.y);
                col = lerp(col,_Hills.rgb,1-smoothstep(farLine-.002,farLine+.002,y));
                col = lerp(col,_Hills.rgb*half3(.48,.66,.72),1-smoothstep(ridge-.002,ridge+.002,y));
                col = lerp(col,_Hills.rgb*half3(.21,.41,.45),1-smoothstep(nearLine-.002,nearLine+.002,y));
                col = lerp(half3(.018,.038,.102),col,smoothstep(-.58,-.26,y));
                #ifndef UNITY_COLORSPACE_GAMMA
                col = GammaToLinearSpace(col);
                #endif
                return half4(col,1);
            }
            ENDCG
        }
    }
}
