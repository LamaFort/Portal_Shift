Shader "PortalShift/Chamber finishes"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _FinishMap ("Coating, brushing, scratches", 2D) = "gray" {}
        _Irradiance ("Diffuse contact, cast shadow and gallery light", 2D) = "white" {}
        _ReflectionAtlas ("Chamber reflections", 2D) = "black" {}
        _HasReflection ("Use chamber reflections", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"
            sampler2D _FinishMap, _Irradiance, _ReflectionAtlas;
            float3 _ProbeCentre;
            float _Back, _HasReflection;
            float4x4 _ChamberFromWorld;
            float4 _Plan;
            half4 _Color;
            struct Input
            {
                float4 vertex : POSITION; float3 normal : NORMAL; half4 color : COLOR;
                float2 uv : TEXCOORD0; half2 finish : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 pos : SV_POSITION; half4 color : COLOR; float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1; float2 uv : TEXCOORD2; half2 finish : TEXCOORD3;
                float3 chamber : TEXCOORD4;
                SHADOW_COORDS(5)
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Output,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld,v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.chamber = mul(_ChamberFromWorld,float4(o.world,1)).xyz;
                o.color = v.color * _Color;
                o.uv = v.uv;
                o.finish = v.finish;
                TRANSFER_SHADOW(o)
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n = normalize(i.normal);
                half3 eye = normalize(_WorldSpaceCameraPos.xyz - i.world);
                half3 sun = normalize(_WorldSpaceLightPos0.xyz);
                half light = saturate(dot(n,sun)) * SHADOW_ATTENUATION(i);
                half3 grain = tex2D(_FinishMap,i.uv).rgb;
                half gloss = i.finish.x;
                half coating = lerp(.93h,1.05h,grain.r) * lerp(.94h,1.0h,grain.b);
                coating *= 1.0h + (grain.g-.5h) * gloss * .15h;
                half3 base = i.color.rgb * coating;
                half hemi = n.y * .5h + .5h;
                half3 ambient = lerp(half3(.24,.27,.31),half3(.63,.68,.74),hemi);
                half3 plan = tex2D(_Irradiance,(i.chamber.xz-_Plan.xy)*_Plan.zw).rgb;
                half nearFloor = saturate(1-max(i.chamber.y,0)*8) * saturate(1+min(i.chamber.y,0)*17);
                ambient *= lerp(1,plan.r,nearFloor);
                ambient += half3(.015,.075,.105)*plan.b*nearFloor;
                light = min(light,lerp(1,plan.g,nearFloor));
                half3 diffuse = base * (ambient + half3(.47,.44,.38)*light);
                half3 reflected = reflect(-eye,n);
                // Broad reflected luminaires give glass, polished steel and enamel
                // distinct highlights without a reflection camera or a probe per object.
                half strip = smoothstep(.60h,.96h,reflected.y) *
                    (.32h + .68h*smoothstep(-.4h,.1h,reflected.x));
                half streak = pow(saturate(1.0h-abs(reflected.z+.35h)),20.0h);
                half edge = pow(1.0h-saturate(dot(n,eye)),4.0h);
                half3 spec = gloss*gloss*(half3(.62,.80,.91)*strip + half3(.70,.77,.78)*streak*.32h);
                spec += half3(.18,.25,.29)*gloss*edge;
                half3 finish = lerp(diffuse + spec, i.color.rgb * 1.08h, i.finish.y);
                if (gloss>.94h && _HasReflection>.5)
                {
                    float3 ray=normalize(mul((float3x3)_ChamberFromWorld,reflected));
                    float3 pos=step(0,ray);
                    float3 box=lerp(float3(-.14,-.003,-.12),float3(.94,.36,_Back+.04),pos);
                    float3 dist=(box-i.chamber)/((pos*2-1)*max(abs(ray),.0001));
                    float3 d=i.chamber+ray*clamp(min(dist.x,min(dist.y,dist.z)),.005,2)-_ProbeCentre;
                    d/=max(abs(d.x)+abs(d.y)+abs(d.z),.0001);
                    float2 uv=d.xy;
                    if(d.z<0) uv=(1-abs(uv.yx))*(step(0,uv)*2-1);
                    uv=(saturate(uv*.5+.5)*255+.5)/256;
                    uv.x*=.25;
                    half3 room=tex2Dlod(_ReflectionAtlas,float4(uv,0,.65)).rgb;
                    finish=lerp(finish,room*half3(.85,.94,1.0)+half3(.085,.096,.11),.88h);
                }
                return half4(finish,1);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
}
