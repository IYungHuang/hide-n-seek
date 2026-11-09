// Smoke and dust particles (SmokeLook): a flipbook blended between frames, lit like the room it is in, soft where it meets walls and floors,
// thin right in front of the lens. Under Resources so the player build keeps it (it is found with Shader.Find).
Shader "HideNSeek/SmokeParticle"
{
    Properties
    {
        _MainTex ("Flipbook", 2D) = "white" {}
        _SoftDistance ("Soft distance to what it meets (m)", Float) = 0.8
        _NearFade ("Fades out nearer than this to the lens (m)", Float) = 0.35
        _Light ("Light it takes", Float) = 1.0
        _CloudBase ("Cloud base (world) and radius", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ VERTEXLIGHT_ON
            #include "UnityCG.cginc"
            #include "UnityLightingCommon.cginc"

            sampler2D _MainTex;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float _SoftDistance;
            float _NearFade;
            float _Light;
            float4 _CloudBase;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                // Custom vertex streams (SmokeLook): UV, UV2 (the next frame), AnimBlend.
                float4 uvs : TEXCOORD0;
                float blend : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float4 uvs : TEXCOORD0;
                float blend : TEXCOORD1;
                float4 screen : TEXCOORD2;
                float3 light : TEXCOORD3;
            };

            // The four nearest point lights by distance only: a cloud is lit through its volume, not by a face turned to the light.
            float3 PointLights(float3 world)
            {
                float3 sum = 0;
                #ifdef VERTEXLIGHT_ON
                for (int i = 0; i < 4; i++)
                {
                    float3 to = float3(unity_4LightPosX0[i], unity_4LightPosY0[i], unity_4LightPosZ0[i]) - world;
                    float atten = 1.0 / (1.0 + dot(to, to) * unity_4LightAtten0[i]);
                    sum += unity_LightColor[i].rgb * atten;
                }
                #endif
                return sum;
            }

            v2f vert (appdata v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uvs = v.uvs;
                o.blend = v.blend;
                o.screen = ComputeScreenPos(o.pos);
                COMPUTE_EYEDEPTH(o.screen.z);
                // Ambient from above, half the sun (light through a volume), and the room's lamps.
                // Capped at full light: a lamp close by lit the cloud past white, and the screen effect blew it out.
                o.light = min(ShadeSH9(float4(0, 1, 0, 1)) + _LightColor0.rgb * 0.5 + PointLights(world), 1.0) * _Light;
                // The cloud's own shadow: a puff low in it and near its middle has more smoke above and around it and is darker; one high or
                // at its edge is lit. _CloudBase.w = 0 (no cloud given) leaves the light as it is.
                if (_CloudBase.w > 0)
                {
                    float3 rel = world - _CloudBase.xyz;
                    float high = saturate(rel.y / (_CloudBase.w * 0.8));
                    float wide = saturate(length(rel.xz) / _CloudBase.w);
                    o.light *= lerp(0.55, 1.05, saturate(0.6 * high + 0.5 * wide));
                }
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 a = tex2D(_MainTex, i.uvs.xy);
                fixed4 b = tex2D(_MainTex, i.uvs.zw);
                fixed4 c = lerp(a, b, i.blend) * i.color;
                c.rgb *= i.light;
                float scene = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screen)));
                float self = i.screen.z;
                // Without a depth texture the scene reads as far away and nothing fades.
                c.a *= saturate((scene - self) / _SoftDistance);
                // Only right at the lens: standing in the cloud one sees a grey wall, not through it.
                c.a *= saturate((self - 0.1) / _NearFade);
                return c;
            }
            ENDCG
        }
    }
}
