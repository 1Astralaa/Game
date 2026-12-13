using Microsoft.Xna.Framework.Graphics;

namespace DeepContract.Game.Rendering.Shaders
{
    /// <summary>
    /// Uniforms and GLSL helpers shared by every world-space shader: camera, fog,
    /// depth-based light falloff and the torch spotlight. Keeping one copy means
    /// terrain, particles and the water surface all fade into the same murk.
    /// </summary>
    public static class ShaderCommon
    {
        public static readonly UniformDecl[] Uniforms =
        {
            new UniformDecl("uViewProj", UniformKind.Mat4),
            new UniformDecl("uCamPos", UniformKind.Vec3),
            new UniformDecl("uTime", UniformKind.Float),
            new UniformDecl("uFogUp", UniformKind.Vec3),
            new UniformDecl("uFogDown", UniformKind.Vec3),
            new UniformDecl("uFog", UniformKind.Vec4),          // density, max, underwater, unused
            new UniformDecl("uSunDir", UniformKind.Vec3),
            new UniformDecl("uSunColor", UniformKind.Vec3),
            new UniformDecl("uAmbient", UniformKind.Vec3),
            new UniformDecl("uDepthLight", UniformKind.Vec4),
            new UniformDecl("uTorchPos", UniformKind.Vec3),
            new UniformDecl("uTorchDir", UniformKind.Vec3),
            new UniformDecl("uTorchCone", UniformKind.Vec4),
            new UniformDecl("uTorchColor", UniformKind.Vec3),
            new UniformDecl("uFlarePos", UniformKind.Vec4),     // xyz, intensity (0 = none)
            new UniformDecl("uFlareColor", UniformKind.Vec3),
        };

        public const string Functions = @"
float depthOf(float y) { return max(0.0, -y); }

vec3 fogColorFor(vec3 dir)
{
    return mix(uFogDown, uFogUp, clamp(dir.y * 0.5 + 0.5, 0.0, 1.0));
}

float fogAmount(float dist)
{
    float k = dist * uFog.x;
    return min(1.0 - exp(-k * k), uFog.y);
}

// Torch light only has to cross the water once more than ambient light does, and it's
// much brighter, so lit surfaces stay visible about twice as far as the murk allows.
float torchFogAmount(float dist)
{
    float k = dist * uFog.x * 0.5;
    return min(1.0 - exp(-k * k), uFog.y);
}

vec3 applyFog(vec3 col, vec3 worldPos)
{
    vec3 v = worldPos - uCamPos;
    float d = length(v);
    return mix(col, fogColorFor(v / max(d, 0.001)), fogAmount(d));
}

// Ambient light reaching this depth (never quite zero so silhouettes stay readable).
vec3 ambientAt(float y)
{
    return uAmbient * max(exp(-depthOf(y) / uDepthLight.y), uDepthLight.z);
}

// Fraction of sunlight reaching this depth.
float sunAt(float y)
{
    return exp(-depthOf(y) / uDepthLight.x);
}

// Diver's torch: a spotlight cone plus a little close-range spill.
vec3 torchLight(vec3 p, vec3 n)
{
    if (uTorchCone.w <= 0.0) return vec3(0.0);
    vec3 toT = uTorchPos - p;
    float d = length(toT);
    vec3 L = toT / max(d, 0.0001);
    float cone = smoothstep(uTorchCone.x, uTorchCone.y, dot(-L, uTorchDir));
    float r = d / uTorchCone.z;
    float fall = clamp(1.0 - r * r, 0.0, 1.0);
    float spill = clamp(1.0 - d / 5.0, 0.0, 1.0);
    float ndl = max(dot(n, L), 0.0) * 0.8 + 0.2;
    return uTorchColor * (uTorchCone.w * (cone * fall + spill * spill * 0.12) * ndl);
}

// The brightest burning flare: a red point light with a soft reach.
vec3 flareLight(vec3 p, vec3 n)
{
    if (uFlarePos.w <= 0.0) return vec3(0.0);
    vec3 toF = uFlarePos.xyz - p;
    float d = length(toF);
    float r = d / 16.0;
    float fall = clamp(1.0 - r * r, 0.0, 1.0);
    fall *= fall;
    float ndl = max(dot(n, toF / max(d, 0.001)), 0.0) * 0.85 + 0.15;
    return uFlareColor * (uFlarePos.w * fall * ndl);
}

// The flare's glow in the water around it, seen along a view ray.
vec3 flareGlow(vec3 dir, float dist)
{
    if (uFlarePos.w <= 0.0) return vec3(0.0);
    vec3 toF = uFlarePos.xyz - uCamPos;
    float t = clamp(dot(toF, dir), 0.0, dist);
    vec3 closest = uCamPos + dir * t;
    float m = length(uFlarePos.xyz - closest);
    return uFlareColor * (uFlarePos.w * (exp(-m * m * 0.8) * 0.35 + exp(-m * 0.35) * 0.07) * exp(-length(toF) * 0.04));
}

// Faint glow of the torch beam scattering in the water along a view ray.
vec3 torchScatter(vec3 dir, float dist)
{
    if (uTorchCone.w <= 0.0 || uFog.z < 0.5) return vec3(0.0);
    float cone = smoothstep(uTorchCone.x - 0.06, uTorchCone.y, dot(dir, uTorchDir));
    float along = 1.0 - exp(-min(dist, uTorchCone.z) * 0.09);
    return uTorchColor * (cone * along * 0.09 * uTorchCone.w);
}
";

