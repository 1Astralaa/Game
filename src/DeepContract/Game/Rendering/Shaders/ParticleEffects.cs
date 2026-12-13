using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace DeepContract.Game.Rendering.Shaders
{
    /// <summary>
    /// Marine snow: tiny drifting specks. Positions live in a static vertex buffer and
    /// are wrapped around the camera in the vertex shader, so the CPU does no per-frame
    /// work. Specks light up in the torch beam, which also sells the beam's shape.
    /// </summary>
    public sealed class SnowEffect : GeneratedEffect
    {
        private readonly EffectParameter _camRight, _camUp, _snow;

        private const string Varyings = @"
vec2 vCorner;
vec3 vLight;
";

        private const string Vertex = @"
vec4 vsMain()
{
    float box = uSnow.x;
    float h = box * 0.5;
    vec3 seed = a_pos.xyz;
    vec3 p = seed + vec3(sin(uTime * 0.23 + seed.y * 1.7) * 0.4, -uTime * 0.06, cos(uTime * 0.19 + seed.x * 1.3) * 0.4);
    p = uCamPos + mod(p - uCamPos + h, box) - h;
    float size = uSnow.y * (0.6 + fract(seed.x * 12.9898) * 0.8);
    vec3 wp = p + (uCamRight * a_corner.x + uCamUp * a_corner.y) * size;
    float d = length(p - uCamPos);
    // Fade at the edge of the wrap box, and right in front of the lens.
    float fade = clamp(1.0 - d / h, 0.0, 1.0) * clamp((d - 0.7) / 1.3, 0.0, 1.0);
    fade *= step(p.y, -0.3);
    vec3 n = normalize(uTorchPos - p);
    vec3 light = ambientAt(p.y) * 0.9 + uSunColor * (sunAt(p.y) * 0.3) + torchLight(p, n) * 1.6 + flareLight(p, n);
    vLight = light * (fade * uSnow.z * (1.0 - torchFogAmount(d)));
    vCorner = a_corner;
    return vec4(wp, 1.0) * uViewProj;
}
";

        private const string Pixel = @"
void main()
{
    float a = clamp(1.0 - dot(vCorner, vCorner), 0.0, 1.0);
    fragColor = vec4(vLight, a);
}
";

        public SnowEffect(GraphicsDevice device)
            : base(ShaderEffectFactory.Create(device, "Snow",
                ShaderCommon.With(
                    new UniformDecl("uCamRight", UniformKind.Vec3),
                    new UniformDecl("uCamUp", UniformKind.Vec3),
                    new UniformDecl("uSnow", UniformKind.Vec4)),
                new[]
                {
                    new AttributeDecl("a_pos", "vec4", VertexElementUsage.Position),
                    new AttributeDecl("a_corner", "vec2", VertexElementUsage.TextureCoordinate),
                },
                Varyings, ShaderCommon.Functions, Vertex, Pixel))
        {
            _camRight = P("uCamRight");
            _camUp = P("uCamUp");
            _snow = P("uSnow");
        }

        /// <summary>x: wrap box size (m), y: speck size (m), z: brightness.</summary>
        public Vector4 Settings { set => _snow.SetValue(value); }

        protected override void OnSetFrame(FrameEnvironment env)
        {
            _camRight.SetValue(env.CamRight);
            _camUp.SetValue(env.CamUp);
        }
    }

    /// <summary>
    /// God rays: long additive quads hanging from the surface along the sun direction,
    /// wrapped around the camera on the GPU like the marine snow.
    /// </summary>
    public sealed class ShaftEffect : GeneratedEffect
    {
        private readonly EffectParameter _camRight, _shaft, _shaftColor;

        private const string Varyings = @"
vec2 vUV;
float vFade;
";

        private const string Vertex = @"
vec4 vsMain()
{
    float box = uShaft.x;
    float h = box * 0.5;
    float seed = a_pos.y;
    vec2 base = a_pos.xz + vec2(sin(uTime * 0.05 + seed) * 3.0, cos(uTime * 0.04 + seed * 1.3) * 3.0);
    vec2 c = uCamPos.xz + mod(base - uCamPos.xz + h, box) - h;
    float len = uShaft.y * (0.6 + fract(seed * 7.13) * 0.7);
    float v = a_corner.y;
    vec3 dir = uSunDir / max(-uSunDir.y, 0.2);
    vec3 p = vec3(c.x, 0.0, c.y) + dir * (v * len);
    vec3 right = normalize(vec3(uCamRight.x, 0.0, uCamRight.z) + vec3(0.0001, 0.0, 0.0));
    float w = uShaft.z * (0.5 + fract(seed * 3.7)) * (1.0 + v * 0.8);
    p += right * (a_corner.x * w);
    float hd = length(c - uCamPos.xz);
    vFade = clamp(1.0 - hd / h, 0.0, 1.0) * clamp((hd - 2.0) / 6.0, 0.0, 1.0) * (0.65 + 0.35 * sin(uTime * 0.7 + seed * 5.0));
    vUV = vec2(a_corner.x, v);
    return vec4(p, 1.0) * uViewProj;
}
";

        private const string Pixel = @"
void main()
{
    float a = (1.0 - abs(vUV.x)) * pow(1.0 - vUV.y, 1.5) * vFade * uShaft.w;
    fragColor = vec4(uShaftColor, a);
}
";

        public ShaftEffect(GraphicsDevice device)
            : base(ShaderEffectFactory.Create(device, "Shafts",
                ShaderCommon.With(
                    new UniformDecl("uCamRight", UniformKind.Vec3),
                    new UniformDecl("uShaft", UniformKind.Vec4),
                    new UniformDecl("uShaftColor", UniformKind.Vec3)),
                new[]
                {
                    new AttributeDecl("a_pos", "vec4", VertexElementUsage.Position),
                    new AttributeDecl("a_corner", "vec2", VertexElementUsage.TextureCoordinate),
                },
                Varyings, ShaderCommon.Functions, Vertex, Pixel))
        {
            _camRight = P("uCamRight");
            _shaft = P("uShaft");
            _shaftColor = P("uShaftColor");
        }

        /// <summary>x: wrap box (m), y: length (m), z: width (m). Intensity comes from the frame.</summary>
        public Vector3 Settings;

        protected override void OnSetFrame(FrameEnvironment env)
        {
            _camRight.SetValue(env.CamRight);
            _shaft.SetValue(new Vector4(Settings, env.ShaftIntensity));
            _shaftColor.SetValue(env.ShaftColor);
        }
    }
}
