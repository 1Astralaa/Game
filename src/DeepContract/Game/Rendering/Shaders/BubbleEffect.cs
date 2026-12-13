using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace DeepContract.Game.Rendering.Shaders
{
    /// <summary>
    /// Bubble columns rising from air vents. Each bubble is a camera-facing quad whose
    /// rise, wobble and growth are worked out in the vertex shader from a static seed,
    /// so the CPU only touches the buffer when a vent's flow changes.
    ///
    /// Per-vertex colour carries: r = bubble seed (0..1), g = vent flow, b = lure flag,
    /// a = column height / 64 m.
    /// </summary>
    public sealed class BubbleEffect : GeneratedEffect
    {
        private readonly EffectParameter _camRight, _camUp;

        private const string Varyings = @"
vec2 vCorner;
vec3 vLight;
";

        private const string Vertex = @"
vec4 vsMain()
{
    vec3 base = a_pos.xyz;
    float s = a_color.r;
    float flow = a_color.g;
    float lure = a_color.b;
    float height = max(a_color.a * 64.0, 1.0);

    // Real bubbles race up unevenly and wobble; lure bubbles drift up slow and orderly.
    float rise = mix(mix(1.2, 2.0, fract(s * 37.31)), 0.55, lure);
    float ph = fract(uTime * rise / height + fract(s * 91.7) + lure * s);
    float y = ph * height;
    float wob = mix(0.22, 0.04, lure) * (0.3 + ph);
    float spread = mix(0.35, 0.08, lure) * ph;
    vec2 off = vec2(sin(uTime * 2.3 + s * 40.0), cos(uTime * 2.7 + s * 53.0)) * wob
             + (vec2(fract(s * 13.1), fract(s * 17.9)) - 0.5) * 2.0 * spread;
    vec3 p = base + vec3(off.x, y, off.y);

    // Fewer bubbles as the vent runs dry: bubble s only shows while flow > s.
    float visible = step(s, flow + 0.001) * step(0.002, flow);
    float size = (0.04 + fract(s * 7.7) * 0.07) * (1.0 + ph * 1.6) * visible;
    vec3 wp = p + (uCamRight * a_corner.x + uCamUp * a_corner.y) * size;

    float d = length(p - uCamPos);
    float fade = clamp(ph * 10.0, 0.0, 1.0) * clamp((1.0 - ph) * 5.0, 0.0, 1.0);
    fade *= step(p.y, -0.15) * clamp((d - 0.35) / 0.6, 0.0, 1.0);

    vec3 n = normalize(uTorchPos - p);
    vec3 lit = (ambientAt(p.y) * 1.8 + uSunColor * (sunAt(p.y) * 0.6)) * (1.0 - fogAmount(d))
             + (torchLight(p, n) * 1.4 + flareLight(p, n)) * (1.0 - torchFogAmount(d));
    // Lures glow, faintly and steadily, which is exactly why they're tempting in the dark.
    vec3 glow = vec3(0.55, 0.85, 0.8) * (0.5 + 0.1 * sin(uTime * 1.3 + s * 6.0)) * (1.0 - torchFogAmount(d) * 0.6);
    vLight = (lit + glow * lure) * fade;
    vCorner = a_corner;
    return vec4(wp, 1.0) * uViewProj;
}
";

        // A bright rim, a see-through middle and a little highlight: reads as a bubble.
        private const string Pixel = @"
void main()
{
    float r2 = dot(vCorner, vCorner);
    if (r2 > 1.0) discard;
    float rim = smoothstep(0.45, 0.95, r2);
    vec2 h = vCorner - vec2(-0.35, 0.38);
    float hi = clamp(1.0 - dot(h, h) * 9.0, 0.0, 1.0);
    float a = rim * 0.85 + 0.12 + hi * 0.9;
    fragColor = vec4(vLight, a);
}
";

        public BubbleEffect(GraphicsDevice device)
            : base(ShaderEffectFactory.Create(device, "Bubbles",
                ShaderCommon.With(
                    new UniformDecl("uCamRight", UniformKind.Vec3),
                    new UniformDecl("uCamUp", UniformKind.Vec3)),
                new[]
                {
                    new AttributeDecl("a_pos", "vec4", VertexElementUsage.Position),
                    new AttributeDecl("a_color", "vec4", VertexElementUsage.Color),
                    new AttributeDecl("a_corner", "vec2", VertexElementUsage.TextureCoordinate),
                },
                Varyings, ShaderCommon.Functions, Vertex, Pixel))
        {
            _camRight = P("uCamRight");
            _camUp = P("uCamUp");
        }

        protected override void OnSetFrame(FrameEnvironment env)
        {
            _camRight.SetValue(env.CamRight);
            _camUp.SetValue(env.CamUp);
        }
    }
}
