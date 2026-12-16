Shader "PortalShift/Laser"
{
    Properties { _Tint ("Beam color", Color) = (1,.17,.025,1) }
    SubShader
    {
        Tags { "Queue"="Transparent+4" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            half4 _Tint;
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Output,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv; return o;
            }
            half4 frag(Output i) : SV_Target
            {
                half d=abs(i.uv.y*2-1);
                half white=1-smoothstep(.07,.28,d);
                half glow=exp2(-7*d*d);
                half3 light=lerp(_Tint.rgb,half3(1,.98,.92),white);
                return half4(light,saturate(glow*1.15)*(1-smoothstep(.8,1,d)));
            }
            ENDCG
        }
    }
}
