using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DeepContract.Game.Core;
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
        private readonly BubbleColumns _bubbleColumns;
        private readonly QuadCloud _snowCloud;
        private readonly QuadCloud _shaftCloud;
        private readonly SurfaceGrid _surfaceGrid;
        private readonly Dome _dome;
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

            // 2. Opaque world geometry.
            _device.DepthStencilState = DepthStencilState.Default;
            _device.RasterizerState = RasterizerState.CullCounterClockwise;
            _world.SetFrame(env);
            _world.World = Matrix.Identity;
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

            // Boat (its own transform; no sway).
            _world.World = world.Boat.World;
            _world.Apply();
            world.Boat.Mesh.Draw(_device);
            _world.World = Matrix.Identity;

            // 3. Ocean surface, visible from both sides.
            _device.RasterizerState = NoCull;
            float snap = SurfaceGrid.CellSize * 2f;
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
                _bubbleColumns.Sync();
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

        public void Dispose()
        {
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
