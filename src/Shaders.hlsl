cbuffer Frame : register(b0)
{
    float2 Size; float2 Centre;
    float R; float Opacity; float Glass; float Glow;
    float2 Light; float Crest; float HasBack;       // Light: towards the lamp; Crest: angle of the tall sand
    float DropAngle; float DropHalf; float Drop; float Frost;
    float GrainPx; float Highlight; float Focus; float Bend;
    float Feather; float2 Origin; float Line;       // how far the outer rim fades, in wheel radii; this wheel's corner in the target; outline on the selection, 0 to 1
    float Ripples; float Span; float LockAngle; float Lock;     // the locked half of a pair
};
cbuffer Sprite : register(b1) { float4 Rect; float4 Tint; float Adapt; float Lit; float2 Pad1; };

struct Grain { float2 Pos; float Alpha; float Shade; };
StructuredBuffer<Grain> Grains : register(t0);
Texture2D Tex : register(t1);
Texture2D Back : register(t2);                      // the window behind, same pixels as the target
Texture2D Surface : register(t3);                   // the water: slope xy, height, curvature
SamplerState Smp : register(s0);

static const float INNER = 0.27;
static const float3 COBALT = float3(0.02, 0.25, 1.0);

float4 ToClip(float2 px) { return float4(px.x / Size.x * 2 - 1, 1 - px.y / Size.y * 2, 0, 1); }

// ---- glass ------------------------------------------------------------------
/// 1 over a light page, 0 over a dark one: ink and tint turn round to suit.
float Paleness()
{
    if (HasBack < 0.5) return 0;
    float sum = dot(Back.SampleLevel(Smp, Centre / Size, 5).rgb, float3(0.30, 0.59, 0.11));
    for (int k = 0; k < 6; k++)
    {
        float a = k * 1.04719755;
        sum += dot(Back.SampleLevel(Smp, (Centre + 0.65 * R * float2(sin(a), -cos(a))) / Size, 5).rgb, float3(0.30, 0.59, 0.11));
    }
    return smoothstep(0.48, 0.58, sum / 7);
}

float3 Soft(float2 px, float radius)                // the page behind, blurred by about this many pixels
{
    if (radius < 0.75) return Back.SampleLevel(Smp, px / Size, 0).rgb;
    float mip = max(0, log2(radius * 0.42));
    float3 sum = 0;
    for (int k = 0; k < 14; k++)
    {
        float a = k * 2.3999632, r = sqrt((k + 0.5) / 14) * radius;
        sum += Back.SampleLevel(Smp, (px + r * float2(cos(a), sin(a))) / Size, mip).rgb;
    }
    return sum / 14;
}

/// One piece of glass. d: distance in from its edge, n: outward direction, both in wheel radii; edge: width of the curved rim.
float4 Slab(float2 px, float d, float2 n, float edge, float frost, float pale)
{
    float t = saturate(d / edge), curve = 1 - sqrt(saturate(1 - (1 - t) * (1 - t)));
    float3 tint = lerp(float3(0.030, 0.036, 0.060), float3(0.97, 0.98, 1.0), pale);
    if (HasBack < 0.5) return float4(tint, Glass);
    float2 bend = -n * curve * edge * 1.35 * Bend * R;                       // the rim folds the page inwards
    float blur = frost * R * lerp(0.35, 1, t);
    float3 c;
    c.r = Soft(px + bend * 0.90, blur).r; c.g = Soft(px + bend, blur).g; c.b = Soft(px + bend * 1.10, blur).b;
    float grey = dot(c, float3(0.30, 0.59, 0.11));
    c = saturate(lerp(grey, c, 1.35));
    c = lerp(c, tint, Glass * lerp(0.42, 0.50, pale));
    c += (1 - pale) * (0.030 + 0.045 * (1 - t) + 0.030 * saturate(dot(px - Centre, Light) / R));      // light pooling in the glass
    return float4(c, 1);
}

/// Light caught by an edge: strongest facing the lamp and, through the glass, on the far side.
float Glint(float d, float2 n, float px, float width)
{
    float face = dot(n, Light), toward = pow(saturate(face), 2.2), away = pow(saturate(-face), 2.6);
    float wire = smoothstep(-px, px, d) * (1 - smoothstep(width - px, width + px, d));
    float sheen = step(0, d) * exp(-max(d, 0) / (width * 3.6));
    return (wire * (0.22 + 0.95 * toward + 0.70 * away) + sheen * (0.40 * toward + 0.26 * away)) * Glow;
}

void Over(inout float4 o, float3 c, float a) { a = saturate(a); o = float4(o.rgb * (1 - a) + c * a, o.a * (1 - a) + a); }

// ---- disc -------------------------------------------------------------------
struct DiscV { float4 Pos : SV_Position; nointerpolation float Pale : TEXCOORD0; };
DiscV DiscVS(uint id : SV_VertexID)
{
    DiscV o; o.Pos = float4((id & 1) * 4.0 - 1, 1 - (id >> 1) * 4.0, 0, 1); o.Pale = Paleness(); return o;
}

