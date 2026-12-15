// Softens jagged edges, and the whole picture if it's asked to.

sampler2D Picture : register(s0);

float2 Pixel;           // one pixel, as a share of the picture
float Edges;            // 0 = leave them, 1 = fully smoothed
float Softness;         // 0 = none, 1 = the whole picture is blurred a little

static const float3 Eye = float3(0.3, 0.59, 0.11);      // how bright each colour looks

float3 At(float2 at) { return tex2D(Picture, at).rgb; }

// Finds which way an edge runs from how bright the corners round a pixel are, then blends along it. Flat areas
// are left alone. This is the well-known FXAA method. Looking further than one pixel away breaks up small text.
float3 SmoothEdge(float2 at, float3 middle)
{
    float nw = dot(At(at + Pixel * float2(-1, -1)), Eye), ne = dot(At(at + Pixel * float2(1, -1)), Eye);
    float sw = dot(At(at + Pixel * float2(-1, 1)), Eye), se = dot(At(at + Pixel), Eye);
    float m = dot(middle, Eye);
    float low = min(m, min(min(nw, ne), min(sw, se))), high = max(m, max(max(nw, ne), max(sw, se)));

    float2 along = float2((sw + se) - (nw + ne), (nw + sw) - (ne + se));
    float least = max((nw + ne + sw + se) * 0.03125, 0.0078125);        // so flat areas don't divide by zero
    along = clamp(along / (min(abs(along.x), abs(along.y)) + least), -8, 8) * Pixel;

    float3 close = 0.5 * (At(at - along / 6) + At(at + along / 6));
    float3 far = 0.5 * close + 0.25 * (At(at - along / 2) + At(at + along / 2));
    // The far samples can land on something else. Then they're brighter or darker than anything here.
    float reached = dot(far, Eye);
    return reached < low || reached > high ? close : far;
}

float4 Main(float4 position : SV_POSITION, float4 tint : COLOR0, float2 at : TEXCOORD0) : COLOR0
{
    float3 middle = At(at);
    float3 colour = lerp(middle, SmoothEdge(at, middle), Edges);

    // Each of these lands where four pixels meet, so together they average the 3 x 3 pixels round this one
    float3 soft = 0.25 * (At(at + Pixel * float2(-0.5, -0.5)) + At(at + Pixel * float2(0.5, -0.5)) +
                          At(at + Pixel * float2(-0.5, 0.5)) + At(at + Pixel * float2(0.5, 0.5)));
    return float4(lerp(colour, soft, Softness), 1);
}

technique Smoothing
{
    pass P0 { PixelShader = compile ps_3_0 Main(); }
}
