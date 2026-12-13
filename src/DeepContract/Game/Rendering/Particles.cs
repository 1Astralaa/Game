using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DeepContract.Game.Core;
using DeepContract.Game.Rendering.Shaders;
using DeepContract.Game.World;

namespace DeepContract.Game.Rendering
{
    /// <summary>
    /// Static quad buffer shared by the GPU particle systems: each quad stores a seed
    /// position (repeated on its four corners) and its corner offset. All motion happens
    /// in the vertex shader, so drawing fewer particles just means drawing fewer quads.
    /// </summary>
    public sealed class QuadCloud : IDisposable
    {
        private readonly VertexBuffer _vb;
        private readonly IndexBuffer _ib;
        public readonly int Capacity;

        public QuadCloud(GraphicsDevice device, int count, Func<int, Vector3> seedFor, bool verticalStrip)
        {
            Capacity = count;
            var verts = new VertexPositionTexture[count * 4];
            var idx = new ushort[count * 6];
            for (int i = 0; i < count; i++)
            {
                Vector3 seed = seedFor(i);
                // Corners: x = -1..1 across; y = -1..1 (round specks) or 0..1 (top-to-bottom strips).
                float y0 = verticalStrip ? 0f : -1f;
                verts[i * 4 + 0] = new VertexPositionTexture(seed, new Vector2(-1f, y0));
                verts[i * 4 + 1] = new VertexPositionTexture(seed, new Vector2(1f, y0));
                verts[i * 4 + 2] = new VertexPositionTexture(seed, new Vector2(1f, 1f));
                verts[i * 4 + 3] = new VertexPositionTexture(seed, new Vector2(-1f, 1f));
                int v = i * 4;
                idx[i * 6 + 0] = (ushort)v; idx[i * 6 + 1] = (ushort)(v + 1); idx[i * 6 + 2] = (ushort)(v + 2);
                idx[i * 6 + 3] = (ushort)v; idx[i * 6 + 4] = (ushort)(v + 2); idx[i * 6 + 5] = (ushort)(v + 3);
            }
            _vb = new VertexBuffer(device, VertexPositionTexture.VertexDeclaration, verts.Length, BufferUsage.WriteOnly);
            _vb.SetData(verts);
            _ib = new IndexBuffer(device, IndexElementSize.SixteenBits, idx.Length, BufferUsage.WriteOnly);
            _ib.SetData(idx);
        }

        public void Draw(GraphicsDevice device, int count)
        {
            count = Math.Min(count, Capacity);
            if (count <= 0) return;
            device.SetVertexBuffer(_vb);
            device.Indices = _ib;
            device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, count * 2);
        }

        public void Dispose()
        {
            _vb.Dispose();
            _ib.Dispose();
        }
    }

    /// <summary>The camera-following ocean surface grid.</summary>
    public sealed class SurfaceGrid : IDisposable
    {
        public const int Cells = 80;
        public const float CellSize = 2.5f;
        private readonly VertexBuffer _vb;
        private readonly IndexBuffer _ib;
        private readonly int _primitives;

        public SurfaceGrid(GraphicsDevice device)
        {
            int n = Cells + 1;
            var verts = new VertexPosition[n * n];
            float half = Cells * CellSize * 0.5f;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                    verts[j * n + i] = new VertexPosition(new Vector3(i * CellSize - half, 0f, j * CellSize - half));
            var idx = new ushort[Cells * Cells * 6];
            int k = 0;
            for (int j = 0; j < Cells; j++)
                for (int i = 0; i < Cells; i++)
                {
                    ushort a = (ushort)(j * n + i), b = (ushort)(a + 1), c = (ushort)(a + n), d = (ushort)(c + 1);
                    if (((i + j) & 1) == 0) { idx[k++] = a; idx[k++] = b; idx[k++] = d; idx[k++] = a; idx[k++] = d; idx[k++] = c; }
                    else { idx[k++] = a; idx[k++] = b; idx[k++] = c; idx[k++] = b; idx[k++] = d; idx[k++] = c; }
                }
            _vb = new VertexBuffer(device, VertexPosition.VertexDeclaration, verts.Length, BufferUsage.WriteOnly);
            _vb.SetData(verts);
            _ib = new IndexBuffer(device, IndexElementSize.SixteenBits, idx.Length, BufferUsage.WriteOnly);
            _ib.SetData(idx);
            _primitives = idx.Length / 3;
        }

        public void Draw(GraphicsDevice device)
        {
            device.SetVertexBuffer(_vb);
            device.Indices = _ib;
            device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _primitives);
        }

        public void Dispose()
        {
            _vb.Dispose();
            _ib.Dispose();
        }
    }

    /// <summary>Unit sphere for the sky/fog dome.</summary>
    public sealed class Dome : IDisposable
    {
        private readonly VertexBuffer _vb;
        private readonly IndexBuffer _ib;
        private readonly int _primitives;

        public Dome(GraphicsDevice device, int slices = 16, int stacks = 10)
        {
            var verts = new VertexPosition[(slices + 1) * (stacks + 1)];
            for (int s = 0; s <= stacks; s++)
            {
                float phi = MathF.PI * s / stacks - MathHelper.PiOver2;
                for (int i = 0; i <= slices; i++)
                {
                    float theta = MathF.PI * 2f * i / slices;
                    verts[s * (slices + 1) + i] = new VertexPosition(new Vector3(
                        MathF.Cos(phi) * MathF.Cos(theta), MathF.Sin(phi), MathF.Cos(phi) * MathF.Sin(theta)));
                }
            }
            var idx = new ushort[slices * stacks * 6];
            int k = 0;
            for (int s = 0; s < stacks; s++)
                for (int i = 0; i < slices; i++)
                {
                    ushort a = (ushort)(s * (slices + 1) + i), b = (ushort)(a + 1), c = (ushort)(a + slices + 1), d = (ushort)(c + 1);
                    idx[k++] = a; idx[k++] = b; idx[k++] = d; idx[k++] = a; idx[k++] = d; idx[k++] = c;
                }
            _vb = new VertexBuffer(device, VertexPosition.VertexDeclaration, verts.Length, BufferUsage.WriteOnly);
            _vb.SetData(verts);
            _ib = new IndexBuffer(device, IndexElementSize.SixteenBits, idx.Length, BufferUsage.WriteOnly);
            _ib.SetData(idx);
            _primitives = idx.Length / 3;
        }

        public void Draw(GraphicsDevice device)
        {
            device.SetVertexBuffer(_vb);
            device.Indices = _ib;
            device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _primitives);
        }

        public void Dispose()
        {
            _vb.Dispose();
            _ib.Dispose();
        }
    }
}
