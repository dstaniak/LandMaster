#if OPENGL
    #define SV_POSITION POSITION
    #define VS_SHADERMODEL vs_3_0
    #define PS_SHADERMODEL ps_3_0
#else
    #define VS_SHADERMODEL vs_4_0_level_9_1
    #define PS_SHADERMODEL ps_4_0_level_9_1
#endif

float4x4 ViewProjection;
Texture2D HeightTexture;

sampler2D HeightSampler : register(s0) = sampler_state
{
    Texture = <HeightTexture>;
    MinFilter = Point;
    MagFilter = Point;
    MipFilter = Point;
    AddressU = Clamp;
    AddressV = Clamp;
};

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float2 TextureCoordinates : TEXCOORD0;
};

VertexShaderOutput MainVS(float4 position : POSITION0, float2 textureCoordinates : TEXCOORD0)
{
    VertexShaderOutput output;
    output.Position = mul(position, ViewProjection);
    output.TextureCoordinates = textureCoordinates;
    return output;
}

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
    // Emit exact RGB8 levels instead of fractional colors that can be dithered.
    color = floor(color * 255.0 + 0.5) / 255.0;
    return float4(color, 1.0);
}

technique TerrainHeight
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL MainVS();
        PixelShader = compile PS_SHADERMODEL MainPS();
    }
};
