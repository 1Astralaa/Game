using System;
using System.IO;
using System.Text;
using Microsoft.Xna.Framework.Graphics;

namespace DeepContract.Game.Rendering.Shaders
{
    /// <summary>Kinds of shader uniform we support. Each takes one vec4 slot, except Mat4 (four).</summary>
    public enum UniformKind { Float, Vec2, Vec3, Vec4, Mat4 }

    /// <summary>A uniform the effect exposes as an <see cref="EffectParameter"/> of the same name.</summary>
    public readonly struct UniformDecl
    {
        public readonly string Name;
        public readonly UniformKind Kind;
        public UniformDecl(string name, UniformKind kind) { Name = name; Kind = kind; }
    }

    /// <summary>A vertex attribute: its GLSL name/type and which vertex element feeds it.</summary>
    public readonly struct AttributeDecl
    {
        public readonly string Name;
        public readonly string GlslType;
        public readonly VertexElementUsage Usage;
        public readonly int UsageIndex;
        public AttributeDecl(string name, string glslType, VertexElementUsage usage, int usageIndex = 0)
        {
            Name = name; GlslType = glslType; Usage = usage; UsageIndex = usageIndex;
        }
    }

    /// <summary>
    /// Builds KNI <see cref="Effect"/>s at runtime from GLSL source, so the game needs no
    /// content pipeline. It writes the same binary layout KNI's effect compiler produces
    /// ("KNIFX" version 12), containing plain GLSL ES 1.0. KNI upgrades that to
    /// GLSL ES 3.0 itself when running on WebGL2.
    ///
    /// Conventions (matching KNI's own compiled effects):
    ///  * All uniforms live in a vec4 array: <c>vs_uniforms_vec4</c> / <c>ps_uniforms_vec4</c>.
    ///    The factory generates <c>#define</c>s so shader code can use the plain names.
    ///  * Matrices are stored as four column vectors; use <c>vec4 * Matrix</c> (row-vector,
    ///    same as XNA's <c>Vector4.Transform</c>).
    ///  * The vertex body supplies <c>vec4 vsMain()</c> returning the clip-space position;
    ///    the factory appends KNI's <c>posFixup</c> and D3D→GL depth conversion.
    ///  * The pixel body supplies <c>void main()</c> writing <c>fragColor</c>.
    /// </summary>
    public static class ShaderEffectFactory
    {
        private const int KnifxSignature = 0x46494E4B; // "KNIF" little-endian
        private const short KnifxVersion = 12;
        private const short BackendGles = 18;          // GraphicsBackend.GLES

        public static Effect Create(
            GraphicsDevice device,
            string name,
            UniformDecl[] uniforms,
            AttributeDecl[] attributes,
            string varyings,
            string sharedFunctions,
            string vertexBody,
            string pixelBody,
            bool needsDerivatives = false)
        {
            // Lay out uniforms in vec4 slots.
            int[] offsets = new int[uniforms.Length];
            int slots = 0;
            for (int i = 0; i < uniforms.Length; i++)
            {
                offsets[i] = slots;
                slots += uniforms[i].Kind == UniformKind.Mat4 ? 4 : 1;
            }
            if (slots == 0) slots = 1;

            string vs = BuildVertexSource(uniforms, offsets, slots, attributes, varyings, sharedFunctions, vertexBody);
            string ps = BuildPixelSource(uniforms, offsets, slots, varyings, sharedFunctions, pixelBody, needsDerivatives);

            byte[] blob = WriteBlob(name, uniforms, offsets, slots, attributes, vs, ps);
            return new Effect(device, blob);
        }

