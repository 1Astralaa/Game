using System;
using Microsoft.Xna.Framework;
using DeepContract.Game.World;

namespace DeepContract.Game.Rendering
{
    /// <summary>Reusable low-poly primitives, added to a <see cref="MeshBuilder"/> in its current transform.</summary>
    public static class Shapes
    {
        private static readonly Vector3[] IcoVerts;
        private static readonly int[] IcoFaces =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
            1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
            4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };

        static Shapes()
        {
            float t = (1f + MathF.Sqrt(5f)) / 2f;
            IcoVerts = new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < IcoVerts.Length; i++) IcoVerts[i] = Vector3.Normalize(IcoVerts[i]);
        }

        /// <summary>
        /// A lumpy icosahedron of radius ~1 (scale with the builder transform). Each corner is
        /// pushed in or out randomly; faces get slightly varied colours.
        /// </summary>
        public static void Blob(MeshBuilder b, ref SeededRandom rng, Color color, float lumpiness, float colorJitter = 0.12f)
        {
            Span<Vector3> v = stackalloc Vector3[12];
            for (int i = 0; i < 12; i++)
                v[i] = IcoVerts[i] * (1f + rng.Range(-lumpiness, lumpiness));
            for (int f = 0; f < IcoFaces.Length; f += 3)
            {
                // Icosahedron face list above is CCW when viewed from outside.
                Color c = MeshBuilder.Shade(color, 1f + rng.Range(-colorJitter, colorJitter));
                b.AddTriangle(v[IcoFaces[f]], v[IcoFaces[f + 1]], v[IcoFaces[f + 2]], c);
            }
        }

        /// <summary>
        /// A tapered prism between two points (stalks, branches, posts). Sides only, plus a cap
        /// at the top end if requested.
        /// </summary>
        public static void Prism(MeshBuilder b, Vector3 from, Vector3 to, float radiusFrom, float radiusTo, int sides,
            Color color, float swayFrom = 0f, float swayTo = 0f, bool capTop = false, float twist = 0f)
        {
            Vector3 axis = to - from;
            float len = axis.Length();
            if (len < 1e-4f) return;
            axis /= len;
            Vector3 helper = MathF.Abs(axis.Y) < 0.95f ? Vector3.Up : Vector3.Right;
            Vector3 u = Vector3.Normalize(Vector3.Cross(axis, helper));
            Vector3 w = Vector3.Cross(axis, u);

            Span<Vector3> ring0 = stackalloc Vector3[8];
            Span<Vector3> ring1 = stackalloc Vector3[8];
            sides = Math.Clamp(sides, 3, 8);
            for (int i = 0; i < sides; i++)
            {
                float a = i * MathF.PI * 2f / sides + twist;
                Vector3 dir = u * MathF.Cos(a) + w * MathF.Sin(a);
                ring0[i] = from + dir * radiusFrom;
                ring1[i] = to + dir * radiusTo;
            }
            for (int i = 0; i < sides; i++)
            {
                int n = (i + 1) % sides;
                Color c = MeshBuilder.Shade(color, 0.85f + 0.15f * MathF.Cos(i * 2.1f));
                // Counter-clockwise seen from outside, so the face normal points outward.
                b.AddQuad(ring0[i], ring0[n], ring1[n], ring1[i], c, swayFrom, swayTo);
            }
            if (capTop)
            {
                for (int i = 1; i < sides - 1; i++)
                    b.AddTriangle(ring1[0], ring1[i], ring1[i + 1], color, swayTo, swayTo, swayTo);
            }
        }

        /// <summary>Thin flat blade from base along a direction (seagrass, kelp leaves), both sides.</summary>
        public static void Blade(MeshBuilder b, Vector3 basePos, Vector3 dir, Vector3 side, float length, float width,
            Color color, float swayBase, float swayTip)
        {
            Vector3 mid = basePos + dir * (length * 0.45f);
            Vector3 tip = basePos + dir * length;
            Vector3 hw = side * (width * 0.5f);
            float swayMid = (swayBase + swayTip) * 0.5f;
            b.AddTriangle(basePos - hw * 0.4f, mid - hw, mid + hw, color, swayBase, swayMid, swayMid);
            b.AddTriangle(basePos - hw * 0.4f, mid + hw, basePos + hw * 0.4f, color, swayBase, swayMid, swayBase);
            b.AddTriangle(mid - hw, tip, mid + hw, color, swayMid, swayTip, swayMid);
            // Back faces.
            b.AddTriangle(basePos - hw * 0.4f, mid + hw, mid - hw, color, swayBase, swayMid, swayMid);
            b.AddTriangle(basePos - hw * 0.4f, basePos + hw * 0.4f, mid + hw, color, swayBase, swayBase, swayMid);
            b.AddTriangle(mid - hw, mid + hw, tip, color, swayMid, swayMid, swayTip);
        }
    }
}
