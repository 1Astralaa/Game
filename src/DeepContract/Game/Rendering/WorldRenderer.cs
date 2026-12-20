using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DeepContract.Game.Core;
using DeepContract.Game.Creatures;
using DeepContract.Game.Loot;
using DeepContract.Game.Rendering.Shaders;
using DeepContract.Game.World;

namespace DeepContract.Game.Rendering
{
    /// <summary>
    /// Draws a frame: sky/fog dome, seabed chunks (frustum- and distance-culled), the
    /// boat, the ocean surface, then additive light shafts, vent bubbles and marine snow.
    /// </summary>
    public sealed class WorldRenderer : IDisposable
    {
        private const float SnowBox = 26f;
        private const float ShaftBox = 90f;

        private readonly GraphicsDevice _device;
        private readonly WorldEffect _world;
        private readonly SnowEffect _snow;
        private readonly ShaftEffect _shafts;
        private readonly SurfaceEffect _surface;
        private readonly SkyEffect _sky;
        private readonly BubbleEffect _bubbles;
        private BubbleColumns _bubbleColumns;
        private readonly QuadCloud _snowCloud;
        private readonly QuadCloud _shaftCloud;
        private readonly SurfaceGrid _surfaceGrid;
        private readonly Dome _dome;
        private readonly Mesh[] _itemMeshes;
        private readonly Mesh _tagMesh;
        private readonly Mesh _cableMesh;
        private ItemManager _items;
        private readonly CreatureRenderer _creatureRenderer;
        private readonly AmbientRenderer _ambient;
        /// <summary>Fish, turtles, dolphins and birds (harmless; simulated here, round the camera).</summary>
        public readonly AmbientLife Life;
        private float _lastTime = -1f;
        /// <summary>The live renderer (for testing hooks).</summary>
        public static WorldRenderer Current;
        private CreatureDirector _creatures;
        private readonly BoundingFrustum _frustum = new BoundingFrustum(Matrix.Identity);

        private static readonly RasterizerState NoCull = RasterizerState.CullNone;
        private static readonly DepthStencilState DepthReadOnly = DepthStencilState.DepthRead;

        /// <summary>Chunks drawn last frame (for the debug readout).</summary>
        public int ChunksDrawn { get; private set; }

        public WorldRenderer(GraphicsDevice device, GameWorld world)
        {
            int seed = world.Seed;
            _device = device;
            _world = new WorldEffect(device);
            _snow = new SnowEffect(device);
            _shafts = new ShaftEffect(device);
            _surface = new SurfaceEffect(device);
            _sky = new SkyEffect(device);
            _bubbles = new BubbleEffect(device);
            _bubbleColumns = new BubbleColumns(device, world.Vents);
            _itemMeshes = ItemMeshes.BuildAll(device);
            _tagMesh = ItemMeshes.BuildTag(device);
            _cableMesh = ItemMeshes.BuildCable(device);
            _creatureRenderer = new CreatureRenderer(device, _world, _cableMesh);
            _ambient = new AmbientRenderer(device);
            _ambient.BuildIslands(seed, Atmosphere.Haze);
            Life = new AmbientLife(seed);
            Current = this;

            var rng = new SeededRandom(seed ^ 0x5EED);
            _snowCloud = new QuadCloud(device, QualityProfile.MaxSnowParticles,
                _ => new Vector3(rng.Range(0f, SnowBox), rng.Range(0f, SnowBox), rng.Range(0f, SnowBox)), verticalStrip: false);
            _shaftCloud = new QuadCloud(device, QualityProfile.MaxLightShafts,
                i => new Vector3(rng.Range(0f, ShaftBox), i * 1.618f, rng.Range(0f, ShaftBox)), verticalStrip: true);
            _surfaceGrid = new SurfaceGrid(device);
            _dome = new Dome(device);

            _snow.Settings = new Vector4(SnowBox, 0.035f, 1f, 0f);
            _shafts.Settings = new Vector3(ShaftBox, 55f, 1.6f);
        }

        public void SetItems(ItemManager items) => _items = items;

        /// <summary>A new dive site was built: swap the per-site GPU buffers.</summary>
        public void SetWorld(GameWorld world)
        {
            _bubbleColumns.SetVents(world.Vents);
            _ambient.BuildIslands(world.Seed, Atmosphere.Haze);
        }
        public void SetCreatures(CreatureDirector creatures) => _creatures = creatures;

        /// <summary>Co-op: the other divers to draw.</summary>
        public MateView[] Mates;
        public int CreaturesDrawn => _creatureRenderer.CreaturesDrawn;

        /// <summary>The item the diver is looking at (drawn highlighted), or null.</summary>
        public WorldItem Highlight;

