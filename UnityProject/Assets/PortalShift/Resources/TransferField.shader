Shader "PortalShift/Transfer field"
{
    Properties
    {
        _Tint ("Ion colour", Color) = (.05,.72,1,1)
        _Views ("Paired chamber views", 2D) = "black" {}
        _ViewIndex ("Atlas column", Float) = 0
        _HasView ("Use chamber view", Float) = 0
        _Yaw ("Transfer handedness", Float) = 1
        _Back ("Rear wall", Float) = .8
        _Entry ("This lens", Vector) = (0,0,0,0)
        _Remote ("Other lens", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" }
        Cull Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            sampler2D _Views;
            float4x4 _ChamberFromWorld;
            float3 _Entry, _Remote;
            half4 _Tint;
            float _ViewIndex, _HasView, _Yaw, _Back;
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 pos : SV_POSITION; float2 p : TEXCOORD0; float3 world : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Output,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=UnityObjectToClipPos(v.vertex);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.p=v.uv*2-1;
                return o;
            }
            float3 transfer(float3 v) { return float3(v.z*_Yaw,v.y,-v.x*_Yaw); }

            half3 remoteView(float3 world)
            {
                float3 chamber=mul(_ChamberFromWorld,float4(world,1)).xyz;
                float3 ray=normalize(transfer(mul((float3x3)_ChamberFromWorld,world-_WorldSpaceCameraPos.xyz)));
                float3 offset=transfer(chamber-_Entry);
                float3 origin=_Remote+offset;
                float3 positive=step(0,ray);
                float3 bounds=lerp(float3(-.14,-.003,-.12),float3(.94,.36,_Back+.04),positive);
                float3 t=(bounds-origin)/((positive*2-1)*max(abs(ray),.0001));
                float travel=clamp(min(t.x,min(t.y,t.z)),.016,2);
                float3 d=normalize(offset+ray*travel);
                d/=abs(d.x)+abs(d.y)+abs(d.z);
                float2 uv=d.xy;
                if (d.z<0) uv=(1-abs(uv.yx))*(step(0,uv)*2-1);
                uv=(saturate(uv*.5+.5)*255+.5)/256;
                uv.x=(uv.x+_ViewIndex)*.25;
                return tex2D(_Views,uv).rgb;
            }
            half4 frag(Output i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p=i.p;
                float r=length(p);
                clip(1-r);
                float t=_Time.y*.72;
                float wind=sin(p.y*8+t)*.021+cos(p.x*11-p.y*4-t*.8)*.013;
                float depth=r+wind;
                float rim=exp2(-abs(depth-.88)*16);
                float filament=exp2(-abs(depth-.88)*85);
                float thin=exp2(-abs(r+wind*.6-.78)*71);
                float current=pow(.5+.5*sin(p.y*8+p.x*4+t),3);
                half3 col=_Tint.rgb*(.18+.11*cos(r*22-t));
                if (_HasView>.5)
                {
                    half3 room=remoteView(i.world);
                    col=room*(.80+.19*_Tint.rgb)+_Tint.rgb*.048;
                }
                col+=_Tint.rgb*(rim*.96+thin*current*.61);
                col=lerp(col,half3(1,.99,.95),filament*.92);
                return half4(col,(.95+.05*rim)*smoothstep(0,.045,1-r));
            }
            ENDCG
        }
    }
}
