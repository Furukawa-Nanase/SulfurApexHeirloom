Shader "SulfurKarambit/KatarLight"
{
    Properties {
        _Smear ("Trail", 2D) = "gray" {}
        _Edge ("Edge", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Name "KatarLight"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off ZWrite Off ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _Smear, _Edge;
            struct Input { float4 pos:POSITION; float4 col:COLOR; float2 uv:TEXCOORD0; };
            struct Output { float4 pos:SV_POSITION; float4 col:COLOR; float2 uv:TEXCOORD0; };
            Output Vert(Input i) {
                Output o;
                o.pos=UnityObjectToClipPos(i.pos);
                o.col=i.col; o.uv=i.uv;
                return o;
            }
            float4 Frag(Output i):SV_Target {
                // UV x in [2,3] identifies the double-sided enamel card.
                if(i.uv.x>3.5) {
                    float2 uv=float2(i.uv.x-4,i.uv.y);
                    float4 m=tex2D(_Smear,uv);
                    float feather=saturate(uv.x*7)*saturate((1-uv.x)*12);
                    return float4(i.col.rgb*i.col.a*feather*(.45+m.r+.45*m.a),0);
                }
                if(i.uv.x>1.5) {
                    float2 p=abs(i.uv-float2(2.5,.5))*2;
                    float box=max(p.x,p.y);
                    clip(.985-length(max(p-float2(.87,.91),0)*float2(7.7,11.1)));
                    float diamond=p.x+.77*p.y;
                    float ink=1-smoothstep(.005,.019,abs(box-.89));
                    ink=max(ink,1-smoothstep(.012,.028,abs(diamond-.51)));
                    ink=max(ink,1-smoothstep(.17,.2,diamond));
                    ink=max(ink,1-smoothstep(.025,.048,abs(p.x-.69)+abs(p.y-.74)));
                    float3 c=lerp(float3(.028,.049,.097)+i.col.rgb*.065,float3(1,.74,.31),ink);
                    return float4(c*i.col.a,i.col.a);
                }
                float2 p=abs(i.uv*2-1);
                float a=saturate(1-p.y);
                if(i.uv.x<0) {
                    float halo=a*a*(3-2*a);
                    float core=pow(a,5);
                    float3 light=i.col.rgb*(.85*halo+1.12*core)+.12*core*core;
                    if(i.uv.x < -1.5) {
                        float2 uv=float2((i.uv.x+3)*2-_Time.y*.8,i.uv.y);
                        float4 noise=tex2D(_Edge,uv);
                        light*=.82+.68*noise.r+.16*noise.a;
                    }
                    return float4(light*i.col.a,0);
                }
                float endFade=1-p.x*p.x*p.x*p.x;
                float3 beam=(i.col.rgb*(.30*a*a+.72*pow(a,9))+.17*pow(a,18))*endFade*i.col.a;
                return float4(beam,0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
