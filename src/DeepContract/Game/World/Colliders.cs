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

    /// <summary>
    /// Uniform grid of sphere colliders so a collision query only checks nearby ones.
    /// Built once at world generation; queries allocate nothing.
    /// </summary>
    public sealed class ColliderGrid
    {
        private const float CellSize = 16f;
        private readonly int _cellsX, _cellsZ;
        private readonly List<SphereCollider>[] _cells;

        public int Count { get; private set; }

        public ColliderGrid()
        {
            _cellsX = (int)MathF.Ceiling((WorldLayout.MaxX - WorldLayout.MinX) / CellSize);
            _cellsZ = (int)MathF.Ceiling((WorldLayout.MaxZ - WorldLayout.MinZ) / CellSize);
            _cells = new List<SphereCollider>[_cellsX * _cellsZ];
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
            var list = _cells[CellZ(position.Z) * _cellsX + CellX(position.X)];
            if (list == null) return false;
            bool hit = false;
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
