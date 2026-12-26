// Far Future Weaponry: the ground of what's left of a planet, worked out per pixel from where it is: shared by its terrain
// (ChunkTerrain), the ground the KSC's buildings stand on (ChunkGround) and the rocks and burnt trees on it (ChunkScatter), so
// they all match. See ChunkTerrain.shader.
sampler2D _Map, _Own;
float4x4 _OwnTurn;      // the terrain's frame to its picture's
float4x4 _ToPlanet;     // world to the planet's own frame (m from its centre)
float4 _MapU, _MapV, _MapC;
float4 _Glow;
float _GlowPower, _Detail, _HasMap, _MapScale, _Slope, _CrackSpan, _Loose, _MapWide, _Heat, _Unit, _Ice, _HasOwn, _Scorched;
float4 _LandTint, _SeaTint, _SideTint, _OwnOnto;
float hash(float3 p) { p -= floor(p / 1024) * 1024; p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float noise(float3 x)
{
    float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
    return lerp(lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x), lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y),
                lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x), lerp(hash(i + float3(0,1,1)), hash(i + float3(1,1,1)), f.x), f.y), f.z);
}
// (turned by these, so the sizes' grids don't line up)
static const float3x3 T1 = float3x3(0.36, 0.48, -0.8, -0.8, 0.6, 0, 0.48, 0.64, 0.6);
static const float3x3 T2 = float3x3(0.6, 0, 0.8, 0.64, 0.6, -0.48, -0.48, 0.8, 0.36);
// noise of this size (m), centred on 0, gone where it's only a few pixels across (its grid would show)
float grain(float3 p, float size, float pixel)
{
    float seen = saturate(2 - 8 * pixel / size);
    return seen > 0 ? (noise(mul(T1, p) / size) - 0.5) * seen : 0;
}

// a bumpy surface of this size (m): its slope (xyz) and height (w), gone where a pixel can't show it
float4 bump(float3 p, float size, float pixel, float3x3 t)
{
    float seen = saturate(2 - 5 * pixel / size);
    if (seen <= 0) return 0;
    float3 x = mul(t, p) / size, i = floor(x), f = frac(x);
    float3 u = f * f * (3 - 2 * f), du = 6 * f * (1 - f);
    float a = hash(i), b = hash(i + float3(1,0,0)), c = hash(i + float3(0,1,0)), d = hash(i + float3(1,1,0));
    float e = hash(i + float3(0,0,1)), g = hash(i + float3(1,0,1)), h = hash(i + float3(0,1,1)), k = hash(i + float3(1,1,1));
    float k1 = b - a, k2 = c - a, k3 = e - a, k4 = a - b - c + d, k5 = a - c - e + h, k6 = a - b - e + g, k7 = b + c + e - a - d - g - h + k;
    float v = a + k1 * u.x + k2 * u.y + k3 * u.z + k4 * u.x * u.y + k5 * u.y * u.z + k6 * u.z * u.x + k7 * u.x * u.y * u.z;
    float3 s = du * float3(k1 + k4 * u.y + k6 * u.z + k7 * u.y * u.z, k2 + k5 * u.z + k4 * u.x + k7 * u.z * u.x, k3 + k6 * u.x + k5 * u.y + k7 * u.x * u.y);
    return float4(mul(s, t), v - 0.5) * seen;
}

