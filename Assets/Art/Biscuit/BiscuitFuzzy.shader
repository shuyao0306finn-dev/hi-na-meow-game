Shader "Custom/FuzzyCuteBuiltIn"
{
    Properties
    {
        _Color ("基础颜色", Color) = (1,1,1,1)
        _MainTex ("基础贴图", 2D) = "white" {}
        
        [Header(Emission)]
        _EmissionColor ("微弱发光颜色", Color) = (1,1,1,1)
        _EmissionPower ("发光强度 (微弱)", Range(0, 2)) = 0.5
        
        [Header(Fuzzy Rim Light)]
        _RimColor ("绒毛边缘光颜色", Color) = (1,1,1,1)
        _RimPower ("边缘光强度 (绒毛感)", Range(0.1, 10.0)) = 3.0
        _RimIntensity ("边缘光亮度", Range(0, 2)) = 1.5
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        // 使用我们自定义的 fuzzy_lambert 光照模型
        #pragma surface surf fuzzy_lambert fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        fixed4 _EmissionColor;
        half _EmissionPower;
        fixed4 _RimColor;
        half _RimPower;
        half _RimIntensity;

        struct Input
        {
            float2 uv_MainTex;
            float3 viewDir; // 获取视角方向，用于计算菲涅尔
            float3 worldNormal; 
        };

        void surf (Input IN, inout SurfaceOutput o)
        {
            // 基础贴图
            fixed4 c = tex2D (_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Alpha = c.a;

            // 1. 计算菲涅尔边缘光 (Fresnel Rim)
            // 视角与法线垂直的地方（边缘）值为1，面向相机的地方值为0
            half rim = 1.0 - saturate(dot(normalize(IN.viewDir), normalize(IN.worldNormal)));
            // 使用 pow 控制边缘光的宽度和柔和度
            half rimFresnel = pow(rim, _RimPower) * _RimIntensity;

            // 2. 组合自发光和边缘光
            // 边缘光混合基础颜色，让绒毛看起来更自然
            o.Emission = (_EmissionColor.rgb * _EmissionPower) + (_RimColor.rgb * rimFresnel * c.rgb);
            
            // 完全不反光，拒绝油腻
            o.Gloss = 0; 
            o.Specular = 0;
        }

        // 自定义柔和光照 (Half-Lambert)
        half4 Lightingfuzzy_lambert (SurfaceOutput s, half3 lightDir, half atten)
        {
            half NdotL = dot (s.Normal, lightDir);
            // 半兰伯特：将点积从 [-1, 1] 映射到 [0, 1]，让暗部不发黑
            half diff = NdotL * 0.5 + 0.5;
            
            half4 c;
            c.rgb = s.Albedo * _LightColor0.rgb * (diff * atten);
            c.a = s.Alpha;
            return c;
        }
        ENDCG
    }
    FallBack "Diffuse"
}