        public void Draw(GameWorld world, FrameEnvironment env, Camera camera, in QualityProfile quality, float visibility)
        {
            Vector3 clear = env.Underwater ? env.FogUp * 0.7f + env.FogDown * 0.3f : env.SkyHorizon;
            _device.Clear(new Color(clear));

            // 1. Background dome (depth writes off so everything draws over it).
            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.None;
            _device.RasterizerState = NoCull;
            _sky.Radius = camera.FarPlane * 0.9f;
            _sky.SetFrame(env);
            _sky.Apply();
            _dome.Draw(_device);
            // Islands on the horizon: over the sky, under everything else (the sea hides their feet).
            _world.SetFrame(env);
            _world.SetTint(Vector3.One, 0f);
            _ambient.DrawIslands(_world, env);

            // 2. Opaque world geometry.
            _device.DepthStencilState = DepthStencilState.Default;
            _device.RasterizerState = RasterizerState.CullCounterClockwise;
            _world.SetFrame(env);
            _world.World = Matrix.Identity;
            _world.SetTint(Vector3.One, 1f);
            _world.Apply();

            _frustum.Matrix = env.ViewProj;
            // No point drawing what the fog has fully swallowed, unless the torch reaches further.
            float maxDist = MathF.Min(quality.DrawDistance, MathF.Max(visibility * 1.15f, 40f)) + 23f;
            float maxDistSq = maxDist * maxDist;
            int drawn = 0;
            var chunks = world.Chunks;
            for (int i = 0; i < chunks.Count; i++)
            {
                WorldChunk c = chunks[i];
                Vector3 d = c.Center - env.CamPos;
                d.Y = MathF.Max(0f, MathF.Abs(d.Y) - (c.Bounds.Max.Y - c.Bounds.Min.Y) * 0.5f);
                if (d.LengthSquared() > maxDistSq) continue;
                BoundingBox b = c.Bounds;
                _frustum.Contains(ref b, out ContainmentType ct);
                if (ct == ContainmentType.Disjoint) continue;
                for (int m = 0; m < c.Meshes.Count; m++)
                    c.Meshes[m].Draw(_device);
                drawn++;
            }
            ChunksDrawn = drawn;

            // Boat (its own transform; no sway, no weathering).
            _world.SetTint(Vector3.One, 0f);
            _world.World = world.Boat.World;
            _world.Apply();
            world.Boat.Mesh.Draw(_device);
            if (Vector3.DistanceSquared(world.Boat.Position, env.CamPos) < 60f * 60f)
            {
                _world.SetIndoor(true);
                _world.Apply();
                world.Boat.InteriorMesh.Draw(_device);
                _world.SetIndoor(false);
            }
            _world.World = Matrix.Identity;

            if (_items != null) DrawItems(world, env, MathF.Min(maxDist, 70f));
            // The harmless life: moved on here (it only exists round the camera), then drawn in one batch.
            float dtLife = _lastTime < 0f ? 0f : env.Time - _lastTime;
            _lastTime = env.Time;
            Life.ActiveSchools = quality.SnowParticles < 600 ? 3 : AmbientLife.MaxSchools;
            Life.Update(dtLife, env.Time, env.CamPos, env.CamPos, world.Boat.Position, world.Seabed);
            _device.RasterizerState = NoCull;
            _ambient.Draw(Life, _world, env, _frustum);
            _device.RasterizerState = RasterizerState.CullCounterClockwise;

            if (_creatures != null)
            {
                // Creature parts include thin double-sided fins and tiny fish.
                _device.RasterizerState = NoCull;
                _creatureRenderer.Draw(_creatures, env, _frustum, maxDist);
                _creatureRenderer.DrawMates(Mates, env, _frustum, maxDist);
                _device.RasterizerState = RasterizerState.CullCounterClockwise;
            }

            // 3. Ocean surface, visible from both sides.
            _device.RasterizerState = NoCull;
            float snap = SurfaceGrid.CellSize * 2f;
            _surface.BoatInverse = world.Boat.Inverse;
            _surface.Placement = new Vector3(MathF.Round(env.CamPos.X / snap) * snap, MathF.Round(env.CamPos.Z / snap) * snap, WaterSurface.WaveAmplitude);
            _surface.SetFrame(env);
            _surface.Apply();
            _surfaceGrid.Draw(_device);

            // 4. Additive effects (read depth, don't write it).
            _device.BlendState = BlendState.Additive;
            _device.DepthStencilState = DepthReadOnly;
            if (env.Underwater && env.ShaftIntensity > 0.001f)
            {
                _shafts.SetFrame(env);
                _shafts.Apply();
                _shaftCloud.Draw(_device, quality.LightShafts);
            }
            if (env.Underwater)
            {
                _bubbleColumns.Sync(env.CamPos);
                _bubbles.SetFrame(env);
                _bubbles.Apply();
                _bubbleColumns.Draw(_device);

                _snow.Settings = new Vector4(SnowBox, 0.035f, env.SnowBrightness, 0f);
                _snow.SetFrame(env);
                _snow.Apply();
                _snowCloud.Draw(_device, quality.SnowParticles);
            }

            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.Default;
            _device.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        private void DrawItems(GameWorld world, FrameEnvironment env, float maxDist)
        {
            float maxSq = maxDist * maxDist;
            var items = _items.Items;
            for (int i = 0; i < items.Count; i++)
            {
                WorldItem it = items[i];
                if (it.State != ItemState.InWorld) continue;
                if (Vector3.DistanceSquared(it.Position, env.CamPos) > maxSq) continue;
                var sphere = new BoundingSphere(it.Center, 1f);
                if (!_frustum.Intersects(sphere)) continue;
                _world.SetEmissive(it == Highlight ? new Vector3(0.35f, 0.32f, 0.2f) : Vector3.Zero);
                _world.World = it.World;
                _world.Apply();
                _itemMeshes[it.Def.Index].Draw(_device);
            }

            // The Company's salvage tags: small yellow diamonds that blink, even in the dark.
            for (int i = 0; i < items.Count; i++)
            {
                WorldItem it = items[i];
                if (it.State != ItemState.InWorld) continue;
                if (Vector3.DistanceSquared(it.Position, env.CamPos) > maxSq) continue;
                float top = it.Def.Size.Y * ItemMeshes.DisplayScale(it.Def);
                Vector3 p = it.Position + new Vector3(0f, top + 0.3f + MathF.Sin(env.Time * 1.7f + it.Id) * 0.05f, 0f);
                if (!_frustum.Intersects(new BoundingSphere(p, 0.2f))) continue;
                float blink = 0.45f + 0.55f * MathF.Max(0f, MathF.Sin(env.Time * 3f + it.Id * 1.37f));
                bool cargo = it.Def == ItemCatalog.CargoPod;
                if (cargo)
                {
                    // A lost cargo pod's beacon: bigger, higher, and a fast red-orange strobe.
                    blink = MathF.Sin(env.Time * 7f) > 0.6f ? 1.6f : 0.35f;
                    p.Y += 0.6f;
                }
                _world.SetEmissive((cargo ? new Vector3(2.2f, 0.7f, 0.25f) : new Vector3(1.6f, 1.25f, 0.4f)) * blink);
                _world.World = Matrix.CreateScale(cargo ? 2.6f : 1f) * Matrix.CreateRotationY(env.Time * 1.5f + it.Id) * Matrix.CreateTranslation(p);
                _world.Apply();
                _tagMesh.Draw(_device);
            }

            // Winch basket and its cable.
            Basket basket = _items.Basket;
            if (basket.InWater)
            {
                _world.SetEmissive(Vector3.Zero);
                _world.World = basket.World;
                _world.Apply();
                _itemMeshes[basket.Item.Def.Index].Draw(_device);

                Vector3 tip = Vector3.Transform(Basket.WinchTipLocal, world.Boat.World);
                Vector3 top = basket.Position + new Vector3(0f, basket.Item.Def.Size.Y + 0.1f, 0f);
                Vector3 d = top - tip;
                float len = d.Length();
                if (len > 0.05f)
                {
                    Vector3 dir = d / len;
                    Vector3 axis = Vector3.Cross(Vector3.Up, dir);
                    float axisLen = axis.Length();
                    Matrix rot = axisLen < 1e-4f
                        ? (dir.Y > 0f ? Matrix.Identity : Matrix.CreateRotationX(MathF.PI))
                        : Matrix.CreateFromAxisAngle(axis / axisLen, MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Up, dir), -1f, 1f)));
                    _world.World = Matrix.CreateScale(1f, len, 1f) * rot * Matrix.CreateTranslation(tip);
                    _world.Apply();
                    _cableMesh.Draw(_device);
                }
            }
            _world.SetEmissive(Vector3.Zero);
            _world.World = Matrix.Identity;
        }

        public void Dispose()
        {
            foreach (var m in _itemMeshes) m.Dispose();
            _creatureRenderer.Dispose();
            _ambient.Dispose();
            _tagMesh.Dispose();
            _cableMesh.Dispose();
            _snowCloud.Dispose();
            _shaftCloud.Dispose();
            _surfaceGrid.Dispose();
            _dome.Dispose();
            _bubbleColumns.Dispose();
            _bubbles.Effect.Dispose();
            _world.Effect.Dispose();
            _snow.Effect.Dispose();
            _shafts.Effect.Dispose();
            _surface.Effect.Dispose();
            _sky.Effect.Dispose();
        }
    }
}
