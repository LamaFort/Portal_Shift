Shader "PortalShift/Contact and spill"
{
    Properties
    {
        _Color ("Ink", Color) = (0,0,0,.4)
        _Hot ("Incandescent core", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent-5" "RenderType"="Transparent" }
        Cull Off ZWrite Off Offset -1,-1
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            half4 _Color;
            half _Hot;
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
                float2 p=i.uv*2-1;
                half a=saturate(1-dot(p,p));
                return half4(lerp(_Color.rgb,half3(1,.97,.78),_Hot*exp2(-dot(p,p)*27)),_Color.a*a*a);
            }
            ENDCG
        }
    }
}
