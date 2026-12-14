using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DeepContract.Game.Oxygen;

namespace DeepContract.Game.Rendering
{
    /// <summary>
    /// Bubble columns for the vents near the camera: a fixed number of slots, one quad per
    /// bubble, in a single buffer. The sea has no edge, so vents move in and out of the
    /// slots as you swim. A slot's quads are only rewritten when its vent changes or its
    /// flow changes noticeably, never every frame.
    /// </summary>
    public sealed class BubbleColumns : IDisposable
    {
        public const int BubblesPerVent = 56;
        /// <summary>Most vents drawn at once (the 16-bit index limit allows 292).</summary>
        public const int Slots = 96;
        private const float FlowStep = 0.04f;
        private const float ShowRange = 150f;
        private const float HideRange = 175f;

        private AirVents _vents;
        private readonly AirVent[] _slots = new AirVent[Slots];
        private readonly VertexPositionColorTexture[] _verts;
        private readonly float[] _renderedFlow = new float[Slots];
        private readonly DynamicVertexBuffer _vb;
        private readonly IndexBuffer _ib;
        private readonly int _stride = VertexPositionColorTexture.VertexDeclaration.VertexStride;
        private int _used;
        private int _frame;

        public BubbleColumns(GraphicsDevice device, AirVents vents)
        {
            _verts = new VertexPositionColorTexture[Slots * BubblesPerVent * 4];
            var idx = new ushort[Slots * BubblesPerVent * 6];
            for (int q = 0; q < Slots * BubblesPerVent; q++)
            {
                int i = q * 6, b = q * 4;
                idx[i] = (ushort)b; idx[i + 1] = (ushort)(b + 1); idx[i + 2] = (ushort)(b + 2);
                idx[i + 3] = (ushort)b; idx[i + 4] = (ushort)(b + 2); idx[i + 5] = (ushort)(b + 3);
            }
            _vb = new DynamicVertexBuffer(device, VertexPositionColorTexture.VertexDeclaration, _verts.Length, BufferUsage.WriteOnly);
            _ib = new IndexBuffer(device, IndexElementSize.SixteenBits, idx.Length, BufferUsage.WriteOnly);
            _ib.SetData(idx);
            SetVents(vents);
        }

        /// <summary>A new dive site: empty every slot.</summary>
        public void SetVents(AirVents vents)
        {
            if (_vents != null)
                foreach (var v in _vents.Vents) v.RenderSlot = -1;
            _vents = vents;
            foreach (var v in vents.Vents) v.RenderSlot = -1;
            Array.Clear(_slots);
            _used = 0;
            _frame = 0;
        }

        private void Write(int slot)
        {
            AirVent vent = _slots[slot];
            int start = slot * BubblesPerVent * 4;
            if (vent == null)
            {
                // An empty slot: nothing visible, far out of the way.
                var hidden = new VertexPositionColorTexture(new Vector3(0f, -10000f, 0f), Color.Transparent, Vector2.Zero);
                for (int k = 0; k < BubblesPerVent * 4; k++) _verts[start + k] = hidden;
                _renderedFlow[slot] = -1f;
                return;
            }
            _renderedFlow[slot] = vent.Flow;
            byte flow = (byte)Math.Clamp((int)MathF.Round(vent.Flow * 255f), 0, 255);
            byte lure = vent.IsLure ? (byte)255 : (byte)0;
            byte height = (byte)Math.Clamp((int)(vent.Height / 64f * 255f), 1, 255);
            int salt = (int)(MathF.Abs(vent.Position.X * 7.3f + vent.Position.Z * 3.1f)) % 251;
            for (int i = 0; i < BubblesPerVent; i++)
            {
                // Seeds spread evenly 0..1 (shuffled), so flow hides bubbles evenly.
                byte seed = (byte)((i * 149 + salt * 37) % BubblesPerVent * 255 / BubblesPerVent);
                var c = new Color(seed, flow, lure, height);
                int k = start + i * 4;
                _verts[k] = new VertexPositionColorTexture(vent.Position, c, new Vector2(-1f, -1f));
                _verts[k + 1] = new VertexPositionColorTexture(vent.Position, c, new Vector2(1f, -1f));
                _verts[k + 2] = new VertexPositionColorTexture(vent.Position, c, new Vector2(1f, 1f));
                _verts[k + 3] = new VertexPositionColorTexture(vent.Position, c, new Vector2(-1f, 1f));
            }
        }

        private void Upload(int slot)
        {
            int start = slot * BubblesPerVent * 4;
            _vb.SetData(start * _stride, _verts, start, BubblesPerVent * 4, _stride);
        }

        /// <summary>Moves vents in and out of the slots (twice a second) and uploads any whose flow has drifted.</summary>
        public void Sync(Vector3 camera)
        {
            if (_frame++ % 30 == 0) Reassign(camera);
            for (int s = 0; s < _used; s++)
            {
                AirVent v = _slots[s];
                if (v == null) continue;
                float f = v.Flow;
                float old = _renderedFlow[s];
                if (MathF.Abs(f - old) < FlowStep && !(f <= 0f && old > 0f) && !(f >= 1f && old < 1f)) continue;
                Write(s);
                Upload(s);
            }
        }

        private void Reassign(Vector3 camera)
        {
            // Let go of vents that have fallen behind.
            for (int s = 0; s < _used; s++)
            {
                AirVent v = _slots[s];
                if (v == null || FlatDistSq(v.Position, camera) <= HideRange * HideRange) continue;
                v.RenderSlot = -1;
                _slots[s] = null;
                Write(s);
                Upload(s);
            }
            // Take in new ones nearby, filling the lowest free slots.
            var list = _vents.Vents;
            int free = 0;
            for (int i = 0; i < list.Count; i++)
            {
                AirVent v = list[i];
                if (v.RenderSlot >= 0 || FlatDistSq(v.Position, camera) > ShowRange * ShowRange) continue;
                while (free < Slots && _slots[free] != null) free++;
                if (free >= Slots) break;
                _slots[free] = v;
                v.RenderSlot = free;
                Write(free);
                Upload(free);
            }
            _used = 0;
            for (int s = Slots - 1; s >= 0; s--) if (_slots[s] != null) { _used = s + 1; break; }
        }

        private static float FlatDistSq(Vector3 a, Vector3 b)
        {
            float dx = a.X - b.X, dz = a.Z - b.Z;
            return dx * dx + dz * dz;
        }

        public void Draw(GraphicsDevice device)
        {
            if (_used == 0) return;
            device.SetVertexBuffer(_vb);
            device.Indices = _ib;
            device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _used * BubblesPerVent * 2);
        }

        public void Dispose()
        {
            _vb.Dispose();
            _ib.Dispose();
        }
    }
}