        /// <summary>Common uniforms followed by the shader's own.</summary>
        public static UniformDecl[] With(params UniformDecl[] extra)
        {
            var all = new UniformDecl[Uniforms.Length + extra.Length];
            Uniforms.CopyTo(all, 0);
            extra.CopyTo(all, Uniforms.Length);
            return all;
        }
    }

    /// <summary>
    /// Base class for a generated effect: caches the shared parameters so pushing
    /// per-frame state allocates nothing.
    /// </summary>
    public abstract class GeneratedEffect
    {
        public readonly Effect Effect;
        private readonly EffectParameter _viewProj, _camPos, _time, _fogUp, _fogDown, _fog,
            _sunDir, _sunColor, _ambient, _depthLight, _torchPos, _torchDir, _torchCone, _torchColor, _flarePos, _flareColor;

        protected GeneratedEffect(Effect effect)
        {
            Effect = effect;
            _viewProj = P("uViewProj");
            _camPos = P("uCamPos");
            _time = P("uTime");
            _fogUp = P("uFogUp");
            _fogDown = P("uFogDown");
            _fog = P("uFog");
            _sunDir = P("uSunDir");
            _sunColor = P("uSunColor");
            _ambient = P("uAmbient");
            _depthLight = P("uDepthLight");
            _torchPos = P("uTorchPos");
            _torchDir = P("uTorchDir");
            _torchCone = P("uTorchCone");
            _torchColor = P("uTorchColor");
            _flarePos = P("uFlarePos");
            _flareColor = P("uFlareColor");
        }

        protected EffectParameter P(string name) => Effect.Parameters[name];

        /// <summary>Pushes the shared per-frame values. Call before <see cref="Apply"/>.</summary>
        public void SetFrame(FrameEnvironment env)
        {
            _viewProj?.SetValue(env.ViewProj);
            _camPos?.SetValue(env.CamPos);
            _time?.SetValue(env.Time);
            _fogUp?.SetValue(env.FogUp);
            _fogDown?.SetValue(env.FogDown);
            _fog?.SetValue(new Microsoft.Xna.Framework.Vector4(env.FogDensity, env.FogMax, env.Underwater ? 1f : 0f, 0f));
            _sunDir?.SetValue(env.SunDir);
            _sunColor?.SetValue(env.SunColor);
            _ambient?.SetValue(env.Ambient);
            _depthLight?.SetValue(env.DepthLight);
            _torchPos?.SetValue(env.TorchPos);
            _torchDir?.SetValue(env.TorchDir);
            _torchCone?.SetValue(env.TorchCone);
            _torchColor?.SetValue(env.TorchColor);
            _flarePos?.SetValue(env.FlarePos);
            _flareColor?.SetValue(env.FlareColor);
            OnSetFrame(env);
        }

        protected virtual void OnSetFrame(FrameEnvironment env) { }

        /// <summary>Applies the effect's single pass to the device.</summary>
        public void Apply() => Effect.CurrentTechnique.Passes[0].Apply();
    }
}
