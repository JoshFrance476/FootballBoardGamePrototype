// An old screen: dark lines between the rows, stripes of red, green and blue, and darker corners.

sampler2D Picture : register(s0);

float2 Size;            // of the picture, in pixels
float2 Middle;          // of the part with darker corners, in pixels
float2 Reach;           // from there to its edges
float LineSize;         // how many pixels high each line is
float LineStart;        // where a line starts, so they match the rows of the art

float Scanlines;        // 0 = none, 1 = black between the lines
float Mask;             // 0 = none, 1 = pure red, green and blue stripes
float MaskWidth;        // how many pixels wide each stripe is
float Corners;          // 0 = none, 1 = black in the corners
float Brightness;

float4 Main(float4 position : SV_POSITION, float4 tint : COLOR0, float2 at : TEXCOORD0) : COLOR0
{
    float2 pixel = floor(at * Size);
    float3 colour = tex2D(Picture, at).rgb;
    colour *= colour;       // roughly from screen values to amounts of light, so darkening looks even

    // Each line is darkest on its last row of pixels. Bright colours spread, so their gaps are narrower.
    float row = fmod(pixel.y - LineStart + LineSize, LineSize);
    float lit = 0.5 - 0.5 * cos(6.2831853 * (row + 1) / LineSize);
    float bright = dot(colour, float3(0.3, 0.59, 0.11));
    colour *= 1 - Scanlines * (1 - lit) * lerp(1, 0.6, bright);

    float stripe = fmod(floor(pixel.x / MaskWidth), 3);
    float3 mask = stripe < 0.5 ? float3(1, 0, 0) : stripe < 1.5 ? float3(0, 1, 0) : float3(0, 0, 1);
    colour *= lerp(float3(1, 1, 1), mask, Mask);

    float2 fromCentre = (at * Size - Middle) / Reach;
    colour *= 1 - Corners * smoothstep(0.5, 2, dot(fromCentre, fromCentre));

    return float4(sqrt(saturate(colour * Brightness)), 1);
}

technique Crt
{
    pass P0 { PixelShader = compile ps_3_0 Main(); }
}
