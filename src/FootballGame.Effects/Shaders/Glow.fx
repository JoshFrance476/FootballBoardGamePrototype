// The two steps that make a small, blurred copy of the picture. Glow.cs lays it over the picture.

sampler2D Picture : register(s0);

float2 Step;            // Shrink: one pixel. Blur: the gap between samples, across or down.

// A quarter of the size: each sample is the average of 2 x 2 pixels, so these are all 4 x 4.
float4 Shrink(float4 position : SV_POSITION, float4 tint : COLOR0, float2 at : TEXCOORD0) : COLOR0
{
    return 0.25 * (tex2D(Picture, at + Step * float2(-1, -1)) + tex2D(Picture, at + Step * float2(1, -1)) +
                   tex2D(Picture, at + Step * float2(-1, 1)) + tex2D(Picture, at + Step * float2(1, 1)));
}

// Nine samples in a line, weighted like a bell curve. Done across and then down, it's a round blur.
float4 Blur(float4 position : SV_POSITION, float4 tint : COLOR0, float2 at : TEXCOORD0) : COLOR0
{
    float4 colour = tex2D(Picture, at) * 0.2270270;
    colour += (tex2D(Picture, at + Step) + tex2D(Picture, at - Step)) * 0.1945946;
    colour += (tex2D(Picture, at + Step * 2) + tex2D(Picture, at - Step * 2)) * 0.1216216;
    colour += (tex2D(Picture, at + Step * 3) + tex2D(Picture, at - Step * 3)) * 0.0540541;
    colour += (tex2D(Picture, at + Step * 4) + tex2D(Picture, at - Step * 4)) * 0.0162162;
    return colour;
}

technique Shrink { pass P0 { PixelShader = compile ps_3_0 Shrink(); } }
technique Blur { pass P0 { PixelShader = compile ps_3_0 Blur(); } }
