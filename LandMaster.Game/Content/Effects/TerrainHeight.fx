#if OPENGL
    #define SV_POSITION POSITION
    #define PS_SHADERMODEL ps_3_0
#else
    #define PS_SHADERMODEL ps_4_0_level_9_1
#endif

Texture2D SpriteTexture;

sampler2D HeightSampler : register(s0) = sampler_state
{
    Texture = <SpriteTexture>;
};

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float2 TextureCoordinates : TEXCOORD0;
};

float4 MainPS(VertexShaderOutput input) : COLOR
{
    float height = tex2D(HeightSampler, input.TextureCoordinates).r;
    // Every RGB component increases with height, including across the midpoint.
    float3 low = float3(0.055, 0.10, 0.065);
    float3 middle = float3(0.30, 0.42, 0.20);
    float3 high = float3(0.94, 0.94, 0.77);
    float3 color = height < 0.55
        ? lerp(low, middle, height / 0.55)
        : lerp(middle, high, (height - 0.55) / 0.45);
    return float4(color, 1.0) * input.Color;
}

technique TerrainHeight
{
    pass P0
    {
        PixelShader = compile PS_SHADERMODEL MainPS();
    }
};
