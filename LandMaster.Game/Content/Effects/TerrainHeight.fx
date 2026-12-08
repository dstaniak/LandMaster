#if OPENGL
    #define SV_POSITION POSITION
    #define VS_SHADERMODEL vs_3_0
    #define PS_SHADERMODEL ps_3_0
#else
    #define VS_SHADERMODEL vs_4_0_level_9_1
    #define PS_SHADERMODEL ps_4_0_level_9_1
#endif

float4x4 ViewProjection;
float SectorSize;
Texture2D DataTexture;

sampler2D DataSampler : register(s0) = sampler_state
{
    Texture = <DataTexture>;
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

float3 GetSubsoilColor(float kind)
{
    // TerrainSector.SubsoilKind: Sand = 0, Clay = 1, Soil = 2.
    if (kind < 0.5)
    {
        return float3(0.95, 0.58, 0.16);
    }
    if (kind < 1.5)
    {
        return float3(0.43, 0.24, 0.11);
    }
    return float3(0.11, 0.105, 0.10);
}

float Bayer2(float2 bit)
{
    // The 2x2 ranks are [0, 2; 3, 1]. Only arithmetic is needed on Reach.
    return 2.0 * bit.x + 3.0 * bit.y - 4.0 * bit.x * bit.y;
}

float GetMoistureThreshold(float2 cell)
{
    float2 lowBits = fmod(cell, 2.0);
    float2 middleBits = fmod(floor(cell / 2.0), 2.0);
    float2 highBits = fmod(floor(cell / 4.0), 2.0);
    float rank = 16.0 * Bayer2(lowBits) + 4.0 * Bayer2(middleBits) + Bayer2(highBits);
    // Midpoints keep Dry completely dry and Full completely blue.
    return (rank + 0.5) / 64.0;
}

float4 MainPS(VertexShaderOutput input) : COLOR
{
    // R is normalized height; G/B/A store moisture, subsoil and flora IDs / 255.
    float4 data = tex2D(DataSampler, input.TextureCoordinates);
    float kind = floor(data.b * 255.0 + 0.5);
    float moisture = floor(data.g * 255.0 + 0.5) / 7.0;
    float2 cell = min(floor(input.TextureCoordinates * SectorSize), SectorSize - 1.0);
    // One Bayer sample per world cell, stable under camera motion. Sector size
    // is a multiple of eight, so the pattern also continues across sector edges.
    float3 color = moisture >= GetMoistureThreshold(cell)
        ? float3(0.12, 0.42, 0.90)
        : GetSubsoilColor(kind);
    color *= lerp(0.35, 1.0, data.r);
    // Emit exact RGB8 levels instead of fractional colors that can be dithered.
    color = floor(color * 255.0 + 0.5) / 255.0;
    // Flora is intentionally ignored; its data byte must not become opacity.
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
