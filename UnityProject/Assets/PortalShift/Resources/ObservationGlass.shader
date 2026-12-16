Shader "PortalShift/Observation glass"
{
    Properties { _Rail ("Rail", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Output,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv; return o;
            }
            half _Rail;
            half4 frag(Output i) : SV_Target
            {
                half diagonal=i.uv.x+.27*i.uv.y;
                half bar=(smoothstep(.17,.18,diagonal)-smoothstep(.35,.38,diagonal))*.12;
                bar+=(smoothstep(.43,.438,diagonal)-smoothstep(.46,.47,diagonal))*.10;
                half top=smoothstep(.56,1,i.uv.y);
                half3 tint=lerp(half3(.09,.19,.25),half3(.50,.73,.81),top*.48+bar*2);
                if(_Rail>.5) return half4(.63,.91,1,.047+bar*.65+.32*smoothstep(.979,.999,i.uv.y)+.08*step(.993,frac(i.uv.x*6)));
                return half4(tint,.34+top*.12+bar);
            }
            ENDCG
        }
    }
}
