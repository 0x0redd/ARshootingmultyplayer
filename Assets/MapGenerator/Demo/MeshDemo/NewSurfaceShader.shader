Shader "Custom/TerrainMeshShader"
{
    Properties
    {
        // SplatMaps (jusqu'à 2 splatmaps pour 8 textures max)
        _SplatMap0 ("Splat Map 0", 2D) = "black" {}
        _SplatMap1 ("Splat Map 1", 2D) = "black" {}
        
        // Textures
        _Tex0 ("Texture 0", 2D) = "white" {}
        _Tex1 ("Texture 1", 2D) = "white" {}
        _Tex2 ("Texture 2", 2D) = "white" {}
        _Tex3 ("Texture 3", 2D) = "white" {}
        _Tex4 ("Texture 4", 2D) = "white" {}
        _Tex5 ("Texture 5", 2D) = "white" {}
        _Tex6 ("Texture 6", 2D) = "white" {}
        _Tex7 ("Texture 7", 2D) = "white" {}
        
        // Tilings
        _Tiling0 ("Tiling 0", Vector) = (1,1,0,0)
        _Tiling1 ("Tiling 1", Vector) = (1,1,0,0)
        _Tiling2 ("Tiling 2", Vector) = (1,1,0,0)
        _Tiling3 ("Tiling 3", Vector) = (1,1,0,0)
        _Tiling4 ("Tiling 4", Vector) = (1,1,0,0)
        _Tiling5 ("Tiling 5", Vector) = (1,1,0,0)
        _Tiling6 ("Tiling 6", Vector) = (1,1,0,0)
        _Tiling7 ("Tiling 7", Vector) = (1,1,0,0)
        
        [Toggle] _UseWorldSpace ("Use World Space UVs", Float) = 1
    }
    
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        
        sampler2D _SplatMap0;
        sampler2D _SplatMap1;
        
        sampler2D _Tex0, _Tex1, _Tex2, _Tex3;
        sampler2D _Tex4, _Tex5, _Tex6, _Tex7;
        
        float4 _Tiling0, _Tiling1, _Tiling2, _Tiling3;
        float4 _Tiling4, _Tiling5, _Tiling6, _Tiling7;
        
        float _UseWorldSpace;

        struct Input
        {
            float2 uv_SplatMap0;
            float3 worldPos;
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            // Lecture des splatmaps
            float4 splat0 = tex2D(_SplatMap0, IN.uv_SplatMap0);
            float4 splat1 = tex2D(_SplatMap1, IN.uv_SplatMap0);
            
            // Choisir entre world space ou UVs du mesh
            float2 texUV;
            if(_UseWorldSpace > 0.5)
            {
                texUV = IN.worldPos.xz;
            }
            else
            {
                texUV = IN.uv_SplatMap0;
            }
            
            // Échantillonnage et mélange des textures
            float3 col = float3(0, 0, 0);
            
            // SplatMap0 (textures 0-3)
            col += tex2D(_Tex0, texUV * _Tiling0.xy).rgb * splat0.r;
            col += tex2D(_Tex1, texUV * _Tiling1.xy).rgb * splat0.g;
            col += tex2D(_Tex2, texUV * _Tiling2.xy).rgb * splat0.b;
            col += tex2D(_Tex3, texUV * _Tiling3.xy).rgb * splat0.a;
            
            // SplatMap1 (textures 4-7)
            col += tex2D(_Tex4, texUV * _Tiling4.xy).rgb * splat1.r;
            col += tex2D(_Tex5, texUV * _Tiling5.xy).rgb * splat1.g;
            col += tex2D(_Tex6, texUV * _Tiling6.xy).rgb * splat1.b;
            col += tex2D(_Tex7, texUV * _Tiling7.xy).rgb * splat1.a;
            
            // Fallback: si tout est noir, afficher du magenta pour debug
            float totalWeight = splat0.r + splat0.g + splat0.b + splat0.a + splat1.r + splat1.g + splat1.b + splat1.a;
            if(totalWeight < 0.01)
            {
                o.Albedo = float3(1, 0, 1); // Magenta = problème de splatmap
            }
            else if(length(col) < 0.01)
            {
                o.Albedo = float3(1, 1, 0); // Jaune = problème de textures
            }
            else
            {
                o.Albedo = col;
            }
            
            o.Metallic = 0;
            o.Smoothness = 0.5;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}