// The nearest detail (m, its own): from a corner of the terrain's frame near the camera, 8192 m apart, so it neither runs out
// of digits nor moves as KSP moves the world. All its sizes go into 8192 m a multiple of 1024 times (the noise's own repeat).
float4x4 _FineTurn;     // world directions to the terrain's
float4 _FineAt;         // the world's origin from that corner
// stones half sunk in the ground, no two alike: their slope (xyz), and whether there is one here (w). Shade: how light it is, and the
// shadow at its foot; plate: how far from the edge of the cell it's in (cracks run along those).
float4 stones(float3 q, float size, float px, float many, out float shade, out float plate)
{
    shade = 0; plate = 1;
    float seen = saturate(2 - 5 * px / size);
    if (seen <= 0) return 0;
    float3 x = q / size, b = floor(x - 0.5), to0 = 0; float r0 = 9, near1 = 9, near2 = 9, tone = 0;
    for (int k = 0; k < 8; k++)
    {
        float3 c = b + float3(fmod(k, 2), fmod(floor(k * 0.5), 2), floor(k * 0.25));
        float h = hash(c + 3), g = hash(c + 71), e = hash(c + 151), m = frac(g * 13.7 + e * 5.3);
        float3 to = x - (c + 0.5 + (float3(g, e, m) - 0.5) * 0.56);
        float d = length(to);
        if (d < near1) { near2 = near1; near1 = d; } else if (d < near2) near2 = d;
        // (squashed and turned its own way, with flattened sides)
        float3 way = normalize(float3(e, m, g) - 0.5 + 0.01), sq = to + way * dot(to, way) * (0.5 + m);
        float blocky = lerp(length(sq), max(abs(sq.x), max(abs(sq.y), abs(sq.z))) * 1.25, 0.55);
        float r = h > many ? 9 : blocky / (0.17 + 0.29 * frac(h * 57.3 + g));
        if (r < r0) { r0 = r; to0 = sq; tone = frac(g * 7.1 + h * 31.7); }
    }
    plate = lerp(1, near2 - near1, seen);
    float on = smoothstep(1.02, 0.94, r0);
    shade = seen * (on * (0.55 * tone - 0.12 - 0.35 * smoothstep(0.75, 1, r0)) - (1 - on) * 0.42 * smoothstep(1.5, 1, r0));
    return float4(-to0 / max(length(to0), 1e-3) * smoothstep(0.2, 0.9, r0), 1) * on * seen;
}
float3 Close(float3 worldPos, float3 wn, float px, float face, out float worn, out float stony)
{
    float3x3 turn = (float3x3)_FineTurn;
    float3 q = mul(turn, worldPos) + _FineAt.xyz;
    static const float3x3 I = float3x3(1,0,0, 0,1,0, 0,0,1);
    float4 b0 = bump(q + 40, 8, px, I), b1 = bump(q, 4, px, I), b2 = bump(q + 11, 1, px, I), b3 = bump(q + 23, 0.25, px, I), b4 = bump(q + 5, 0.0625, px, I);
    float drift = saturate(0.45 + 1.5 * b0.w + 0.8 * b1.w + 0.5 * b2.w);            // (where dust has gathered, fewer stones)
    float s1, s2, s3, p1, p2, p3; float3 bend = float3(b2.w, b3.w, -b2.w) * 0.35;
    float4 a1 = stones(q + bend, 2, px, 0.16 + 0.34 * (1 - drift), s1, p1), a2 = stones(q + bend * 0.5 + 17, 0.5, px, 0.95 - 0.55 * drift, s2, p2), a3 = stones(q + 5, 0.125, px, 1 - 0.6 * drift, s3, p3);
    float r1 = 1 - a1.w, r2 = r1 * (1 - a2.w);
    // the baked ground cracked into plates, where there's little dust
    float split = max(smoothstep(0.024, 0.006, p1) , 0.7 * smoothstep(0.06, 0.02, p2)) * smoothstep(0.55, 0.30, drift) * saturate(2 - 9 * px / 0.5) * face * r2;
    stony = max(a1.w, max(a2.w, 0.6 * a3.w));
    worn = 0.07 * (b0.w + b1.w) + r1 * (0.10 * b2.w + 0.16 * b3.w + 0.20 * b4.w) + 0.55 * s1 + 0.5 * s2 * r1 + 0.45 * s3 * r2 - 0.26 * split + 0.04 * (drift - 0.5);
    float3 s = b0.xyz * 0.07 + b1.xyz * 0.09 + r1 * (b2.xyz * 0.16 + b3.xyz * 0.24 + b4.xyz * 0.24) + 0.18 * a1.w * (b2.xyz + b3.xyz) + a1.xyz * 0.85 + a2.xyz * 0.75 * r1 + a3.xyz * 0.6 * r2;
    s = mul(s, turn);               // (back to the world's directions: a pure turn)
    return s - wn * dot(s, wn);
}

