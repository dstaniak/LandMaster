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
Texture2D MoistureTexture;

sampler2D DataSampler : register(s0) = sampler_state
{
    Texture = <DataTexture>;
    MinFilter = Point;
    MagFilter = Point;
    MipFilter = Point;
    AddressU = Clamp;
    AddressV = Clamp;
};

sampler2D MoistureSampler : register(s1) = sampler_state
{
    Texture = <MoistureTexture>;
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
    return float3(0.15, 0.15, 0.15);
}

float Bayer2(float2 bit)
{
    // The 2x2 ranks are [0, 2; 3, 1]. Only arithmetic is needed on Reach.
    return 2.0 * bit.x + 3.0 * bit.y - 4.0 * bit.x * bit.y;
}

float GetMoistureThreshold(float2 bayerIndex)
{
    float2 lowBits = fmod(bayerIndex, 2.0);
    float2 middleBits = fmod(floor(bayerIndex / 2.0), 2.0);
    float2 highBits = fmod(floor(bayerIndex / 4.0), 2.0);
    float rank = 16.0 * Bayer2(lowBits) + 4.0 * Bayer2(middleBits) + Bayer2(highBits);
    // Midpoints select no samples for Dry and all 64 for Full.
    return (rank + 0.5) / 64.0;
}

float GetGridCoverage(float2 voxelPosition, float2 voxelUV)
{
    // Measure pixel size before frac wraps the coordinates at a voxel edge.
    float2 dx = ddx(voxelPosition);
    float2 dy = ddy(voxelPosition);
    float2 voxelsPerPixel = max(sqrt(dx * dx + dy * dy), 0.00001);
    float2 edgeDistance = min(voxelUV, 1.0 - voxelUV);
    float2 coverage = saturate(1.0 - edgeDistance / voxelsPerPixel);
    // Fade each axis as parallel lines go from eight to three pixels apart.
    coverage *= 1.0 - smoothstep(1.0 / 8.0, 1.0 / 3.0, voxelsPerPixel);
    return max(coverage.x, coverage.y);
}

float4 MainPS(VertexShaderOutput input) : COLOR
{
    // R is normalized height; G/B/A store moisture, subsoil and flora IDs / 255.
    float4 data = tex2D(DataSampler, input.TextureCoordinates);
    float kind = floor(data.b * 255.0 + 0.5);
    float level = tex2D(MoistureSampler, input.TextureCoordinates).g;
    float moisture = floor(level * 255.0 + 0.5) / 7.0;
    // Each voxel has one moisture value and its own complete 8x8 pattern.
    float2 voxelPosition = input.TextureCoordinates * SectorSize;
    float2 voxelUV = frac(voxelPosition);
    float2 bayerIndex = floor(voxelUV * 8.0);
    float3 groundColor = GetSubsoilColor(kind);
    float3 waterColor = float3(0.12, 0.42, 0.90);
    float waterOpacity = moisture >= GetMoistureThreshold(bayerIndex) ? 0.5 : 0.0;
    float3 color = lerp(groundColor, waterColor, waterOpacity);
    color *= lerp(0.35, 1.0, data.r);
    color = lerp(color, float3(0.80, 0.80, 0.80), 0.28 * GetGridCoverage(voxelPosition, voxelUV));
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
