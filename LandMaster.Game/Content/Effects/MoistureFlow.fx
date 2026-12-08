#if OPENGL
    #define PS_SHADERMODEL ps_3_0
#else
    #define PS_SHADERMODEL ps_4_0_level_9_1
#endif

float2 TexelSize;
float2 StateExtent;
float2 Direction;
float DirectionBit;
Texture2D StateTexture;

sampler2D StateSampler : register(s0) = sampler_state
{
    Texture = <StateTexture>;
    MinFilter = Point;
    MagFilter = Point;
    MipFilter = Point;
    AddressU = Clamp;
    AddressV = Clamp;
};

float4 ReadState(float2 coordinates)
{
    // The apron border is closed; clamp sampling must not duplicate its water.
    float inside = all(coordinates >= 0.0) && all(coordinates < StateExtent) ? 1.0 : 0.0;
    return floor(tex2D(StateSampler, coordinates) * 255.0 + 0.5) * inside;
}

float Transfer(float4 source, float4 destination)
{
    // R contains the downhill mask. B/A retain unused tick-start budgets.
    float downhill = fmod(floor(source.r / DirectionBit), 2.0);
    return downhill > 0.5 && source.b > 0.5 && destination.a > 0.5 ? 1.0 : 0.0;
}

float4 FlowPS(float2 coordinates : TEXCOORD0) : COLOR
{
    float2 offset = Direction * TexelSize;
    float4 state = ReadState(coordinates);
    float outgoing = Transfer(state, ReadState(coordinates + offset));
    float incoming = Transfer(ReadState(coordinates - offset), state);
    // Received water cannot be forwarded; outgoing water cannot free capacity
    // until the next tick. Both endpoints decide using the same previous pass.
    return float4(state.r, state.g + incoming - outgoing,
        state.b - outgoing, state.a - incoming) / 255.0;
}

float4 ResetPS(float2 coordinates : TEXCOORD0) : COLOR
{
    float4 state = ReadState(coordinates);
    return float4(state.r, state.g, state.g, 7.0 - state.g) / 255.0;
}

// SpriteBatch supplies its vertex shader, including DesktopGL orientation.
technique Flow
{
    pass P0
    {
        PixelShader = compile PS_SHADERMODEL FlowPS();
    }
};

technique Reset
{
    pass P0
    {
        PixelShader = compile PS_SHADERMODEL ResetPS();
    }
};