float Spoke(float2 p)       // three lines through the centre: 30, 90 and 150 degrees
{
    return min(abs(p.y), min(abs(p.x * 0.8660254 + p.y * 0.5), abs(p.x * 0.8660254 - p.y * 0.5)));
}

/// Distance in from the edge of the selection drop: a sector with round corners that can stretch as it flows.
float Sector(float2 p, float angle, float half_, float present)
{
    float sa = sin(angle), ca = cos(angle), sh = sin(half_), ch = cos(half_), r = length(p);
    float2 q = float2(p.x * ca + p.y * sa, p.x * sa - p.y * ca);
    float shrink = 0.020 + 0.07 * (1 - present);
    float3 e = float3(1 - r, r - INNER - 0.022, q.y * sh - abs(q.x) * ch) - shrink;
    const float round = 0.085;
    float least = min(e.x, min(e.y, e.z));
    return least > round ? least : round - length(max(round - e, 0));
}
float DropShape(float2 p) { return Sector(p, DropAngle, DropHalf, Drop); }
float LockShape(float2 p) { return Sector(p, LockAngle, 0.5235988, Lock); }

float4 DiscPS(DiscV i) : SV_Target
{
    float2 at = i.Pos.xy - Origin, p = (at - Centre) / R;
    float r = length(p), px = 1 / R;
    float2 out_ = p / max(r, 1e-4);
    float4 o = 0;

    // A wide, faint shadow with no outline of its own.
    Over(o, 0, 0.24 * smoothstep(1.32, 0.78, length(p - float2(0, 0.03))));

    // One continuous piece of glass. It has no rim line: it simply melts into the page.
    float outer = 1 - r, pale = i.Pale;
    float3 ink = lerp(1, float3(0.05, 0.06, 0.10), pale);
    float melt = smoothstep(-px - Feather, px + Feather, outer);
    float4 water = Surface.SampleLevel(Smp, p / (2 * Span) + 0.5, 0) * Ripples * smoothstep(1.05, 0.85, r);
    float2 still = p;
    p += water.xy * 0.10;                           // light and page are seen through the moving surface
    if (melt > 0)
    {
        float4 g = Slab(at + water.xy * 0.14 * R, max(outer, 0), out_, 0.20, Frost * 0.055, pale);
        g.rgb *= lerp(0.74, 0.92, pale);             // a little darker than the page, so the light stands out
        // The other sectors step back, which also gives a white glow something to shine against on a light page.
        float edge = lerp(0.11, 0.01, Line);
        float chosen = max(smoothstep(-edge, edge, DropShape(p)) * saturate(Drop * 1.2), smoothstep(-edge, edge, LockShape(p)) * saturate(Lock * 1.2));
        g.rgb *= 1 - lerp(0.30, 0.28, pale) * max(Focus, 0.8 * Lock) * (1 - chosen);
        o = lerp(o, g, melt);

        // Slopes facing the lamp shine and the far ones shade; crests gather light on the page below.
        float slope = dot(water.xy, Light);
        Over(o, 1, melt * (saturate(slope * 1.9) * 0.50 + saturate(-water.w * 0.022) * 0.30));
        Over(o, 0, melt * saturate(-slope * 1.3) * lerp(0.35, 0.30, pale));

        // Barely-there dividers that fade before they touch either edge.
        float hair = 1 - smoothstep(0.0022, 0.0022 + 1.5 * px, Spoke(p));
        Over(o, ink, hair * 0.24 * smoothstep(0.32, 0.46, r) * smoothstep(0.97, 0.80, r));

        // Light gathers in the glass next to the tall sand.
        float turn = atan2(still.x, -still.y) - Crest; turn -= 6.2831853 * round(turn / 6.2831853);
        Over(o, 1, melt * exp(-max(outer, 0) / 0.16) * 0.15 * exp(-turn * turn / 0.42));
    }

    // A locked half keeps its line, thinner and calmer than the one being pointed at.
    if (Lock > 0.003)
    {
        float d = LockShape(p), wire = d / 0.0065;
        float power = Lock * smoothstep(1.55, 1.25, r) * (abs(LockAngle - DropAngle) < 0.3 ? 1 - saturate(Drop) : 1);
        Over(o, 1, power * (d > 0 ? 0.05 + 0.26 * exp(-d / 0.040) : 0.31 * exp(d / 0.030)));
        Over(o, 1, power * 0.72 * exp(-wire * wire));
    }

    // Selection: the same clear glass, lit from within. Its edge glows and the light spills over its neighbours.
    if (Drop > 0.003)
    {
        float d = DropShape(p), away = max(-d, 0), within = max(d, 0), on = saturate(Drop * 1.2);
        float power = on * Highlight * smoothstep(1.55, 1.25, r);
        float spill = 0.78 * exp(-away / 0.032) + 0.34 * exp(-away / 0.120);
        float2 mid = p - 0.65 * float2(sin(DropAngle), -cos(DropAngle));
        float inner_ = 0.04 + 0.62 * exp(-within / 0.036) + 0.16 * exp(-within / 0.16) + 0.20 * exp(-dot(mid, mid) / 0.030);
        float side = smoothstep(-px, px, d);
        float outlined = lerp(spill, inner_, side);
        // Without the outline it is only light: a pool that is brightest behind the icon and fades out across the border.
        float pool = exp(-dot(mid, mid) / 0.075), band = (d - 0.015) / 0.075;
        float dark = smoothstep(-0.13, 0.11, d) * (0.13 + 0.40 * pool) + 0.13 * exp(-dot(mid, mid) / 0.20);
        float light = 0.17 * smoothstep(-0.15, 0.09, d) + 0.30 * exp(-band * band) + 0.08 * exp(-away / 0.13) * smoothstep(0.06, -0.06, d) + 0.16 * exp(-dot(mid, mid) / 0.040);
        float haze = lerp(dark, light, pale);
        Over(o, 1, power * lerp(haze, outlined, Line));
        float wire = d / 0.0095;
        Over(o, 1, power * saturate(1.7 * exp(-wire * wire)) * Line);
    }

    float n8 = frac(52.9829189 * frac(dot(at, float2(0.06711056, 0.00583715)))) - 0.5;     // breaks up banding
    o *= Opacity;
    return saturate(o + (o.a > 0.002 ? n8 / 255 : 0));
}