float seen01(float px, float size) { return saturate(2 - 8 * px / size); }
// small old craters, no two alike: their slope (xyz) and how light they are (w)
float4 pits(float3 q, float size, float px, float many)
{
    float seen = saturate(2 - 6 * px / size);
    if (seen <= 0) return 0;
    float3 x = q / size, b = floor(x - 0.5); float4 sum = 0;
    for (int k = 0; k < 8; k++)
    {
        float3 c = b + float3(fmod(k, 2), fmod(floor(k * 0.5), 2), floor(k * 0.25));
        float h = hash(c + 37), g = hash(c + 113), e = hash(c + 211);
        if (h > many) continue;
        float3 to = x - (c + 0.5 + (float3(g, e, frac(g * 13.7 + e * 5.3)) - 0.5) * 0.5);
        float r = 0.14 + 0.24 * frac(h * 57.3 + g) * frac(e * 9.1 + g), d = length(to) / r, old = 0.35 + 0.65 * frac(e * 31.7 + h);
        if (d > 1.7) continue;
        // (a bowl, up to a rim, and out to nothing)
        float up = d < 1 ? 1.15 * d * smoothstep(1.0, 0.72, d) : 0, down = d < 0.86 ? 0 : smoothstep(0.86, 1.08, d) * smoothstep(1.7, 1.08, d);
        sum.xyz += to / max(length(to), 1e-3) * (up - 0.42 * down) * old;
        sum.w += old * (0.30 * smoothstep(0.72, 0.98, d) * smoothstep(1.5, 1.02, d) - 0.22 * smoothstep(0.8, 0.3, d));
    }
    return sum * seen;
}
// Between the nearest detail and the map's: broken ground, outcrops, low ridges and old craters, from tens to hundreds of
// metres. (In the planet's own frame: it's fine enough for these.)
float3 Middle(float3 p, float px, out float worn)
{
    float4 b1 = bump(p, 210, px, T1), b2 = bump(p + 61, 74, px, T2), b3 = bump(p + 17, 27, px, T1), b4 = bump(p + 5, 13, px, T2);
    float4 c1 = pits(p, 900, px, 0.55), c2 = pits(p + 333, 260, px, 0.50), c3 = pits(p + 77, 70, px, 0.42);
    // outcrops where the ground's rough
    float rough = saturate(0.5 + 1.6 * b1.w + 0.9 * b2.w), s1, s2, pl1, pl2; float3 bend = float3(b3.w, b4.w, -b3.w) * 5;
    float4 a1 = stones(p + bend, 34, px, 0.30 * rough, s1, pl1), a2 = stones(p + bend * 0.4 + 9, 8.5, px, 0.10 + 0.50 * rough, s2, pl2);
    // gullies and ledges: the edge of one of these sizes against the next
    float ledge = seen01(px, 74) * smoothstep(0.055, 0.0, abs(b1.w + 0.55 * b2.w + 0.25 * b3.w)) * rough;
    // the cracks round the nearest detail's plates, in bigger ones: seen from further off
    float bare = smoothstep(0.62, 0.36, 0.5 + 1.1 * b2.w + 0.7 * b3.w + 0.5 * b1.w);
    float split = max(smoothstep(0.050, 0.014, pl2), 0.9 * smoothstep(0.034, 0.010, pl1)) * bare * (1 - a1.w) * (1 - a2.w);
    worn = 0.08 * b1.w + 0.06 * b2.w + 0.05 * b3.w + 0.05 * b4.w + 0.5 * (c1.w + c2.w + c3.w) + 0.45 * s1 + 0.4 * s2 * (1 - a1.w) - 0.07 * ledge - 0.16 * split;
    return b1.xyz * 0.13 + b2.xyz * 0.13 + b3.xyz * 0.11 + b4.xyz * 0.09 + c1.xyz * 0.42 + c2.xyz * 0.50 + c3.xyz * 0.55 + a1.xyz * 0.60 + a2.xyz * 0.60 * (1 - a1.w);
}

