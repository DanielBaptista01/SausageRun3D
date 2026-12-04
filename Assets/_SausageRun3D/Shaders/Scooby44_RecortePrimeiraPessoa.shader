Shader "SausageRun/Scooby44_RecortePrimeiraPessoa"
{
    Properties
    {
        [MainTexture] _BaseMap ("Textura original", 2D) = "white" {}
        [MainColor] _BaseColor ("Cor original", Color) = (1,1,1,1)
        _SR44_VertexColorWeight ("Usar cores dos vertices", Range(0,1)) = 0
        _SR44_AlphaCutoff ("Recorte alpha original", Range(0,1)) = 0.05
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Back
        ZWrite On
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _SR44_VertexColorWeight;
                float _SR44_AlphaCutoff;
            CBUFFER_END

            // Controlados por camera via RenderPipelineManager.beginCameraRendering.
            float _SR44_MaskEnabled;
            float4x4 _SR44_WorldToScooby;
            float4 _SR44_BoxCenterLocal;
            float4 _SR44_BoxHalfSize;
            float4 _SR44_CameraWorld;
            float _SR44_NearRadius;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 vertexColor : COLOR;
            };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.vertexColor = v.color;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                // Visao interna nunca deve renderizar faces traseiras.
                // Cull Back ja lida com isso; o teste abaixo eh protecao extra.
                if (_SR44_MaskEnabled > 0.5)
                {
                    float3 p = mul(_SR44_WorldToScooby, float4(i.positionWS, 1.0)).xyz;
                    float3 ext = abs(p - _SR44_BoxCenterLocal.xyz) - _SR44_BoxHalfSize.xyz;
                    if (max(ext.x, max(ext.y, ext.z)) < 0.0) discard;
                    if (distance(i.positionWS, _SR44_CameraWorld.xyz) < _SR44_NearRadius) discard;
                }

                half4 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half4 vc = lerp(half4(1,1,1,1), i.vertexColor, _SR44_VertexColorWeight);
                half4 col = texel * _BaseColor * vc;
                clip(col.a - _SR44_AlphaCutoff);

                half3 n = normalize(i.normalWS);
                Light mainLight = GetMainLight();
                half diff = saturate(dot(n, mainLight.direction));
                half3 ambient = max(SampleSH(n), half3(0.16, 0.16, 0.16));
                half3 illumination = ambient + mainLight.color * diff * mainLight.distanceAttenuation;

                #ifdef _ADDITIONAL_LIGHTS
                uint additionalLightCount = GetAdditionalLightsCount();
                for (uint k = 0u; k < additionalLightCount; k++)
                {
                    Light l = GetAdditionalLight(k, i.positionWS);
                    illumination += l.color * saturate(dot(n, l.direction)) * l.distanceAttenuation;
                }
                #endif
                return half4(col.rgb * illumination, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
