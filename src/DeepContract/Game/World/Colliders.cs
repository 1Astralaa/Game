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
    /// Sparse grid of sphere and box colliders so a collision query only checks nearby
    /// ones. The sea has no edge, so cells are kept in a dictionary; colliders are added
    /// as chunks and wrecks are built and removed again (by owner) when they unload.
    /// Queries allocate nothing.
    /// </summary>
    public sealed class ColliderGrid
    {
        private const float CellSize = 16f;

        private struct SphereEntry { public SphereCollider C; public int Owner; }
        private struct BoxEntry { public BoxCollider C; public int Owner; }

        private sealed class Cell
        {
            public readonly List<SphereEntry> Spheres = new List<SphereEntry>(8);
            public readonly List<BoxEntry> Boxes = new List<BoxEntry>(0);
        }

        private readonly Dictionary<long, Cell> _cells = new Dictionary<long, Cell>(1024);

        public int Count { get; private set; }

        /// <summary>Who the next colliders belong to (a chunk or wreck id; 0 = forever).</summary>
        public int Owner;

        public void Add(BoxCollider c)
        {
            // Register by bounding sphere, padded so a diver next to the cell edge still finds it.
            float r = c.BoundingRadius + 1f;
            int x0 = CellOf(c.Center.X - r), x1 = CellOf(c.Center.X + r);
            int z0 = CellOf(c.Center.Z - r), z1 = CellOf(c.Center.Z + r);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                    GetOrAdd(x, z).Boxes.Add(new BoxEntry { C = c, Owner = Owner });
            Count++;
        }

        public void Add(SphereCollider c)
        {
            // Register in every cell the sphere overlaps.
            int x0 = CellOf(c.Center.X - c.Radius), x1 = CellOf(c.Center.X + c.Radius);
            int z0 = CellOf(c.Center.Z - c.Radius), z1 = CellOf(c.Center.Z + c.Radius);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                    GetOrAdd(x, z).Spheres.Add(new SphereEntry { C = c, Owner = Owner });
            Count++;
        }

        /// <summary>Removes everything an owner added inside an area (its bounds, plus a margin).</summary>
        public void RemoveOwner(int owner, BoundingBox area)
        {
            int x0 = CellOf(area.Min.X - 8f), x1 = CellOf(area.Max.X + 8f);
            int z0 = CellOf(area.Min.Z - 8f), z1 = CellOf(area.Max.Z + 8f);
            for (int z = z0; z <= z1; z++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    if (!_cells.TryGetValue(WorldLayout.Key(x, z), out Cell cell)) continue;
                    var s = cell.Spheres;
                    for (int i = s.Count - 1; i >= 0; i--)
                        if (s[i].Owner == owner) { s[i] = s[s.Count - 1]; s.RemoveAt(s.Count - 1); }
                    var b = cell.Boxes;
                    for (int i = b.Count - 1; i >= 0; i--)
                        if (b[i].Owner == owner) { b[i] = b[b.Count - 1]; b.RemoveAt(b.Count - 1); }
                }
            }
        }

        public void Clear()
        {
            _cells.Clear();
            Count = 0;
        }

        /// <summary>
        /// Pushes a sphere (the diver) out of any colliders it overlaps and removes the
        /// velocity component pointing into them. Returns true if anything was hit.
        /// </summary>
        public bool Resolve(ref Vector3 position, float radius, ref Vector3 velocity)
        {
            if (!_cells.TryGetValue(WorldLayout.Key(CellOf(position.X), CellOf(position.Z)), out Cell cell)) return false;
            bool hit = false;
            var boxes = cell.Boxes;
            for (int i = 0; i < boxes.Count; i++)
            {
                Vector3 push = boxes[i].C.Push(position, radius);
                float lenSq = push.LengthSquared();
                if (lenSq < 1e-12f) continue;
                position += push;
                Vector3 n = push / MathF.Sqrt(lenSq);
                float into = Vector3.Dot(velocity, n);
                if (into < 0f) velocity -= n * into;
                hit = true;
            }

            var list = cell.Spheres;
            for (int i = 0; i < list.Count; i++)
            {
                SphereCollider c = list[i].C;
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

        private Cell GetOrAdd(int x, int z)
        {
            long key = WorldLayout.Key(x, z);
            if (!_cells.TryGetValue(key, out Cell cell)) { cell = new Cell(); _cells[key] = cell; }
            return cell;
        }

        private static int CellOf(float v) => (int)MathF.Floor(v / CellSize);
    }
}
