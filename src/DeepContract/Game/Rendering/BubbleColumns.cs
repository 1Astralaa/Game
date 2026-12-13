using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DeepContract.Game.Oxygen;

namespace DeepContract.Game.Rendering
{
    /// <summary>
    /// One quad per bubble for every vent, in a single buffer. A vent's quads are only
    /// rewritten when its flow changes noticeably (a few times a dive), never per frame.
    /// </summary>
    public sealed class BubbleColumns : IDisposable
    {
        public const int BubblesPerVent = 56;
        private const float FlowStep = 0.04f;

        private readonly AirVents _vents;
        private readonly VertexPositionColorTexture[] _verts;
        private readonly float[] _renderedFlow;
        private readonly DynamicVertexBuffer _vb;
        private readonly IndexBuffer _ib;
        private readonly int _stride = VertexPositionColorTexture.VertexDeclaration.VertexStride;

        public BubbleColumns(GraphicsDevice device, AirVents vents)
        {
            _vents = vents;
            int count = Math.Max(1, vents.Vents.Count);
            _verts = new VertexPositionColorTexture[count * BubblesPerVent * 4];
            _renderedFlow = new float[count];
            for (int v = 0; v < vents.Vents.Count; v++)
                Write(v);

            var idx = new ushort[count * BubblesPerVent * 6];
            for (int q = 0; q < count * BubblesPerVent; q++)
            {
                int i = q * 6, b = q * 4;
                idx[i] = (ushort)b; idx[i + 1] = (ushort)(b + 1); idx[i + 2] = (ushort)(b + 2);
                idx[i + 3] = (ushort)b; idx[i + 4] = (ushort)(b + 2); idx[i + 5] = (ushort)(b + 3);
            }
            _vb = new DynamicVertexBuffer(device, VertexPositionColorTexture.VertexDeclaration, _verts.Length, BufferUsage.WriteOnly);
            _vb.SetData(_verts);
            _ib = new IndexBuffer(device, IndexElementSize.SixteenBits, idx.Length, BufferUsage.WriteOnly);
            _ib.SetData(idx);
        }

        private void Write(int v)
        {
            AirVent vent = _vents.Vents[v];
            _renderedFlow[v] = vent.Flow;
            byte flow = (byte)Math.Clamp((int)MathF.Round(vent.Flow * 255f), 0, 255);
            byte lure = vent.IsLure ? (byte)255 : (byte)0;
            byte height = (byte)Math.Clamp((int)(vent.Height / 64f * 255f), 1, 255);
            int start = v * BubblesPerVent * 4;
            for (int i = 0; i < BubblesPerVent; i++)
            {
                // Seeds spread evenly 0..1 (shuffled), so flow hides bubbles evenly.
                byte seed = (byte)((i * 149 + v * 37) % BubblesPerVent * 255 / BubblesPerVent);
                var c = new Color(seed, flow, lure, height);
                int k = start + i * 4;
                _verts[k] = new VertexPositionColorTexture(vent.Position, c, new Vector2(-1f, -1f));
                _verts[k + 1] = new VertexPositionColorTexture(vent.Position, c, new Vector2(1f, -1f));
                _verts[k + 2] = new VertexPositionColorTexture(vent.Position, c, new Vector2(1f, 1f));
                _verts[k + 3] = new VertexPositionColorTexture(vent.Position, c, new Vector2(-1f, 1f));
            }
        }

        /// <summary>Uploads any vent whose flow has drifted from what's on the GPU.</summary>
        public void Sync()
        {
            for (int v = 0; v < _vents.Vents.Count; v++)
            {
                float f = _vents.Vents[v].Flow;
                float old = _renderedFlow[v];
                if (MathF.Abs(f - old) < FlowStep && !(f <= 0f && old > 0f) && !(f >= 1f && old < 1f)) continue;
                Write(v);
                int start = v * BubblesPerVent * 4;
                _vb.SetData(start * _stride, _verts, start, BubblesPerVent * 4, _stride);
            }
        }

        public void Draw(GraphicsDevice device)
        {
            if (_vents.Vents.Count == 0) return;
            device.SetVertexBuffer(_vb);
            device.Indices = _ib;
            device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _vents.Vents.Count * BubblesPerVent * 2);
        }

        public void Dispose()
        {
            _vb.Dispose();
            _ib.Dispose();
        }
    }
}
