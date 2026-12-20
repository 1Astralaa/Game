using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace DeepContract.Game.Rendering.Shaders
{
    /// <summary>
    /// The ocean surface: a grid that follows the camera, displaced by waves in the
    /// vertex shader; per-pixel normals from the swell plus fine ripples, Fresnel reflection,
    /// sun glint, crest scattering and foam. From below it shows
    /// a bright "Snell's window" overhead; from above it reflects the sky.
    /// </summary>
    public sealed class SurfaceEffect : GeneratedEffect
    {
        private readonly EffectParameter _surface, _under, _window, _sky, _sea, _boatInv, _dry;

        private const string Varyings = @"
vec3 vWorldPos;
";

        // Must match WaterSurface.HeightAt in C#.
        public const string WaveFunction = @"
float waveHeight(vec2 p, float t, float amp)
{
    return amp * (sin(p.x * 0.35 + t * 1.1) * 0.5 + sin(p.y * 0.27 - t * 0.9) * 0.35 + sin((p.x + p.y) * 0.6 + t * 1.7) * 0.15
        + sin(p.x * 0.11 - p.y * 0.07 + t * 0.55) * 0.6 + sin(p.y * 0.13 + p.x * 0.05 + t * 0.7) * 0.3);
}

// Small ripples on top of the swell, as a normal perturbation only (no geometry).
vec2 rippleSlope(vec2 p, float t)
{
    vec2 g = vec2(0.0);
    g += vec2(0.8, 0.6) * cos(dot(p, vec2(0.8, 0.6)) * 1.9 + t * 2.3) * 0.09;
    g += vec2(-0.5, 0.86) * cos(dot(p, vec2(-0.5, 0.86)) * 2.7 + t * 2.9) * 0.07;
    g += vec2(0.97, -0.25) * cos(dot(p, vec2(0.97, -0.25)) * 4.1 + t * 3.6) * 0.05;
    g += vec2(-0.2, -0.98) * cos(dot(p, vec2(-0.2, -0.98)) * 6.3 + t * 4.4) * 0.035;
    g += vec2(0.6, -0.8) * cos(dot(p, vec2(0.6, -0.8)) * 9.7 + t * 5.3) * 0.022;
    g += vec2(-0.9, -0.43) * cos(dot(p, vec2(-0.9, -0.43)) * 14.3 + t * 6.7) * 0.014;
    return g;
}

float seaHash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float seaNoise(vec2 p)
{
    vec2 i = floor(p), f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(seaHash(i), seaHash(i + vec2(1.0, 0.0)), f.x), mix(seaHash(i + vec2(0.0, 1.0)), seaHash(i + vec2(1.0, 1.0)), f.x), f.y);
}
";

        private const string Vertex = @"
vec4 vsMain()
{
    vec3 wp = vec3(a_pos.x + uSurface.x, 0.0, a_pos.z + uSurface.y);
    wp.y = waveHeight(wp.xz, uTime, uSurface.z);
    vWorldPos = wp;
    return vec4(wp, 1.0) * uViewProj;
}
";

        private const string Pixel = @"
void main()
{
    // No sea inside the boat's crew room (it's below the wave tops).
    vec3 bl = (vec4(vWorldPos, 1.0) * uBoatInv).xyz;
    if (bl.x > uDry.x && bl.x < uDry.y && abs(bl.z) < uDry.z) discard;
    vec3 v = vWorldPos - uCamPos;
    float dist = length(v);
    vec3 vd = v / max(dist, 0.001);

    // The swell's normal from the wave function's slope, plus ripples that fade with distance.
    vec2 p = vWorldPos.xz;
    float e = 0.15;
    float h0 = waveHeight(p, uTime, uSurface.z);
    float hx = waveHeight(p + vec2(e, 0.0), uTime, uSurface.z);
    float hz = waveHeight(p + vec2(0.0, e), uTime, uSurface.z);
    vec2 slope = vec2(hx - h0, hz - h0) / e;
    float near = 1.0 - smoothstep(25.0, 140.0, dist);
    slope += rippleSlope(p, uTime) * (0.35 + 0.65 * near);
    vec3 n = normalize(vec3(-slope.x, 1.0, -slope.y));
    float crest = clamp(h0 / max(uSurface.z, 0.01) * 0.6 + 0.4, 0.0, 1.0);

    vec3 col;
    if (uSurface.w > 0.5)
    {
        // Looking up from below: Snell's window overhead, total internal reflection outside it.
        vec3 r = refract(vd, -n, 1.33);
        float inWindow = dot(r, r) > 0.001 ? 1.0 : 0.0;
        float edge = smoothstep(0.62, 0.74, clamp(vd.y + n.x * 0.1 + n.z * 0.07, 0.0, 1.0));
        float w = max(inWindow * 0.75, edge);
        vec3 sky = uSurfWindow * (0.85 + 0.3 * clamp(r.y, 0.0, 1.0));
        float sun = inWindow * pow(max(dot(r, -uSunDir), 0.0), 40.0);
        col = mix(uSurfUnder * (0.8 + 0.35 * n.x), sky, w) + vec3(1.0, 0.97, 0.85) * sun * 0.6;
        col += uSurfWindow * pow(max(1.0 - abs(n.y), 0.0), 2.0) * 0.4 * near;
    }
    else
    {
        // From above: Fresnel between deep sea colour and a reflected sky, a sharp sun glint,
        // light scattering through the crests, and a little foam where the waves peak.
        float cosi = max(dot(-vd, n), 0.0);
        float fres = 0.02 + 0.98 * pow(1.0 - cosi, 5.0);
        vec3 rd = reflect(vd, n);
        vec3 skyRefl = mix(uSkyColor, uSkyColor * vec3(0.62, 0.78, 1.05), pow(clamp(rd.y, 0.0, 1.0), 0.5));
        vec3 deep = uSeaColor * vec3(0.55, 0.8, 0.9);
        vec3 scatter = vec3(0.05, 0.32, 0.34) * pow(crest, 2.0) * (0.4 + 0.6 * max(dot(vd, -uSunDir) * -1.0 + 0.5, 0.0));
        col = mix(deep + scatter, skyRefl, clamp(fres * 1.15, 0.0, 1.0));
        float spec = pow(max(dot(rd, -uSunDir), 0.0), 380.0) * 6.0 + pow(max(dot(rd, -uSunDir), 0.0), 30.0) * 0.18;
        col += vec3(1.0, 0.95, 0.82) * spec;
        float foam = smoothstep(0.78, 1.0, crest) * smoothstep(0.45, 0.8, seaNoise(p * 1.6 + vec2(uTime * 0.3, -uTime * 0.2)));
        col = mix(col, vec3(0.86, 0.92, 0.94), foam * 0.45 * near);
    }
    col = applyFog(col, vWorldPos) + torchScatter(vd, dist);
    fragColor = vec4(col, 1.0);
}
";

        public SurfaceEffect(GraphicsDevice device)
            : base(ShaderEffectFactory.Create(device, "Surface",
                ShaderCommon.With(
                    new UniformDecl("uSurface", UniformKind.Vec4),
                    new UniformDecl("uSurfUnder", UniformKind.Vec3),
                    new UniformDecl("uSurfWindow", UniformKind.Vec3),
                    new UniformDecl("uSkyColor", UniformKind.Vec3),
                    new UniformDecl("uSeaColor", UniformKind.Vec3),
                    new UniformDecl("uBoatInv", UniformKind.Mat4),
                    new UniformDecl("uDry", UniformKind.Vec3)),
                new[] { new AttributeDecl("a_pos", "vec4", VertexElementUsage.Position) },
                Varyings, ShaderCommon.Functions + WaveFunction, Vertex, Pixel, needsDerivatives: true))
        {
            _surface = P("uSurface");
            _under = P("uSurfUnder");
            _window = P("uSurfWindow");
            _sky = P("uSkyColor");
            _sea = P("uSeaColor");
            _boatInv = P("uBoatInv");
            _dry = P("uDry");
        }

        /// <summary>The boat's world-to-local transform: the sea isn't drawn inside its crew room.</summary>
        public Matrix BoatInverse = Matrix.Identity;

        /// <summary>Grid centre (x, z) and wave amplitude.</summary>
        public Vector3 Placement;

        protected override void OnSetFrame(FrameEnvironment env)
        {
            _surface.SetValue(new Vector4(Placement, env.Underwater ? 1f : 0f));
            _under.SetValue(env.SurfaceUnderColor);
            _window.SetValue(env.SurfaceWindowColor);
            _sky.SetValue(env.SkyHorizon);
            _sea.SetValue(env.SeaColor);
            _boatInv.SetValue(BoatInverse);
            _dry.SetValue(new Vector3(World.Boat.BelowAft, World.Boat.BelowFore, World.Boat.BelowHalf));
        }
    }

    /// <summary>
    /// Background dome around the camera: the fog gradient underwater, sky and sea above.
    /// Drawn first with depth writes off.
    /// </summary>
    public sealed class SkyEffect : GeneratedEffect
    {
        private readonly EffectParameter _sky, _zenith, _horizon, _sea;

        private const string Varyings = @"
vec3 vDir;
";

        private const string Vertex = @"
vec4 vsMain()
{
    vDir = a_pos.xyz;
    vec3 wp = uCamPos + a_pos.xyz * uSky.y;
    return vec4(wp, 1.0) * uViewProj;
}
";

        private const string Pixel = @"
void main()
{
    vec3 dir = normalize(vDir);
    vec3 col;
    if (uSky.x > 0.5)
    {
        col = fogColorFor(dir) + torchScatter(dir, 1000.0) + flareGlow(dir, 1000.0);
    }
    else if (dir.y >= 0.0)
    {
        col = mix(uSkyHorizon, uSkyZenith, pow(dir.y, 0.6));
        float sun = max(dot(dir, -uSunDir), 0.0);
        // Soft drifting clouds, flattened towards the horizon.
        vec2 cp = dir.xz / (dir.y + 0.12) * 2.2 + vec2(uTime * 0.012, uTime * 0.004);
        float c = seaNoise(cp) * 0.55 + seaNoise(cp * 2.1 + 3.7) * 0.3 + seaNoise(cp * 4.3 + 7.1) * 0.15;
        float cloud = smoothstep(0.5, 0.78, c) * smoothstep(0.0, 0.18, dir.y);
        vec3 cloudCol = mix(vec3(0.95, 0.96, 0.98), uSkyHorizon * 1.05, 0.25) * (0.85 + 0.25 * pow(sun, 4.0));
        col = mix(col, cloudCol, cloud * 0.85);
        col += vec3(1.0, 0.92, 0.75) * (pow(sun, 400.0) * 2.0 * (1.0 - cloud) + pow(sun, 12.0) * 0.25);
        // A pale haze band at the horizon.
        col = mix(col, uSkyHorizon * 1.08, (1.0 - smoothstep(0.0, 0.08, dir.y)) * 0.5);
    }
    else
    {
        col = mix(uSkyHorizon, uSeaColor, clamp(-dir.y * 6.0, 0.0, 1.0));
    }
    fragColor = vec4(col, 1.0);
}
";

        public SkyEffect(GraphicsDevice device)
            : base(ShaderEffectFactory.Create(device, "Sky",
                ShaderCommon.With(
                    new UniformDecl("uSky", UniformKind.Vec4),
                    new UniformDecl("uSkyZenith", UniformKind.Vec3),
                    new UniformDecl("uSkyHorizon", UniformKind.Vec3),
                    new UniformDecl("uSeaColor", UniformKind.Vec3)),
                new[] { new AttributeDecl("a_pos", "vec4", VertexElementUsage.Position) },
                Varyings, ShaderCommon.Functions + SurfaceEffect.WaveFunction, Vertex, Pixel))
        {
            _sky = P("uSky");
            _zenith = P("uSkyZenith");
            _horizon = P("uSkyHorizon");
            _sea = P("uSeaColor");
        }

        /// <summary>Dome radius; keep it inside the camera's far plane.</summary>
        public float Radius = 250f;

        protected override void OnSetFrame(FrameEnvironment env)
        {
            _sky.SetValue(new Vector4(env.Underwater ? 1f : 0f, Radius, 0f, 0f));
            _zenith.SetValue(env.SkyZenith);
            _horizon.SetValue(env.SkyHorizon);
            _sea.SetValue(env.SeaColor);
        }
    }
}
