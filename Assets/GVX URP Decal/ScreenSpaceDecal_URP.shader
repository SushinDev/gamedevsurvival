Shader "GVX/ScreenSpaceDecal_URP"
{
	// Screen space decal that is lit with URP's own lighting functions, so shadows, additional lights,
	// Forward+, SSAO, light cookies, reflections and fog behave the same as the stock URP particle shaders.
	//
	// Lighting model:
	//   PBR Lighting off (default) = same lighting as Particles/Simple Lit (Blinn-Phong)
	//   PBR Lighting on            = same lighting as Particles/Lit (metallic / smoothness)
	//
	// Limitations:
	// - needs the URP Depth Texture turned on (the decal reads scene depth to find the surface behind it)
	// - "Use Surface Normals" needs URP's camera normals texture. SSAO with Source = Depth Normals creates it (PC renderer).
	//   Without it the decal is lit flat, using its Y axis
	// - the decal's local Y axis is used as the surface normal, so Y must point away from the surface
	// - if the camera is inside the decal box it won't render
	// - baked lightmaps are not sampled (ambient comes from the ambient / light probe SH, like the particle shaders)

	Properties
	{
		[Toggle(_PBR_LIGHTING)] _UsePBRLighting("PBR Lighting (Particles/Lit). Off = Simple Lit", Float) = 0
		[Toggle(_NORMALMAP)] _USENORMALMAP("Use Normal Map", Float) = 0
		[HDR] _Color("Color", Color) = (1,1,1,1)
		[MainTexture] _MainTex("Albedo", 2D) = "white" {}
		_SpecColor("Specular (Simple Lit)", Color) = (1,1,1,1)
		_Smoothness("Smoothness", Range(0,1)) = 0.5
		_Metallic("Metallic (PBR only)", Range(0,1)) = 0
		_BumpScale("Scale", Float) = 1.0
		_NormalMap("Normal Map", 2D) = "bump" {}
		[Toggle] _UseSurfaceNormals("Use Surface Normals (the surface's bumps show on the decal)", Float) = 1
		_SurfaceRelief("Surface Relief Strength (shades the bumps even where the light is flat, like baked rooms)", Range(0,3)) = 1
		_ProgressNoise("Progress Noise", 2D) = "white" {}
		_Progress("Simulation Factor", Range(0,1)) = 1
	}

	SubShader
	{
		Tags{"RenderType" = "Transparent" "Queue" = "Geometry+100" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True"}
		LOD 100

		Pass
		{
			Name "StandardLit"
			Tags{"LightMode" = "UniversalForward"}

			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off
			Cull Back

			HLSLPROGRAM
			#pragma target 2.0

			// -------------------------------------
			// Shader Stages
			#pragma vertex LitPassVertex
			#pragma fragment LitPassFragment

			// -------------------------------------
			// Material Keywords
			#pragma shader_feature_local _NORMALMAP
			#pragma shader_feature_local_fragment _PBR_LIGHTING

			// -------------------------------------
			// Universal Pipeline keywords (copied from the URP Particles/Simple Lit shader)
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
			#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
			#pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
			#pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
			#pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
			#pragma multi_compile_fragment _ _LIGHT_COOKIES
			#pragma multi_compile _ _CLUSTER_LIGHT_LOOP
			#pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
			#include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
			#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

			// -------------------------------------
			// GPU Instancing
			#pragma multi_compile_instancing

			// Map the names used by URP's LitInput.hlsl onto this shader's property names
			#define _BaseMap _MainTex
			#define sampler_BaseMap sampler_MainTex
			#define _BaseColor _Color
			#define _BumpMap _NormalMap
			#define sampler_BumpMap sampler_NormalMap

			// Lets URP's Blinn-Phong function add the specular highlight (it checks for this keyword)
			#define _SPECULAR_COLOR 1

			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

			TEXTURE2D(_ProgressNoise);
			SAMPLER(sampler_ProgressNoise);

			// set per material, outside URP's per-material buffer that LitInput.hlsl declares
			half _UseSurfaceNormals;
			half _SurfaceRelief;

			UNITY_INSTANCING_BUFFER_START(Props)
				UNITY_DEFINE_INSTANCED_PROP(half, _Progress)
			UNITY_INSTANCING_BUFFER_END(Props)

			struct Attributes
			{
				float4 positionOS : POSITION;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings
			{
				float4 positionCS     : SV_POSITION;
				float4 positionNDC    : TEXCOORD0; // screen position, used to read the depth texture
				float3 worldDirection : TEXCOORD1; // camera to this vertex, used to rebuild the surface position
				half3  normalWS       : TEXCOORD2; // the decal's Y axis
#if defined(_NORMALMAP)
				half3 tangentWS       : TEXCOORD3;
				half3 bitangentWS     : TEXCOORD4;
#endif
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings LitPassVertex(Attributes input)
			{
				Varyings output = (Varyings)0;

				UNITY_SETUP_INSTANCE_ID(input);
				UNITY_TRANSFER_INSTANCE_ID(input, output);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

				VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
				output.positionCS = vertexInput.positionCS;
				output.positionNDC = vertexInput.positionNDC;
				output.worldDirection = vertexInput.positionWS - _WorldSpaceCameraPos;

				// the decal's local Y axis is the surface normal
				output.normalWS = TransformObjectToWorldDir(float3(0, 1, 0));
#if defined(_NORMALMAP)
				output.tangentWS = TransformObjectToWorldDir(float3(1, 0, 0));
				output.bitangentWS = TransformObjectToWorldDir(float3(0, 0, 1));
#endif
				return output;
			}

			half4 LitPassFragment(Varyings input) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(input);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

				// rebuild the world position of the surface behind the decal from the depth texture
				float2 screenUV = input.positionNDC.xy / input.positionNDC.w;
				float depth = SampleSceneDepth(screenUV);
				float sceneZ = LinearEyeDepth(depth, _ZBufferParams);
				float3 direction = input.worldDirection / input.positionNDC.w;
				float3 positionWS = direction * sceneZ + _WorldSpaceCameraPos;

				// where that point is inside the decal box. Anything outside the box is thrown away
				float3 positionOS = TransformWorldToObject(positionWS);
				float3 absPositionOS = abs(positionOS);
				clip(0.5 - max(absPositionOS.x, max(absPositionOS.y, absPositionOS.z)));
				float2 uv = positionOS.xz + 0.5;

				// -------------------------------------
				// Surface
				half4 albedoAlpha = SampleAlbedoAlpha(uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap));

				half progress = UNITY_ACCESS_INSTANCED_PROP(Props, _Progress);
				progress = saturate((progress * 1.2 - SAMPLE_TEXTURE2D(_ProgressNoise, sampler_ProgressNoise, uv).r) / 0.2);

				SurfaceData surfaceData = (SurfaceData)0;
				surfaceData.albedo = albedoAlpha.rgb * _BaseColor.rgb;
				surfaceData.alpha = albedoAlpha.a * _BaseColor.a * progress;
				surfaceData.occlusion = 1.0;
				surfaceData.normalTS = SampleNormal(uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), 1);

#if defined(_PBR_LIGHTING)
				// Particles/Lit style
				surfaceData.metallic = _Metallic;
				surfaceData.smoothness = _Smoothness;
#else
				// Particles/Simple Lit style. Blinn-Phong wants a specular power, which is what Simple Lit converts smoothness to
				surfaceData.specular = _SpecColor.rgb;
				surfaceData.smoothness = exp2(10.0 * _Smoothness + 1.0);
#endif

				// -------------------------------------
				// Normal
#if defined(_NORMALMAP)
				half3 normalWS = TransformTangentToWorld(surfaceData.normalTS, half3x3(input.tangentWS, input.bitangentWS, input.normalWS));
#else
				half3 normalWS = input.normalWS;
#endif

				// Swap the flat decal axis for the normal of the surface behind, which includes that surface's normal map.
				// The decal's own normal map is kept as an offset on top. A zero length sample means there is no normals texture
				half relief = 1.0;
				if (_UseSurfaceNormals > 0.5)
				{
					float3 surfaceNormalWS = SampleSceneNormals(screenUV);
					if (dot(surfaceNormalWS, surfaceNormalWS) > 0.25)
					{
						surfaceNormalWS = normalize(surfaceNormalWS);
						normalWS = surfaceNormalWS + (normalWS - input.normalWS);

						// Lightmaps aren't sampled, so baked rooms only give flat ambient light that barely shows bumps.
						// Shade them from a made up light above and to one side, and darken steep parts like tile seams.
						// Both are zero where the surface is flat
						float3 bump = surfaceNormalWS - normalize(input.normalWS);
						float side = dot(bump, normalize(float3(0.4, 0.8, 0.45)));
						float steepness = 1.0 - saturate(dot(surfaceNormalWS, normalize(input.normalWS)));
						relief = max(0.0, 1.0 + _SurfaceRelief * (side * 0.6 - steepness * 0.5));
					}
				}
				normalWS = normalize(normalWS);

				// -------------------------------------
				// Input data for URP's lighting functions. Everything is worked out at the surface behind the decal
				InputData inputData = (InputData)0;
				inputData.positionWS = positionWS;
				inputData.positionCS = input.positionCS;
				inputData.normalWS = normalWS;
				inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);

#if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
				inputData.shadowCoord = input.positionNDC;
#elif defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
				inputData.shadowCoord = TransformWorldToShadowCoord(positionWS);
#else
				inputData.shadowCoord = float4(0, 0, 0, 0);
#endif

				inputData.fogCoord = ComputeFogFactor(TransformWorldToHClip(positionWS).z);
				inputData.bakedGI = SampleSH(normalWS);
				inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
				inputData.shadowMask = half4(1, 1, 1, 1);
#if defined(_ADDITIONAL_LIGHTS_VERTEX)
				inputData.vertexLighting = VertexLighting(positionWS, normalWS);
#endif

				// -------------------------------------
				// Lighting
#if defined(_PBR_LIGHTING)
				half4 color = UniversalFragmentPBR(inputData, surfaceData);
#else
				half4 color = UniversalFragmentBlinnPhong(inputData, surfaceData);
#endif

				color.rgb *= relief;
				color.rgb = MixFog(color.rgb, inputData.fogCoord);
				color.a = surfaceData.alpha;
				return color;
			}
			ENDHLSL
		}
	}
}