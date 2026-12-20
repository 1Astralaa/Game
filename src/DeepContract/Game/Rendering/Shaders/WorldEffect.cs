using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace DeepContract.Game.Rendering.Shaders
{
    /// <summary>
    /// The main shader for all solid geometry: seabed, rocks, coral, kelp, labs, the boat
    /// and creatures. Vertex colour alpha is reused as a "sway weight" (255 = rigid, 0 =
    /// fully swaying) so kelp and fans move in the current on the GPU; alpha 250 marks a
    /// surface that glows by itself (screens, specimen tanks, lamps).
    ///
    /// Natural surfaces (terrain and props, <c>uTint.w</c> = 1) get procedural detail: grain,
    /// mottling, sand ripples and rock strata, with the normal bent to match. Creatures and
    /// man-made things are drawn without it, so creatures keep their clean low-poly look.
    /// Underwater, light loses red first, then green, with distance: far things turn blue.
    /// </summary>
    public sealed class WorldEffect : GeneratedEffect
    {
        private readonly EffectParameter _world, _caustics, _sway, _emissive, _tint;
        private Vector4 _emissiveValue;

        private const string Varyings = @"
vec3 vWorldPos;
vec3 vNormal;
vec3 vColor;
float vGlow;
";

        private const string Vertex = @"
vec4 vsMain()
{
    vec4 wp = a_pos * uWorld;
    float a = a_color.a;
    float glow = (a > 0.975 && a < 0.99) ? 1.0 : 0.0;
    float sway = glow > 0.5 ? 0.0 : 1.0 - a;
    if (sway > 0.0)
    {
        float ph = dot(wp.xz, vec2(0.11, 0.07)) - wp.y * 0.18;
        float t = uTime * uSway.y + ph;
        float s = sway * sway * uSway.x;
        wp.x += sin(t) * s + sin(t * 2.3 + ph * 1.7) * s * 0.18;
        wp.z += cos(t * 0.83 + 1.3) * s * 0.6;
    }
    vWorldPos = wp.xyz;
    vNormal = (vec4(a_normal, 0.0) * uWorld).xyz;
    vColor = a_color.rgb;
    vGlow = glow;
    return wp * uViewProj;
}
";

        private const string Pixel = @"
float hash3(vec3 p)
{
    p = fract(p * 0.3183099 + vec3(0.71, 0.113, 0.419));
    p *= 17.0;
    return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float vnoise(vec3 x)
{
    vec3 i = floor(x);
    vec3 f = fract(x);
    f = f * f * (3.0 - 2.0 * f);
    float a = hash3(i), b = hash3(i + vec3(1.0, 0.0, 0.0));
    float c = hash3(i + vec3(0.0, 1.0, 0.0)), d = hash3(i + vec3(1.0, 1.0, 0.0));
    float e = hash3(i + vec3(0.0, 0.0, 1.0)), g = hash3(i + vec3(1.0, 0.0, 1.0));
    float h = hash3(i + vec3(0.0, 1.0, 1.0)), k = hash3(i + vec3(1.0, 1.0, 1.0));
    return mix(mix(mix(a, b, f.x), mix(c, d, f.x), f.y), mix(mix(e, g, f.x), mix(h, k, f.x), f.y), f.z);
}

float detailNoise(vec3 p)
{
    return vnoise(p * 0.35) * 0.5 + vnoise(p * 1.4) * 0.3 + vnoise(p * 5.3) * 0.2;
}

// Bright, sharp-edged caustic web: two drifting interference layers multiplied together.
float causticLayer(vec2 q, float t)
{
    float a = sin(q.x + sin(q.y * 1.7 + t) * 1.3) + sin(q.y * 1.2 + sin(q.x * 1.1 - t * 0.8) * 1.4);
    float b = sin(q.x * 0.8 - q.y * 1.3 + sin(q.x * 0.7 + t * 1.3));
    return pow(1.0 - abs(a * 0.5), 4.0) * 0.65 + pow(1.0 - abs(b), 6.0) * 0.45;
}

float causticPattern(vec2 p, float t)
{
    vec2 q = p * uCaustics.y;
    float c1 = causticLayer(q, t);
    float c2 = causticLayer(q * 1.37 + vec2(3.1, 1.7), t * 1.21 + 2.0);
    return c1 * 0.55 + c1 * c2 * 1.6;
}

void main()
{
    vec3 n = normalize(vNormal);
    vec3 p = vWorldPos;
    vec3 albedo = vColor * uTint.rgb;
    float detail = uTint.w;

    if (detail > 0.0)
    {
        vec3 dp = p * 1.0;
        float d0 = detailNoise(dp);
        float dx = detailNoise(dp + vec3(0.18, 0.0, 0.0));
        float dz = detailNoise(dp + vec3(0.0, 0.0, 0.18));
        float dy = detailNoise(dp + vec3(0.0, 0.18, 0.0));
        vec3 grad = vec3(dx - d0, dy - d0, dz - d0) / 0.18;
        float up = clamp(n.y, 0.0, 1.0);
        // Sand ripples on flat ground, strata on steep rock.
        float flatness = smoothstep(0.82, 0.95, up);
        float ripple = sin(dot(p.xz, vec2(0.92, 0.39)) * 3.1 + d0 * 5.0);
        float strata = sin(p.y * 2.6 + d0 * 3.5);
        vec3 bump = grad * 0.55;
        bump.xz += vec2(0.92, 0.39) * cos(dot(p.xz, vec2(0.92, 0.39)) * 3.1 + d0 * 5.0) * 0.22 * flatness;
        bump.y += cos(p.y * 2.6 + d0 * 3.5) * 0.25 * (1.0 - flatness);
        n = normalize(n - (bump - n * dot(bump, n)) * detail);
        // Gentler on walls and hulls than on open ground.
        float mottle = mix(0.88 + 0.22 * d0, 0.78 + 0.42 * d0, flatness);
        mottle *= 1.0 + ripple * 0.05 * flatness + strata * 0.07 * (1.0 - flatness);
        // Silt settles in hollows and on top of things.
        float silt = smoothstep(0.55, 0.85, vnoise(p * 0.18)) * up * 0.25;
        albedo = mix(albedo, albedo * mottle, detail);
        albedo = mix(albedo, vec3(0.42, 0.40, 0.34), silt * detail);
    }

    vec3 light;
    float sun = sunAt(p.y);
    if (uEmissive.w > 0.5)
    {
        // Indoors (the boat's cabin and crew room): even lamp light, no sun, no caustics.
        light = vec3(0.78, 0.74, 0.66) * (0.72 + 0.28 * max(n.y, 0.0) + 0.1 * abs(n.x));
    }
    else
    {
        // Sunlight under water has already lost its reds on the way down.
        vec3 sunTint = p.y < 0.0 ? exp(-vec3(0.11, 0.035, 0.022) * depthOf(p.y)) : vec3(1.0);
        float wrap = max(dot(n, -uSunDir) * 0.8 + 0.2, 0.0);
        light = ambientAt(p.y) * (0.65 + 0.35 * (n.y * 0.5 + 0.5));
        light += uSunColor * sunTint * (wrap * sun);
        if (p.y < 0.0)
        {
            float c = causticPattern(p.xz + n.xz * 0.6, uTime * uCaustics.z);
            light += uSunColor * sunTint * (c * uCaustics.x * sun * max(n.y, 0.0));
        }
    }
    vec3 col = albedo * light + albedo * uEmissive.rgb;
    col += vColor * vGlow * (1.6 + 0.25 * sin(uTime * 2.0 + p.x * 0.7));

    vec3 v = p - uCamPos;
    float d = length(v);
    vec3 dir = v / max(d, 0.001);
    if (uFog.z > 0.5)
    {
        // Water absorbs red first: the further away, the bluer and dimmer.
        col *= exp(-vec3(0.085, 0.028, 0.018) * d * (0.6 + uFog.x * 18.0));
    }
    col = mix(col, fogColorFor(dir), fogAmount(d));
    vec3 lit = torchLight(p, n) + flareLight(p, n);
    col += albedo * lit * (1.0 - torchFogAmount(d)) * (uFog.z > 0.5 ? exp(-vec3(0.06, 0.02, 0.014) * d) : vec3(1.0));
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
                    new UniformDecl("uEmissive", UniformKind.Vec4),
                    new UniformDecl("uTint", UniformKind.Vec4)),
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
            _tint = P("uTint");
            World = Matrix.Identity;
            SetTint(Vector3.One, 0f);
            SetSway(0.35f, 0.9f);
            SetEmissive(Vector3.Zero);
        }

        public Matrix World { set => _world.SetValue(value); }

        public void SetSway(float amplitude, float frequency) => _sway.SetValue(new Vector4(amplitude, frequency, 0f, 0f));

        /// <summary>Self-illumination as a fraction of the vertex colour (for glowing things).</summary>
        public void SetEmissive(Vector3 amount)
        {
            _emissiveValue = new Vector4(amount, _emissiveValue.W);
            _emissive.SetValue(_emissiveValue);
        }

        /// <summary>Lights the next draws as indoors: an even lamp light, no sun or caustics.</summary>
        public void SetIndoor(bool indoor)
        {
            _emissiveValue = new Vector4(0f, 0f, 0f, indoor ? 1f : 0f);
            _emissive.SetValue(_emissiveValue);
        }

        /// <summary>
        /// Colour multiplier for the next draws, and how much procedural surface detail they
        /// get (1 for natural terrain and props, 0 for creatures, the boat and finds).
        /// </summary>
        public void SetTint(Vector3 tint, float detail) => _tint.SetValue(new Vector4(tint, detail));

        protected override void OnSetFrame(FrameEnvironment env) => _caustics.SetValue(env.Caustics);
    }
}