// ---- grains -----------------------------------------------------------------
struct GrainV { float4 Pos : SV_Position; float2 UV : TEXCOORD0; float4 C : COLOR0; };
GrainV GrainVS(uint v : SV_VertexID, uint i : SV_InstanceID)
{
    Grain g = Grains[i];
    float2 q = float2((v & 1) * 2.0 - 1, (v >> 1) * 2.0 - 1);
    float bright = g.Shade * g.Shade;
    float size = GrainPx * (0.75 + 0.6 * bright);

    // Thin out near every icon: six at 0.65 R and the hub emblem.
    float clear = smoothstep(INNER * 0.9, INNER * 1.15, length(g.Pos));
    for (int k = 0; k < 6; k++)
    {
        float a = k * 1.04719755;
        clear = min(clear, smoothstep(0.12, 0.24, length(g.Pos - 0.65 * float2(sin(a), -cos(a)))));
    }
    GrainV o;
    o.Pos = ToClip(Centre + g.Pos * R + q * (size + 1));
    o.UV = q * (size + 1) / size;
    o.C = float4(lerp(float3(0.01, 0.20, 1.0), float3(0.18, 0.58, 1.0), bright), g.Alpha * clear * Opacity);
    return o;
}
float4 GrainPS(GrainV i) : SV_Target
{
    float a = saturate(1.35 - length(i.UV)) * i.C.a;
    return float4(i.C.rgb * a, a);     // full cover: overlapping grains stay blue
}

// ---- icons, labels ----------------------------------------------------------
struct SpriteV { float4 Pos : SV_Position; float2 UV : TEXCOORD0; nointerpolation float Pale : TEXCOORD1; };
SpriteV SpriteVS(uint v : SV_VertexID)
{
    SpriteV o; o.UV = float2(v & 1, v >> 1); o.Pos = ToClip(Rect.xy + o.UV * Rect.zw); o.Pale = Paleness(); return o;
}
float4 SpritePS(SpriteV i) : SV_Target
{
    float4 t = Tex.Sample(Smp, i.UV);
    float3 ink = lerp(1, float3(0.05, 0.06, 0.10), i.Pale * Adapt);
    ink = lerp(ink, lerp(1, 0.02, i.Pale), Lit);            // full strength when selected
    return float4(t.rgb * ink, t.a) * Tint;
}

/// The glass capsule under a label. Rect is the capsule itself; Tint.a its opacity.
struct PillV { float4 Pos : SV_Position; nointerpolation float Pale : TEXCOORD0; };
PillV PillVS(uint v : SV_VertexID)
{
    float2 uv = float2(v & 1, v >> 1);
    PillV o; o.Pos = ToClip(Rect.xy - 24 + uv * (Rect.zw + 48)); o.Pale = Paleness(); return o;
}
float4 PillPS(PillV i) : SV_Target
{
    float2 half_ = Rect.zw / 2, at = i.Pos.xy - Origin, p = at - Rect.xy - half_;
    float round = half_.y, span = half_.x - round;
    float2 q = p - float2(clamp(p.x, -span, span), 0);
    float len = length(q), d = round - len;
    float4 o = 0;
    Over(o, 0, 0.30 * exp(-max(length(q - float2(0, 3)) - round, 0) / 7) * smoothstep(-24, -12, d));
    float2 n = q / max(len, 1e-3);
    float4 g = Slab(at, d / R, n, round * 0.75 / R, max(Frost, 0.35) * 0.05, i.Pale);
    o = lerp(o, g, smoothstep(-1, 1, d));
    Over(o, 1, Glint(d / R, n, 1 / R, 1.6 / R) * 0.8);
    return o * Tint.a;
}
