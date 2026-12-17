Shader "SulfurKarambit/KatarFx"
{
    Properties {
        _MainTex ("Texture", 2D) = "white" {}
        _SecondTex ("Second Texture", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _Intensity ("Intensity", Float) = 1
        _SecondStrength ("Second Strength", Float) = 0
        _Scroll ("UV Scroll", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+11" "RenderType"="Transparent" }
        Pass
        {
            Name "KatarFx"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            sampler2D _SecondTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _Intensity;
            float _SecondStrength;
            float4 _Scroll;
            struct Input { float4 pos:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            Output Vert(Input i) {
                Output o;
                o.pos=UnityObjectToClipPos(i.pos);
                o.uv=TRANSFORM_TEX(i.uv,_MainTex)+_Scroll.xy*_Time.y;
                o.color=i.color;
                return o;
            }
            float4 Frag(Output i):SV_Target {
                fixed4 t=tex2D(_MainTex,i.uv);
                fixed4 s=tex2D(_SecondTex,float2(saturate(i.uv.x),0.5));
                fixed sec=saturate(_SecondStrength);
                t.rgb*=lerp(fixed3(1,1,1),s.rgb,sec);
                t.a*=lerp(1.0,s.a,sec);
                return float4(t.rgb*_Color.rgb*i.color.rgb*_Intensity,t.a*_Color.a*i.color.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
