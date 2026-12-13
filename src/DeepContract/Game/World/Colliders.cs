using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace DeepContract.Game.World
{
    /// <summary>A solid sphere the diver can't swim through (rocks, big coral heads, spires).</summary>
    public readonly struct SphereCollider
    {
        public readonly Vector3 Center;
        public readonly float Radius;
        public SphereCollider(Vector3 center, float radius) { Center = center; Radius = radius; }
    }

    /// <summary>A solid rotated box (wreck walls, decks, the basket frame).</summary>
    public readonly struct BoxCollider
    {
        public readonly Matrix World;
        public readonly Matrix Inverse;
        public readonly Vector3 HalfExtents;
        public readonly Vector3 Center;
        public readonly float BoundingRadius;

        /// <param name="world">Rotation and translation of the box centre (no scale).</param>
        public BoxCollider(Matrix world, Vector3 halfExtents)
        {
            World = world;
            Inverse = Matrix.Invert(world);
            HalfExtents = halfExtents;
            Center = world.Translation;
            BoundingRadius = halfExtents.Length();
        }

        /// <summary>Pushes a sphere out of the box. Returns the world-space push (zero if no overlap).</summary>
        public Vector3 Push(Vector3 position, float radius)
        {
            Vector3 local = Vector3.Transform(position, Inverse);
            Vector3 h = HalfExtents;
            Vector3 closest = Vector3.Clamp(local, -h, h);
            Vector3 d = local - closest;
            float distSq = d.LengthSquared();
            if (distSq > radius * radius) return Vector3.Zero;

            Vector3 pushLocal;
            if (distSq > 1e-8f)
            {
                float dist = MathF.Sqrt(distSq);
                pushLocal = d / dist * (radius - dist);
            }
            else
            {
                // Centre inside the box: leave through the nearest face.
                float px = h.X - MathF.Abs(local.X), py = h.Y - MathF.Abs(local.Y), pz = h.Z - MathF.Abs(local.Z);
                if (py <= px && py <= pz) pushLocal = new Vector3(0f, MathF.Sign(local.Y + 1e-6f) * (py + radius), 0f);
                else if (px <= pz) pushLocal = new Vector3(MathF.Sign(local.X + 1e-6f) * (px + radius), 0f, 0f);
                else pushLocal = new Vector3(0f, 0f, MathF.Sign(local.Z + 1e-6f) * (pz + radius));
            }
            return Vector3.TransformNormal(pushLocal, World);
        }
    }

    /// <summary>
    /// Uniform grid of sphere and box colliders so a collision query only checks nearby ones.
    /// Built once at world generation; queries allocate nothing.
    /// </summary>
    public sealed class ColliderGrid
    {
        private const float CellSize = 16f;
        private readonly int _cellsX, _cellsZ;
        private readonly List<SphereCollider>[] _cells;
        private readonly List<BoxCollider>[] _boxCells;

        public int Count { get; private set; }

        public ColliderGrid()
        {
            _cellsX = (int)MathF.Ceiling((WorldLayout.MaxX - WorldLayout.MinX) / CellSize);
            _cellsZ = (int)MathF.Ceiling((WorldLayout.MaxZ - WorldLayout.MinZ) / CellSize);
            _cells = new List<SphereCollider>[_cellsX * _cellsZ];
            _boxCells = new List<BoxCollider>[_cellsX * _cellsZ];
        }

        public void Add(BoxCollider c)
        {
            // Register by bounding sphere, padded so a diver next to the cell edge still finds it.
            float r = c.BoundingRadius + 1f;
            int x0 = CellX(c.Center.X - r), x1 = CellX(c.Center.X + r);
            int z0 = CellZ(c.Center.Z - r), z1 = CellZ(c.Center.Z + r);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    int i = z * _cellsX + x;
                    (_boxCells[i] ??= new List<BoxCollider>()).Add(c);
                }
            Count++;
        }

        public void Add(SphereCollider c)
        {
            // Register in every cell the sphere overlaps.
            int x0 = CellX(c.Center.X - c.Radius), x1 = CellX(c.Center.X + c.Radius);
            int z0 = CellZ(c.Center.Z - c.Radius), z1 = CellZ(c.Center.Z + c.Radius);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    int i = z * _cellsX + x;
                    (_cells[i] ??= new List<SphereCollider>()).Add(c);
                }
            Count++;
        }

        /// <summary>
        /// Pushes a sphere (the diver) out of any colliders it overlaps and removes the
        /// velocity component pointing into them. Returns true if anything was hit.
        /// </summary>
        public bool Resolve(ref Vector3 position, float radius, ref Vector3 velocity)
        {
            int cell = CellZ(position.Z) * _cellsX + CellX(position.X);
            bool hit = false;
            var boxes = _boxCells[cell];
            if (boxes != null)
            {
                for (int i = 0; i < boxes.Count; i++)
                {
                    Vector3 push = boxes[i].Push(position, radius);
                    float lenSq = push.LengthSquared();
                    if (lenSq < 1e-12f) continue;
                    position += push;
                    Vector3 n = push / MathF.Sqrt(lenSq);
                    float into = Vector3.Dot(velocity, n);
                    if (into < 0f) velocity -= n * into;
                    hit = true;
                }
            }

            var list = _cells[cell];
            if (list == null) return hit;
            for (int i = 0; i < list.Count; i++)
            {
                SphereCollider c = list[i];
                Vector3 d = position - c.Center;
                float minDist = c.Radius + radius;
                float distSq = d.LengthSquared();
                if (distSq >= minDist * minDist || distSq < 1e-8f) continue;
                float dist = MathF.Sqrt(distSq);
                Vector3 n = d / dist;
                position = c.Center + n * minDist;
                float into = Vector3.Dot(velocity, n);
                if (into < 0f) velocity -= n * into;
                hit = true;
            }
            return hit;
        }

        private int CellX(float x) => Math.Clamp((int)((x - WorldLayout.MinX) / CellSize), 0, _cellsX - 1);
        private int CellZ(float z) => Math.Clamp((int)((z - WorldLayout.MinZ) / CellSize), 0, _cellsZ - 1);
    }
}
