Shader "RoomBattle/Room Depth"
{
    SubShader
    {
        Tags { "Queue"="Geometry-10" "RenderType"="Opaque" }
        Pass
        {
            ColorMask 0
            ZWrite On
            Cull Off
            Offset 1, 1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct InputVertex { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct OutputVertex { float4 pos : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
            OutputVertex vert(InputVertex input)
            {
                OutputVertex output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_OUTPUT(OutputVertex,output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.pos = UnityObjectToClipPos(input.vertex);
                return output;
            }
            fixed4 frag(OutputVertex input) : SV_Target { return 0; }
            ENDCG
        }
    }
}
