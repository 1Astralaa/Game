using System;
using Microsoft.Xna.Framework;
using DeepContract.Game.Creatures;

namespace DeepContract.Game.Net
{
    /// <summary>One crew slot: who's in it, and the latest state of their diver.</summary>
    public sealed class CoopPlayer
    {
        public readonly int Slot;
        public bool Active;
        /// <summary>Transport peer number (0 for yourself / unknown).</summary>
        public int Peer;
        public string Name = "";
        /// <summary>The diver as creatures see them.</summary>
        public readonly Prey Prey = new Prey();

        // Latest received state.
        public DiverFlags Flags;
        public Vector3 Position, Velocity;
        public float Yaw, Pitch;
        public float Torch;
        public float Air;
        public float Noise;
        public float ReceivedAt;
        public bool HasState;

        // Smoothed for drawing (and for creatures to chase).
        public Vector3 DrawPos;
        public float DrawYaw, DrawPitch;

        /// <summary>Seconds this diver has been dead (host: for "nobody made it back").</summary>
        public float DeadFor;

        public CoopPlayer(int slot) { Slot = slot; }

        public bool Alive => (Flags & DiverFlags.Alive) != 0;
        public bool Surfaced => (Flags & DiverFlags.Surfaced) != 0;
        public bool AtBoat => (Flags & DiverFlags.AtBoat) != 0;
        public bool OnBoat => (Flags & DiverFlags.OnBoat) != 0;

        public void Reset()
        {
            Active = false;
            Peer = 0;
            Name = "";
            Flags = DiverFlags.None;
            HasState = false;
            Prey.Alive = false;
            Prey.GrabbedBy = null;
            DeadFor = 0f;
        }

        /// <summary>Glides the drawn diver towards the latest state (extrapolating a little).</summary>
        public void Smooth(float dt, float now)
        {
            if (!HasState) return;
            float age = MathF.Min(now - ReceivedAt, 0.3f);
            Vector3 target = Position + Velocity * age;
            if (Vector3.DistanceSquared(DrawPos, target) > 64f) DrawPos = target;
            else DrawPos = Vector3.Lerp(DrawPos, target, 1f - MathF.Exp(-12f * dt));
            DrawYaw = LerpAngle(DrawYaw, Yaw, 1f - MathF.Exp(-14f * dt));
            DrawPitch += (Pitch - DrawPitch) * (1f - MathF.Exp(-14f * dt));
        }

        /// <summary>Copies the smoothed state into what creatures sense.</summary>
        public void SyncPrey()
        {
            Prey.Position = DrawPos;
            Prey.Velocity = Velocity;
            Prey.Alive = Active && HasState && Alive;
            Prey.Surfaced = Surfaced;
            Prey.Noise = Noise;
            Prey.TorchPower = Torch;
            Prey.TorchPos = DrawPos;
            Prey.TorchDir = Rendering.Camera.DirectionFrom(DrawYaw, DrawPitch);
        }

        private static float LerpAngle(float a, float b, float t)
        {
            float d = (b - a) % MathHelper.TwoPi;
            if (d > MathF.PI) d -= MathHelper.TwoPi;
            if (d < -MathF.PI) d += MathHelper.TwoPi;
            return a + d * t;
        }
    }

    /// <summary>
    /// Host side: what creatures do to a crew member on another machine. Hits, grabs and
    /// swallows are sent straight away; continuous drains and fright are added up and sent
    /// a few times a second.
    /// </summary>
    public sealed class RemotePrey : IPreyEffects
    {
        private readonly CoopPlayer _player;
        private readonly ICoopEffects _net;
        public float PendingDrain, PendingScare;
        public float FlushTimer;

        public RemotePrey(CoopPlayer player, ICoopEffects net)
        {
            _player = player;
            _net = net;
        }

        public void Hit(Creature by, float airLoss, Vector3 shove) => _net.SendHit(_player, by, airLoss, shove);
        public void Drain(Creature by, float airLoss) => PendingDrain += airLoss;
        public void Scare(float amount) => PendingScare += amount;

        public void Grab(Creature by, Vector3 anchor)
        {
            _player.Prey.GrabbedBy = by;
            _net.SendGrab(_player, by, anchor);
        }

        public void Release(Creature by)
        {
            if (_player.Prey.GrabbedBy != by) return;
            _player.Prey.GrabbedBy = null;
            _net.SendRelease(_player, by);
        }

        public void Swallow(Creature by)
        {
            if (_player.Prey.GrabbedBy != null) Release(_player.Prey.GrabbedBy);
            _player.Prey.Alive = false;
            _player.Flags &= ~DiverFlags.Alive;
            _net.SendSwallow(_player, by);
        }
    }

    /// <summary>Implemented by the game: sends creature effects to a crew member.</summary>
    public interface ICoopEffects
    {
        void SendHit(CoopPlayer p, Creature by, float air, Vector3 shove);
        void SendGrab(CoopPlayer p, Creature by, Vector3 anchor);
        void SendRelease(CoopPlayer p, Creature by);
        void SendSwallow(CoopPlayer p, Creature by);
    }
}