        private static string Defines(string arrayName, UniformDecl[] uniforms, int[] offsets)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < uniforms.Length; i++)
            {
                int o = offsets[i];
                string slot = arrayName + "[" + o + "]";
                switch (uniforms[i].Kind)
                {
                    case UniformKind.Float: sb.Append("#define ").Append(uniforms[i].Name).Append(' ').Append(slot).Append(".x\n"); break;
                    case UniformKind.Vec2: sb.Append("#define ").Append(uniforms[i].Name).Append(' ').Append(slot).Append(".xy\n"); break;
                    case UniformKind.Vec3: sb.Append("#define ").Append(uniforms[i].Name).Append(' ').Append(slot).Append(".xyz\n"); break;
                    case UniformKind.Vec4: sb.Append("#define ").Append(uniforms[i].Name).Append(' ').Append(slot).Append('\n'); break;
                    case UniformKind.Mat4:
                        sb.Append("#define ").Append(uniforms[i].Name).Append(" mat4(")
                          .Append(arrayName).Append('[').Append(o).Append("],")
                          .Append(arrayName).Append('[').Append(o + 1).Append("],")
                          .Append(arrayName).Append('[').Append(o + 2).Append("],")
                          .Append(arrayName).Append('[').Append(o + 3).Append("])\n");
                        break;
                }
            }
            return sb.ToString();
        }

        private static string BuildVertexSource(UniformDecl[] uniforms, int[] offsets, int slots,
            AttributeDecl[] attributes, string varyings, string shared, string body)
        {
            var sb = new StringBuilder();
            sb.Append("precision highp float;\n");
            sb.Append("uniform vec4 vs_uniforms_vec4[").Append(slots).Append("];\n");
            sb.Append("uniform vec4 posFixup;\n");
            sb.Append(Defines("vs_uniforms_vec4", uniforms, offsets));
            foreach (var a in attributes)
                sb.Append("attribute ").Append(a.GlslType).Append(' ').Append(a.Name).Append(";\n");
            AppendVaryings(sb, varyings);
            sb.Append(shared).Append('\n');
            sb.Append(body).Append('\n');
            sb.Append("void main()\n{\n");
            sb.Append("\tgl_Position = vsMain();\n");
            sb.Append("\tgl_Position.y = gl_Position.y * posFixup.y;\n");
            sb.Append("\tgl_Position.xy += posFixup.zw * gl_Position.ww;\n");
            sb.Append("\tgl_Position.z = gl_Position.z * 2.0 - gl_Position.w;\n");
            sb.Append("}\n");
            return sb.ToString();
        }

        private static string BuildPixelSource(UniformDecl[] uniforms, int[] offsets, int slots,
            string varyings, string shared, string body, bool needsDerivatives)
        {
            var sb = new StringBuilder();
            if (needsDerivatives)
                sb.Append("#extension GL_OES_standard_derivatives : enable\n"); // KNI strips this on WebGL2
            sb.Append("precision highp float;\n");
            sb.Append("uniform vec4 ps_uniforms_vec4[").Append(slots).Append("];\n");
            sb.Append(Defines("ps_uniforms_vec4", uniforms, offsets));
            AppendVaryings(sb, varyings);
            sb.Append("#define fragColor gl_FragColor\n");
            sb.Append(shared).Append('\n');
            sb.Append(body).Append('\n');
            return sb.ToString();
        }

        // Varyings are given one per line ("vec3 vWorldPos;"); each must start the line with
        // "varying" so KNI's GLSL 3.0 converter can rewrite it to in/out.
        private static void AppendVaryings(StringBuilder sb, string varyings)
        {
            foreach (string raw in varyings.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length > 0)
                    sb.Append("varying ").Append(line).Append('\n');
            }
        }

        private static void WritePacked(BinaryWriter w, int value) => w.Write7BitEncodedInt((value << 1) ^ (value >> 31));

        private static byte[] WriteBlob(string name, UniformDecl[] uniforms, int[] offsets, int slots,
            AttributeDecl[] attributes, string vs, string ps)
        {
            using var body = new MemoryStream();
            using (var w = new BinaryWriter(body, Encoding.UTF8, leaveOpen: true))
            {
                w.Write(true); // integers stored as floats (GL)

                // Constant buffers: 0 = vertex, 1 = pixel. Both hold every uniform.
                WritePacked(w, 2);
                foreach (string cb in new[] { "vs_uniforms_vec4", "ps_uniforms_vec4" })
                {
                    w.Write(cb);
                    WritePacked(w, slots * 16);
                    WritePacked(w, uniforms.Length);
                    for (int i = 0; i < uniforms.Length; i++)
                    {
                        WritePacked(w, i);
                        w.Write((ushort)(offsets[i] * 16));
                    }
                }

                // Shaders: 0 = vertex, 1 = pixel.
                WritePacked(w, 2);
                WriteShader(w, stage: 1, vs, constantBuffer: 0, attributes);
                WriteShader(w, stage: 0, ps, constantBuffer: 1, Array.Empty<AttributeDecl>());

                // Parameters.
                WritePacked(w, uniforms.Length);
                foreach (var u in uniforms)
                {
                    int rows, cols;
                    byte cls;
                    switch (u.Kind)
                    {
                        case UniformKind.Float: cls = 0; rows = 1; cols = 1; break;
                        case UniformKind.Vec2: cls = 1; rows = 1; cols = 2; break;
                        case UniformKind.Vec3: cls = 1; rows = 1; cols = 3; break;
                        case UniformKind.Vec4: cls = 1; rows = 1; cols = 4; break;
                        default: cls = 2; rows = 4; cols = 4; break;
                    }
                    w.Write(cls);                         // EffectParameterClass
                    w.Write((byte)EffectParameterType.Single);
                    w.Write(u.Name);
                    w.Write(string.Empty);                // semantic
                    WritePacked(w, 0);                    // annotations
                    w.Write((byte)rows);
                    w.Write((byte)cols);
                    w.Write((byte)cols);                  // actual column count
                    WritePacked(w, 0);                    // array elements
                    WritePacked(w, 0);                    // struct members
                    for (int k = 0; k < rows * cols; k++) w.Write(0f);
                }

                // One technique, one pass.
                WritePacked(w, 1);
                w.Write(name);
                WritePacked(w, 0);
                WritePacked(w, 1);
                w.Write("P0");
                WritePacked(w, 0);
                WritePacked(w, 0);   // vertex shader index
                WritePacked(w, 1);   // pixel shader index
                WritePacked(w, -1);  // no compute shader
                w.Write(false); w.Write(false); w.Write(false); // no baked render states
            }

            byte[] bodyBytes = body.ToArray();
            using var outStream = new MemoryStream();
            using (var w = new BinaryWriter(outStream))
            {
                w.Write(KnifxSignature);
                w.Write(KnifxVersion);
                w.Write((short)0);
                w.Write((short)1);                 // one backend
                w.Write(BackendGles);
                w.Write(StableHash(vs + ps));      // effect cache key
                w.Write(20);                       // offset of the body (header is 20 bytes)
                w.Write(bodyBytes.Length);
                w.Write(bodyBytes);
            }
            return outStream.ToArray();
        }

        private static void WriteShader(BinaryWriter w, byte stage, string glsl, int constantBuffer, AttributeDecl[] attributes)
        {
            byte[] code = Encoding.ASCII.GetBytes(glsl);
            w.Write(stage);
            WritePacked(w, 0); WritePacked(w, 0);  // shader version 0.0 => raw GLSL text
            w.Write(code.Length);
            w.Write(code);
            WritePacked(w, 0);                     // samplers
            WritePacked(w, 1);                     // constant buffers used
            WritePacked(w, constantBuffer);
            WritePacked(w, attributes.Length);
            foreach (var a in attributes)
            {
                w.Write(a.Name);
                w.Write((byte)a.Usage);
                WritePacked(w, a.UsageIndex);
                w.Write((short)0);
            }
        }

        // Deterministic (unlike string.GetHashCode) so the effect cache key is stable.
        private static int StableHash(string s)
        {
            unchecked
            {
                int h = (int)2166136261;
                foreach (char c in s) h = (h ^ c) * 16777619;
                return h;
            }
        }
    }
}
