using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace DeepContract.Game.Rendering
{
    /// <summary>
    /// Builds flat-shaded low-poly meshes. Every triangle gets its own three vertices
    /// sharing one face normal, which gives the faceted look without textures.
    /// Used at load time only (allocates); the result is uploaded to GPU buffers.
    ///
    /// Winding: give triangles counter-clockwise as seen from the front (normal =
    /// right-hand-rule cross product). Indices are emitted reversed because XNA treats
    /// clockwise as front-facing.
    ///
    /// Sway: 0 = rigid, 1 = moves fully with the current (stored in vertex colour alpha).
    /// </summary>
    public sealed class MeshBuilder
    {
        /// <summary>Maximum vertices per mesh with 16-bit indices.</summary>
        public const int MaxVertices = 65535;

        private readonly List<VertexPositionNormalColor> _vertices = new List<VertexPositionNormalColor>();
        private readonly List<ushort> _indices = new List<ushort>();

        /// <summary>Optional transform applied to every position added (props are built in local space).</summary>
        public Matrix Transform = Matrix.Identity;

        public int VertexCount => _vertices.Count;
        public bool IsEmpty => _vertices.Count == 0;

        public void Clear()
        {
            _vertices.Clear();
            _indices.Clear();
            Transform = Matrix.Identity;
        }

        /// <summary>Adds a triangle, counter-clockwise from the front.</summary>
        public void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Color color, float swayA = 0f, float swayB = 0f, float swayC = 0f)
        {
            a = Vector3.Transform(a, Transform);
            b = Vector3.Transform(b, Transform);
            c = Vector3.Transform(c, Transform);
            AddWorldTriangle(a, b, c, color, swayA, swayB, swayC);
        }

        /// <summary>Adds a triangle with positions already in world space.</summary>
        public void AddWorldTriangle(Vector3 a, Vector3 b, Vector3 c, Color color, float swayA = 0f, float swayB = 0f, float swayC = 0f)
        {
            Vector3 cross = Vector3.Cross(b - a, c - a);
            float len = cross.Length();
            if (len < 1e-8f) return; // degenerate
            Vector3 normal = cross / len;

            int start = _vertices.Count;
            if (start + 3 > MaxVertices)
                throw new InvalidOperationException("Mesh too large for 16-bit indices; split it.");
            _vertices.Add(new VertexPositionNormalColor(a, normal, WithSway(color, swayA)));
            _vertices.Add(new VertexPositionNormalColor(b, normal, WithSway(color, swayB)));
            _vertices.Add(new VertexPositionNormalColor(c, normal, WithSway(color, swayC)));
            _indices.Add((ushort)start);
            _indices.Add((ushort)(start + 2));
            _indices.Add((ushort)(start + 1));
        }

        /// <summary>
        /// Adds a smooth-shaded triangle with its own normal and colour at each corner
        /// (terrain): counter-clockwise from above.
        /// </summary>
        public void AddSmoothTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Color ca, Color cb, Color cc)
        {
            int start = _vertices.Count;
            if (start + 3 > MaxVertices)
                throw new InvalidOperationException("Mesh too large for 16-bit indices; split it.");
            _vertices.Add(new VertexPositionNormalColor(a, na, ca));
            _vertices.Add(new VertexPositionNormalColor(b, nb, cb));
            _vertices.Add(new VertexPositionNormalColor(c, nc, cc));
            if (Vector3.Cross(b - a, c - a).Y >= 0f)
            {
                _indices.Add((ushort)start);
                _indices.Add((ushort)(start + 2));
                _indices.Add((ushort)(start + 1));
            }
            else
            {
                _indices.Add((ushort)start);
                _indices.Add((ushort)(start + 1));
                _indices.Add((ushort)(start + 2));
            }
        }

        /// <summary>
        /// Rounds off everything added since <paramref name="start"/>: bends each vertex's
        /// normal towards the direction out from <paramref name="centre"/> (in world space), so
        /// rocks and boulders shade like weathered stone rather than cut gems.
        /// <paramref name="squash"/> flattens the bend vertically for wide, low shapes.
        /// </summary>
        public void RoundNormals(int start, Vector3 centre, float amount, float squash = 1f)
        {
            for (int i = start; i < _vertices.Count; i++)
            {
                var v = _vertices[i];
                Vector3 r = v.Position - centre;
                r.Y *= squash;
                float len = r.Length();
                if (len < 1e-4f) continue;
                Vector3 n = Vector3.Normalize(Vector3.Lerp(v.Normal, r / len, amount));
                _vertices[i] = new VertexPositionNormalColor(v.Position, n, v.Color);
            }
        }

        /// <summary>Adds a triangle whose normal is forced to point upward (terrain).</summary>
        public void AddWorldTriangleUp(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            if (Vector3.Cross(b - a, c - a).Y < 0f)
                AddWorldTriangle(a, c, b, color);
            else
                AddWorldTriangle(a, b, c, color);
        }

        /// <summary>Adds a quad a-b-c-d (counter-clockwise from the front) as two triangles.</summary>
        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, float swayAB = 0f, float swayCD = 0f)
        {
            AddTriangle(a, b, c, color, swayAB, swayAB, swayCD);
            AddTriangle(a, c, d, color, swayAB, swayCD, swayCD);
        }

        /// <summary>Adds both faces of a thin quad (leaves, blades, fans).</summary>
        public void AddDoubleQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, float swayAB = 0f, float swayCD = 0f)
        {
            AddQuad(a, b, c, d, color, swayAB, swayCD);
            AddQuad(a, d, c, b, color, swayAB, swayCD);
        }

        /// <summary>Adds an axis-aligned box with a separate colour per face (+X,-X,+Y,-Y,+Z,-Z).</summary>
        public void AddBox(Vector3 center, Vector3 size, Color[] faceColors)
        {
            Vector3 h = size * 0.5f;
            Vector3 p000 = center + new Vector3(-h.X, -h.Y, -h.Z);
            Vector3 p001 = center + new Vector3(-h.X, -h.Y, h.Z);
            Vector3 p010 = center + new Vector3(-h.X, h.Y, -h.Z);
            Vector3 p011 = center + new Vector3(-h.X, h.Y, h.Z);
            Vector3 p100 = center + new Vector3(h.X, -h.Y, -h.Z);
            Vector3 p101 = center + new Vector3(h.X, -h.Y, h.Z);
            Vector3 p110 = center + new Vector3(h.X, h.Y, -h.Z);
            Vector3 p111 = center + new Vector3(h.X, h.Y, h.Z);

            AddQuad(p101, p100, p110, p111, faceColors[0]); // +X
            AddQuad(p000, p001, p011, p010, faceColors[1]); // -X
            AddQuad(p011, p111, p110, p010, faceColors[2]); // +Y
            AddQuad(p000, p100, p101, p001, faceColors[3]); // -Y
            AddQuad(p001, p101, p111, p011, faceColors[4]); // +Z
            AddQuad(p100, p000, p010, p110, faceColors[5]); // -Z
        }

        /// <summary>Adds a box in one colour, lightly shaded per face so edges read.</summary>
        public void AddBox(Vector3 center, Vector3 size, Color color)
        {
            AddBox(center, size, new[]
            {
                Shade(color, 0.92f), Shade(color, 0.92f), color, Shade(color, 0.7f), Shade(color, 0.85f), Shade(color, 0.85f),
            });
        }

        /// <summary>Box spanning two corners (handy for planks and beams).</summary>
        public void AddBoxFromTo(Vector3 min, Vector3 max, Color color) => AddBox((min + max) * 0.5f, max - min, color);

        /// <summary>Uploads the mesh into static GPU buffers.</summary>
        // Reused upload buffers: terrain chunks are built while you swim, so building one
        // shouldn't leave megabytes of garbage behind.
        private VertexPositionNormalColor[] _vertexScratch = Array.Empty<VertexPositionNormalColor>();
        private ushort[] _indexScratch = Array.Empty<ushort>();

        public Mesh Build(GraphicsDevice device)
        {
            int vc = _vertices.Count, ic = _indices.Count;
            if (_vertexScratch.Length < vc) _vertexScratch = new VertexPositionNormalColor[Math.Max(vc, _vertexScratch.Length * 2)];
            if (_indexScratch.Length < ic) _indexScratch = new ushort[Math.Max(ic, _indexScratch.Length * 2)];
            _vertices.CopyTo(_vertexScratch);
            _indices.CopyTo(_indexScratch);
            var vb = new VertexBuffer(device, VertexPositionNormalColor.VertexDeclaration, vc, BufferUsage.WriteOnly);
            vb.SetData(_vertexScratch, 0, vc);
            var ib = new IndexBuffer(device, IndexElementSize.SixteenBits, ic, BufferUsage.WriteOnly);
            ib.SetData(_indexScratch, 0, ic);
            return new Mesh(vb, ib, ic / 3);
        }

        /// <summary>The mesh so far as a plain triangle list (three vertices per triangle), for
        /// templates that are transformed on the CPU and drawn in one batch (see AmbientRenderer).</summary>
        public VertexPositionNormalColor[] ToTriangleList()
        {
            var list = new VertexPositionNormalColor[_indices.Count];
            for (int i = 0; i < _indices.Count; i++) list[i] = _vertices[_indices[i]];
            return list;
        }

        public static Color Shade(Color c, float k) =>
            new Color((int)Math.Clamp(c.R * k, 0, 255), (int)Math.Clamp(c.G * k, 0, 255), (int)Math.Clamp(c.B * k, 0, 255), c.A);

        /// <summary>Vertex alpha that marks a glowing surface (screens, specimen tanks, warning lamps).</summary>
        public const byte GlowAlpha = 250;

        /// <summary>A colour that glows by itself in the dark (rigid; it can't also sway).</summary>
        public static Color Glowing(Color c) { c.A = GlowAlpha; return c; }

        private static Color WithSway(Color c, float sway)
        {
            if (sway <= 0f && c.A == GlowAlpha) return c;
            c.A = (byte)(255 - (int)(Math.Clamp(sway, 0f, 1f) * 255f));
            return c;
        }
    }

    /// <summary>A GPU-resident mesh: vertex buffer, index buffer and triangle count.</summary>
    public sealed class Mesh : IDisposable
    {
        public readonly VertexBuffer Vertices;
        public readonly IndexBuffer Indices;
        public readonly int PrimitiveCount;

        public Mesh(VertexBuffer vertices, IndexBuffer indices, int primitiveCount)
        {
            Vertices = vertices;
            Indices = indices;
            PrimitiveCount = primitiveCount;
        }

        public void Draw(GraphicsDevice device)
        {
            device.SetVertexBuffer(Vertices);
            device.Indices = Indices;
            device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, PrimitiveCount);
        }

        public void Dispose()
        {
            Vertices.Dispose();
            Indices.Dispose();
        }
    }
}
