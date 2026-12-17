Shader "SulfurKarambit/KatarSurface"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base color", 2D) = "white" {}
        _NormalTex ("Tangent RGB / reflection A", 2D) = "bump" {}
        _IllumTex ("Energy mask", 2D) = "black" {}
        _Glow ("Energy intensity", Range(0,5)) = 1
        _GlossMap ("Exponent BC1", 2D) = "gray" {}
        _UseGloss ("Local exponent", Float) = 0
        _KatarMaps ("Local V23 material", Float) = 0
        _SpecColorTex ("Specular color", 2D) = "black" {}
        _AmbientTex ("Occlusion", 2D) = "white" {}
        _CavityTex ("Cavity", 2D) = "white" {}
        _Energy ("Energy", Vector) = (0.035,0.47,1.2,1)
        _Tint ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "KatarSurface"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            ZWrite On
            ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _BaseMap, _NormalTex, _IllumTex, _GlossMap;
            sampler2D _SpecColorTex, _AmbientTex, _CavityTex;
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float4 _Energy;
                float _Glow;
                float _UseGloss;
                float _KatarMaps;
            CBUFFER_END
            struct Input
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float4 tangent : TEXCOORD3;
            };
            float3 SafeUnit(float3 v) { return v * rsqrt(max(dot(v,v), 1e-8)); }
            Varyings Vert(Input i)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(i.position);
                o.world = mul(unity_ObjectToWorld, i.position).xyz;
                o.normal = mul(i.normal, (float3x3)unity_WorldToObject);
                o.tangent = float4(mul((float3x3)unity_ObjectToWorld, i.tangent.xyz),
                                   i.tangent.w * unity_WorldTransformParams.w);
                o.uv = i.uv;
                return o;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                float3 albedo = tex2D(_BaseMap, i.uv).rgb * _Tint.rgb;
                #if defined(UNITY_COLORSPACE_GAMMA)
                    albedo = GammaToLinearSpace(albedo);
                #endif
                float4 packedN = tex2D(_NormalTex, i.uv);
                float3 v = SafeUnit(_WorldSpaceCameraPos.xyz - i.world);
                float3 n = dot(i.normal,i.normal) > 1e-8 ? SafeUnit(i.normal) : v;
                float3 t = SafeUnit(i.tangent.xyz - n * dot(n, i.tangent.xyz));
                float3 b = cross(n,t) * i.tangent.w;
                float3 mapN = packedN.rgb * 2 - 1;
                float mask = saturate(packedN.a);
                float occlusion = 1;
                float3 reflectance = 0;
                if (_KatarMaps > .5) {
                    mapN.z = sqrt(saturate(1-dot(mapN.xy,mapN.xy)));
                    reflectance = tex2D(_SpecColorTex,i.uv).rgb;
                    #if defined(UNITY_COLORSPACE_GAMMA)
                        reflectance = GammaToLinearSpace(reflectance);
                    #endif
                    // Preserve specular pigment in the reflected light only.
                    float peak = max(reflectance.r,max(reflectance.g,reflectance.b));
                    mask = smoothstep(.055,.44,peak);
                    occlusion = lerp(1,tex2D(_AmbientTex,i.uv).r,.62)
                              * lerp(1,tex2D(_CavityTex,i.uv).r,.48);
                }
                mapN.xy *= _KatarMaps > .5 ? 1.28 : 1.13;
                n = SafeUnit(t * mapN.x + b * mapN.y + n * max(mapN.z, 0.12));
                float facing = saturate(dot(n,v));
                float rim = pow(1-facing, 4);
                float3 r = reflect(-v,n);
                // Local studio fill stays readable even with URP lights disabled.
                float3 key = SafeUnit(mul((float3x3)UNITY_MATRIX_I_V, float3(-0.48,0.71,0.52)));
                float diffuse = saturate(dot(n,key)*0.65+0.35);
                // Match the vertically flipped PNG sampling convention.
                float gloss = tex2D(_GlossMap,float2(i.uv.x,_KatarMaps>.5 ? i.uv.y : 1-i.uv.y)).r;
                // Sample Unity's environment where present; analytical strips provide a stable fallback.
                float4 env = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0,r,lerp(4.2,1.6,lerp(mask,gloss,.5*_UseGloss)));
                float3 sky = clamp(DecodeHDR(env,unity_SpecCube0_HDR),0,2);
                float band = 1-smoothstep(0.025,0.17,abs(r.y-0.30));
                float3 color;
                if (_KatarMaps > .5) {
                    // Separate painted surfaces from metal using the exported specular RGB.
                    float polish = saturate(gloss);
                    float rough = 1-polish;
                    float3 f0 = lerp(clamp(reflectance,.024,.085),reflectance,mask);
                    float3 fresnel = f0+(1-f0)*rim*(1-facing);
                    float3 diffuseTerm = albedo*(1-.89*mask)*(.43+.88*diffuse+.13*saturate(n.y));
                    float3 rv = mul((float3x3)UNITY_MATRIX_V,r);
                    float horizon = smoothstep(-.23,.13,r.y);
                    float width = .035 + .21*rough*rough;
                    float softbox = 1-smoothstep(width*.3,width*2.6,abs(rv.x+.36*rv.y+.47));
                    float edge = 1-smoothstep(.012,width*1.45,abs(rv.x-.22*rv.y-.63));
                    float3 studio = lerp(float3(.13,.105,.09),float3(.47,.55,.67),horizon);
                    studio += (softbox*float3(1.25,1.29,1.36)+edge*float3(.87,.94,1.12)+.38*band)*(.33+.67*polish);
                    float halfDot = saturate(dot(n,SafeUnit(v+key)));
                    float lobe = pow(halfDot,exp2(4.2+4.3*polish))*(.45+2.65*polish);
                    color = diffuseTerm + fresnel*(studio+sky*.54+lobe);
                    color = color/(1+.32*max(color-.68,0));
                }
                else {
                    float gold = smoothstep(.025,.19,albedo.r-albedo.b)*smoothstep(.26,.64,albedo.g/max(.001,albedo.r));
                    color = albedo * (0.74 + 0.64 * diffuse + 0.15 * saturate(n.y));
                    float3 metal = lerp(float3(0.80,0.87,1), saturate(albedo*2.6+0.2),0.58);
                    metal = lerp(metal,float3(1.23,.83,.32),gold);
                    mask = max(mask,.67*gold);
                    float exponent = lerp(lerp(26,112,mask),lerp(22,144,gloss),_UseGloss);
                    float spec = pow(saturate(dot(n,SafeUnit(v+key))),exponent);
                    color += metal * spec * (0.022 + 0.95*mask);
                    float strip = smoothstep(0.78,0.97,dot(r,normalize(float3(0.28,0.91,0.31))));
                    float3 fill = float3(0.50,0.70,1.00)*(0.035+0.11*saturate(r.y)+0.20*band+0.34*strip);
                    color += (fill+sky*0.32) * metal * (0.10+0.90*mask) * (0.66+0.64*rim);
                    color += float3(0.20,0.36,0.56)*rim*(0.065+0.45*mask);
                }
                color *= occlusion;
                float energy = dot(tex2D(_IllumTex,i.uv).rgb,float3(0.299,0.587,0.114));
                color += _Energy.rgb*energy*_Glow;
                #if defined(UNITY_COLORSPACE_GAMMA)
                    color = LinearToGammaSpace(color);
                #endif
                return float4(color,1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
