using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace DeepContract.Game.Rendering.Shaders
{
    /// <summary>
    /// The ocean surface: a grid that follows the camera, displaced by waves in the
    /// vertex shader and flat-shaded with screen-space derivatives. From below it shows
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
    return amp * (sin(p.x * 0.35 + t * 1.1) * 0.5 + sin(p.y * 0.27 - t * 0.9) * 0.35 + sin((p.x + p.y) * 0.6 + t * 1.7) * 0.15);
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
    vec3 n = normalize(cross(dFdx(vWorldPos), dFdy(vWorldPos)));
    if (n.y < 0.0) n = -n;
    vec3 v = vWorldPos - uCamPos;
    float dist = length(v);
    vec3 vd = v / max(dist, 0.001);
    vec3 col;
    if (uSurface.w > 0.5)
    {
        float up = clamp(vd.y, 0.0, 1.0) + n.x * 0.12 + n.z * 0.08;
        float win = smoothstep(0.6, 0.8, up);
        col = mix(uSurfUnder, uSurfWindow, win) * (0.85 + n.x * 0.5);
    }
    else
    {
        float fres = pow(1.0 - max(dot(-vd, n), 0.0), 3.0);
        col = mix(uSeaColor, uSkyColor, 0.15 + 0.65 * fres) * (0.9 + n.x * 0.3);
        float spec = pow(max(dot(reflect(vd, n), -uSunDir), 0.0), 60.0);
        col += vec3(1.0, 0.95, 0.8) * spec * 0.8;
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
        col += vec3(1.0, 0.92, 0.75) * (pow(sun, 400.0) * 2.0 + pow(sun, 12.0) * 0.25);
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
                Varyings, ShaderCommon.Functions, Vertex, Pixel))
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
