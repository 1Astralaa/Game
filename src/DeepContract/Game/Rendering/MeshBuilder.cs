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
    /// </summary>
    public sealed class MeshBuilder
    {
        private readonly List<VertexPositionNormalColor> _vertices = new List<VertexPositionNormalColor>();
        private readonly List<ushort> _indices = new List<ushort>();

        public int VertexCount => _vertices.Count;

        /// <summary>
        /// Adds a triangle wound counter-clockwise when seen from the front, so the
        /// face normal is the right-hand-rule cross product (pointing outward).
        /// Indices are emitted reversed because XNA treats clockwise as front-facing
        /// (default RasterizerState.CullCounterClockwise).
        /// </summary>
        public void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            Vector3 normal = Vector3.Normalize(Vector3.Cross(b - a, c - a));
            int start = _vertices.Count;
            if (start + 3 > ushort.MaxValue)
                throw new InvalidOperationException("Mesh too large for 16-bit indices; split it.");
            _vertices.Add(new VertexPositionNormalColor(a, normal, color));
            _vertices.Add(new VertexPositionNormalColor(b, normal, color));
            _vertices.Add(new VertexPositionNormalColor(c, normal, color));
            _indices.Add((ushort)start);
            _indices.Add((ushort)(start + 2));
            _indices.Add((ushort)(start + 1));
        }

        /// <summary>Adds a quad a-b-c-d (counter-clockwise from the front) as two triangles.</summary>
        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            AddTriangle(a, b, c, color);
            AddTriangle(a, c, d, color);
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

        /// <summary>Uploads the mesh into static GPU buffers.</summary>
        public Mesh Build(GraphicsDevice device)
        {
            var vb = new VertexBuffer(device, VertexPositionNormalColor.VertexDeclaration, _vertices.Count, BufferUsage.WriteOnly);
            vb.SetData(_vertices.ToArray());
            var ib = new IndexBuffer(device, IndexElementSize.SixteenBits, _indices.Count, BufferUsage.WriteOnly);
            ib.SetData(_indices.ToArray());
            return new Mesh(vb, ib, _indices.Count / 3);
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