// The ground here. col: brightness (r), on the KSC face (g), once a sea bed (b), molten (a).
void Ground(float3 worldPos, float3 wn, float4 col, out float3 albedo, out float3 normal, out float3 emission)
{
    // (in Kerbin's metres: all that's drawn is as big for a small moon as it is for Kerbin)
    float3 p = mul(_ToPlanet, float4(worldPos, 1)).xyz * _Unit;
    float3 dx = ddx(p), dy = ddy(p);
    float pixel = max(length(dx), length(dy));
    float from = length(p);                 // (from Kerbin's old centre)
    float3 d = p / max(from, 1);
    float face = saturate(col.g * 6 - 2.5), side = 1 - face;      // (a sharp rim between the two)

    float px = sqrt(max(length(dx), 1e-6) * max(length(dy), 1e-6)) / _Unit;      // (seen edge on, between its two sizes: else it blurs too soon)
    float blur = lerp(pixel, px * _Unit * 1.25, face);
    float big = grain(p, 2300, blur), mid = grain(p, 420, blur), small = grain(p, 95, blur), fine = grain(p, 21, blur), grit = grain(p, 5, blur);
    // finer than the planet's own frame can hold: from a near corner of it, in its own metres
    float worn = 0, stony = 0; float3 closeSlope = 0;
    if (px < 2) closeSlope = Close(worldPos, wn, px, face, worn, stony);

    float3 midSlope = 0; float midWorn = 0;
    if (face > 0.001 && px * _Unit < 220) { midSlope = Middle(p, px * _Unit, midWorn) * face * (1 - 0.8 * _Heat); midWorn *= face * (1 - 0.8 * _Heat); }

    // ---- the KSC face ----
    float cosine = dot(d, _MapC.xyz);
    float up = _MapWide > 0.5 ? max(1 + cosine, 0.3) * 0.5 : max(cosine, 0.35);
    float2 uv = float2(dot(d, _MapU.xyz), dot(d, _MapV.xyz)) / up * _MapScale + 0.5;
    float4 m = tex2D(_Map, uv);
    // its planet's own colours there (the seam where the longitudes meet: whichever way round doesn't jump)
    float3 od = mul((float3x3)_OwnTurn, d);
    float lon = atan2(od.z, od.x) * 0.15915494 * _OwnOnto.x + _OwnOnto.y, lon0 = frac(lon), lon1 = frac(lon + 0.5) - 0.5;
    float2 at = float2(fwidth(lon0) <= fwidth(lon1) + 1e-6 ? lon0 : lon1, asin(clamp(od.y, -1, 1)) * 0.31830989 * _OwnOnto.z + _OwnOnto.w);
    float3 own = tex2D(_Own, at).rgb;
    // how far (m) outside the nearest crack's edge; the edge itself broken up a little, by what's big enough to see
    float off = (0.5 - m.g) * 2 * _CrackSpan + 520 * big + 190 * mid + 60 * small + 16 * fine;
    float soft = max(pixel, 0.5) * 0.75;
    float in1 = saturate(0.5 - off / (2 * soft));                    // (as sharp as a pixel, at any distance)
    float deep = saturate(-off / 380);
    float crack = in1 * (0.42 + 0.58 * deep);
    float mapGrey = m.r * 0.6;
    float hasMap = _HasMap * face;
    float grey = lerp(col.r, mapGrey, hasMap);
    float burnt = _Scorched * col.a * (1 - _Loose);       // (craters on it: the vertices say how burnt it is instead)
    float glow = lerp(col.a * (1 - _Scorched), crack, hasMap) * (1 - _Heat * face);     // (its own cracks come as the strike's cool)
    grey = lerp(grey, 0.30 + (grey - 0.30) * 0.6, face);
    grey = lerp(grey, 0.29, 0.8 * _Heat * face);

    // ---- the broken sides ----
    float3 bumps = 0; float hollow = 0, ice = 0;
    if (side > 0.001)
    {
        float4 b1 = bump(p, 9000, pixel, T1), b2 = bump(p + 311, 2600, pixel, T2), b3 = bump(p + 97, 700, pixel, T1), b4 = bump(p, 190, pixel, T2), b5 = bump(p + 31, 48, pixel, T1), b6 = bump(p, 11, pixel, T2);
        bumps = (b1.xyz * 0.30 + b2.xyz * 0.42 + b3.xyz * 0.45 + b4.xyz * 0.42 + b5.xyz * 0.35 + b6.xyz * 0.25) * side;
        hollow = (0.5 * b1.w + 0.8 * b2.w + 0.7 * b3.w + 0.6 * b4.w + 0.5 * b5.w) * side;
        // layers, thick and thin, not quite even
        float level = from + 9000 * b1.w + 2200 * b2.w + 500 * b3.w;
        float thick = noise(float3(level / 11000, 3.5, 7.5)) - 0.5, thin = (noise(float3(level / 2300, 9.5, 1.5)) - 0.5) * saturate(2 - 4 * pixel / 2300);
        float layers = (0.90 * thick + 0.55 * thin) * (1 - _Loose);
        grey = lerp(grey, col.r * (1 + layers + 0.9 * hollow), side);
        // ice between the layers of rock, more of it further out
        float band = noise(float3(level / 26000, 5.5, 2.5)) + 0.35 * thin + 0.25 * hollow;
        ice = _Ice * (1 - _Loose * 0.5) * smoothstep(0.47, 0.55, band + 0.30 * smoothstep(3.0e5, 5.7e5, from) - 0.12);
        // the core: molten between plates
        float core = smoothstep(3.0e5, 0.75e5, from) * (1 - _Loose);
        float plates = abs(noise(p / 14000 + 5) + 0.45 * noise(p / 5200) - 0.72) * 3.2 + 0.35 * abs(b3.w);
        float molten = saturate(core * 1.7 - plates * (1.25 - 0.8 * core));
        molten = max(molten, _Heat * saturate(0.46 + 1.1 * hollow + 0.7 * b3.w + 0.5 * b4.w));        // (all of it, just torn open)
        glow = lerp(glow, lerp(molten, col.a, _Loose), side);
    }

    glow *= 1 - burnt;      // (filled in, or blown away)

    // the slopes of craters and cracks the mesh is too coarse for, coming in with distance
    float far = max(_Slope, saturate((pixel - 6) / 60)) * hasMap * (1 - 0.85 * _Heat);
    float2 s = (m.ba - 0.5) * 2 * 1.4 * far;
    // (a wide face curves away: the map's axes carried round with it)
    float3 turn = (d + _MapC.xyz) * (_MapWide / max(1 + cosine, 0.3));
    float3 slope = (_MapU.xyz - turn * dot(_MapU.xyz, d)) * s.x + (_MapV.xyz - turn * dot(_MapV.xyz, d)) * s.y + bumps + midSlope;
    slope = normalize(mul(slope, (float3x3)_ToPlanet) + 1e-9) * length(slope);
    slope -= wn * dot(slope, wn) * side;
    slope += closeSlope;
    float3 n = normalize(wn - slope);
    normal = n;

    // (on the face, nearly one colour close up, with soft patches kilometres across, lighter and darker, as the Mun has)
    float patches = 0.34 * grain(p + 900, 15000, blur) + 0.26 * grain(p + 400, 5200, blur);
    float rock = 1 + _Detail * lerp(0.35, 1, side) * (0.7 * big + 0.8 * mid + 0.9 * small + 0.9 * fine + 0.8 * grit) + worn + midWorn + patches * face;
    rock = max(rock, 0.25);
    // burnt: its own colours, faded and darkened (none so pale that it's not scorched)
    float light = dot(own, float3(0.30, 0.59, 0.11));
    own = lerp(light, own, 0.85) * 0.56;
    own *= min(1, 0.40 / max(max(own.r, max(own.g, own.b)), 1e-3)) / 0.30;
    float3 tint = lerp(_LandTint.rgb, own, _HasOwn * (1 - 0.8 * _Heat));
    // (where there was sea: none of its blue, only a much darker grey)
    tint = lerp(tint, _SeaTint.rgb, saturate(col.b * face));
    tint = lerp(tint, lerp(_SideTint.rgb, float3(1.75, 2.05, 2.30), ice), side);
    // charred: far darker than what it was, its face most of all
    float char_ = lerp(lerp(0.33, 0.45, _HasOwn), 0.65, side) * (1 - _Heat) + _Heat;
    albedo = max(grey, 0.02) * rock * tint * char_ * (1 - 0.7 * saturate(glow)) * (1 - 0.62 * burnt);
    float flicker = 0.88 + 0.12 * sin(_Time.y * 0.9 + noise(p * 0.0004) * 12.0);
    float crust = saturate(1 + 1.2 * (mid + small + fine)) * (1 - 0.7 * stony);       // (cooler, darker skin on the molten rock)
    emission = _Glow.rgb * glow * glow * _GlowPower * flicker * crust + float3(1, 0.72, 0.40) * side * (1 - _Loose) * _Heat * _Heat * glow * glow * 0.35;
}
// (for a surface shader: that normal in its own frame)
#define FFW_TANGENT(IN, n) normalize(float3(dot(WorldNormalVector(IN, float3(1, 0, 0)), n), dot(WorldNormalVector(IN, float3(0, 1, 0)), n), max(dot(WorldNormalVector(IN, float3(0, 0, 1)), n), 0.02)))
