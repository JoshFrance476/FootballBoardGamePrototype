// Paints over the empty space beside the pitch, and above it, with the plain background, and leaves everything else clear.

sampler2D Picture : register(s0);       // the pitch before the effects changed it

float2 Size;            // of the picture, in pixels
float2 GroundCorner;    // where the pitch is in it
float2 GroundSize;
float TopWidth;         // of the tilted ground, as a share of the bottom's
float3 Background;
float Everything;       // 1 = all of it, 0 = not the things in front of it, like a player at the edge

float4 Main(float4 position : SV_POSITION, float4 tint : COLOR0, float2 at : TEXCOORD0) : COLOR0
{
    float2 on = (at * Size - GroundCorner) / GroundSize;       // 0 to 1 on the pitch
    // A pixel further out than the edge, as the ones on it are a smooth mixture of the ground and the background
    float edge = 0.5 * (TopWidth + (1 - TopWidth) * on.y) + 1 / GroundSize.x;
    float3 difference = abs(tex2D(Picture, at).rgb - Background);
    bool isEmpty = Everything > 0.5 || max(difference.r, max(difference.g, difference.b)) < 0.002;
    return (abs(on.x - 0.5) > edge || on.y < 0) && isEmpty ? float4(Background, 1) : float4(0, 0, 0, 0);
}

technique Beside
{
    pass P0 { PixelShader = compile ps_3_0 Main(); }
}
