using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace DeepContract.Game.Rendering.Shaders
{
    /// <summary>
    /// The main shader for all solid, flat-shaded geometry: seabed, rocks, coral,
    /// kelp, the boat and (later) creatures. Vertex colour alpha is reused as a
    /// "sway weight" (255 = rigid, 0 = fully swaying) so kelp and fans move in the
    /// current entirely on the GPU.
    /// </summary>
    public sealed class WorldEffect : GeneratedEffect
    {
        private readonly EffectParameter _world, _caustics, _sway, _emissive;

        private const string Varyings = @"
vec3 vWorldPos;
vec3 vNormal;
vec3 vColor;
";

        private const string Vertex = @"
vec4 vsMain()
{
    vec4 wp = a_pos * uWorld;
    float sway = 1.0 - a_color.a;
    if (sway > 0.0)
    {
        float ph = dot(wp.xz, vec2(0.11, 0.07)) - wp.y * 0.18;
        float t = uTime * uSway.y + ph;
        float s = sway * sway * uSway.x;
        wp.x += sin(t) * s;
        wp.z += cos(t * 0.83 + 1.3) * s * 0.6;
    }
    vWorldPos = wp.xyz;
    vNormal = (vec4(a_normal, 0.0) * uWorld).xyz;
    vColor = a_color.rgb;
    return wp * uViewProj;
}
";

        private const string Pixel = @"
float causticPattern(vec2 p, float t)
{
    vec2 q = p * uCaustics.y;
    float a = sin(q.x + sin(q.y * 1.7 + t) * 1.3) + sin(q.y * 1.2 + sin(q.x * 1.1 - t * 0.8) * 1.4);
    float b = sin(q.x * 0.8 - q.y * 1.3 + sin(q.x * 0.7 + t * 1.3));
    float c = 1.0 - abs(a * 0.5);
    float e = 1.0 - abs(b);
    return pow(c, 5.0) * 0.7 + pow(e, 7.0) * 0.45;
}

void main()
{
    vec3 n = normalize(vNormal);
    vec3 p = vWorldPos;
    vec3 light;
    if (uEmissive.w > 0.5)
    {
        // Indoors (the boat's cabin and crew room): even lamp light, no sun, no caustics.
        light = vec3(0.78, 0.74, 0.66) * (0.72 + 0.28 * max(n.y, 0.0) + 0.1 * abs(n.x));
    }
    else
    {
        float sun = sunAt(p.y);
        light = ambientAt(p.y) * (0.8 + 0.2 * n.y);
        light += uSunColor * (max(dot(n, -uSunDir), 0.0) * sun);
        if (p.y < 0.0)
            light += uSunColor * (causticPattern(p.xz, uTime * uCaustics.z) * uCaustics.x * sun * max(n.y, 0.0));
    }
    vec3 col = vColor * light + vColor * uEmissive.rgb;

    vec3 v = p - uCamPos;
    float d = length(v);
    vec3 dir = v / max(d, 0.001);
    col = mix(col, fogColorFor(dir), fogAmount(d));
    col += vColor * torchLight(p, n) * (1.0 - torchFogAmount(d));
    col += vColor * flareLight(p, n) * (1.0 - torchFogAmount(d));
    col += torchScatter(dir, d) + flareGlow(dir, d);
    fragColor = vec4(col, 1.0);
}
";

        public WorldEffect(GraphicsDevice device)
            : base(ShaderEffectFactory.Create(device, "World",
                ShaderCommon.With(
                    new UniformDecl("uWorld", UniformKind.Mat4),
                    new UniformDecl("uCaustics", UniformKind.Vec4),
                    new UniformDecl("uSway", UniformKind.Vec4),
                    new UniformDecl("uEmissive", UniformKind.Vec4)),
                new[]
                {
                    new AttributeDecl("a_pos", "vec4", VertexElementUsage.Position),
                    new AttributeDecl("a_normal", "vec3", VertexElementUsage.Normal),
                    new AttributeDecl("a_color", "vec4", VertexElementUsage.Color),
                },
                Varyings, ShaderCommon.Functions, Vertex, Pixel))
        {
            _world = P("uWorld");
            _caustics = P("uCaustics");
            _sway = P("uSway");
            _emissive = P("uEmissive");
            World = Matrix.Identity;
            SetSway(0.35f, 0.9f);
            SetEmissive(Vector3.Zero);
        }

        public Matrix World { set => _world.SetValue(value); }

        public void SetSway(float amplitude, float frequency) => _sway.SetValue(new Vector4(amplitude, frequency, 0f, 0f));

        /// <summary>Self-illumination as a fraction of the vertex colour (for glowing things).</summary>
        public void SetEmissive(Vector3 amount) => _emissive.SetValue(new Vector4(amount, 0f));

        /// <summary>Lights the next draws as indoors: an even lamp light, no sun or caustics.</summary>
        public void SetIndoor(bool indoor) => _emissive.SetValue(new Vector4(0f, 0f, 0f, indoor ? 1f : 0f));

        protected override void OnSetFrame(FrameEnvironment env) => _caustics.SetValue(env.Caustics);
    }
}
