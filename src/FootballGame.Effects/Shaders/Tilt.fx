// Bends the ground so the top is narrower than the bottom. For each pixel it works out which part of the flat ground
// is there: the same sums as Bend.ToGround.

sampler2D Picture : register(s0);

float2 Size;            // of the picture, in pixels
float TopWidth;         // as a share of the bottom's
float TopDistance;      // how far away the top looks, if the bottom is 1 away
float3 Outside;         // the colour beside the ground

float3 Ground(float2 at)
{
    float2 from;
    from.x = 0.5 + (at.x - 0.5) / (TopWidth + (1 - TopWidth) * at.y);
    from.y = TopDistance * at.y / (1 + (TopDistance - 1) * at.y);
    return from.x < 0 || from.x > 1 ? Outside : tex2D(Picture, from).rgb;
}

float4 Main(float4 position : SV_POSITION, float4 tint : COLOR0, float2 at : TEXCOORD0) : COLOR0
{
    // The average of 16 places in the pixel, so slanted lines are smooth, and the art's pixels, which aren't a whole
    // size any more, don't look uneven
    float3 colour = 0;
    for (int y = 0; y < 4; y++)
        for (int x = 0; x < 4; x++)
            colour += Ground(at + (float2(x, y) - 1.5) / 4 / Size);
    return float4(colour / 16, 1);
}

technique Tilt
{
    pass P0 { PixelShader = compile ps_3_0 Main(); }
}
