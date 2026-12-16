Shader "PortalShift/Printed lettering"
{
    Properties { _MainTex ("Glyphs", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        ZWrite Off Offset -1,-1
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Output,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.color=v.color; return o;
            }
            half4 frag(Output i) : SV_Target
            {
                float2 x=ddx(i.uv)*.28, y=ddy(i.uv)*.28;
                half alpha=(tex2D(_MainTex,i.uv+x+y).a+tex2D(_MainTex,i.uv-x+y).a+
                    tex2D(_MainTex,i.uv+x-y).a+tex2D(_MainTex,i.uv-x-y).a)*.25;
                return half4(i.color.rgb,i.color.a*alpha);
            }
            ENDCG
        }
    }
}
