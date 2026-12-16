Shader "PortalShift/Preview floor"
{
    Properties { _FinishMap ("Surface", 2D) = "gray" {} _Back ("Rear edge", Float) = .8 }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _FinishMap;
            float _Back;
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Output { float4 pos : SV_POSITION; float2 floor : TEXCOORD0; };
            Output vert(Input v)
            {
                Output o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.floor=(v.uv-.5)*16;
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                float2 p=i.floor;
                half3 grain=tex2D(_FinishMap,p*.62).rgb;
                float pool=exp2(-dot(p-float2(.1,.45),p-float2(.1,.45))*.85);
                float2 extent=float2(.55,(_Back+.26)*.5);
                float2 d=abs(p-float2(0,(_Back-.26)*.5))-extent;
                float distance=length(max(d,0));
                float contact=.48+.52*smoothstep(0,.24,distance);
                half3 col=lerp(half3(.065,.086,.106),half3(.26,.32,.35),pool);
                return half4(col*(.94+.10*grain.r)*contact,1);
            }
            ENDCG
        }
    }
}
