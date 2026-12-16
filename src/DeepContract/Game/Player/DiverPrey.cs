using System;
using Microsoft.Xna.Framework;
using DeepContract.Game.Company;
using DeepContract.Game.Core;
using DeepContract.Game.Creatures;
using DeepContract.Game.Oxygen;

namespace DeepContract.Game.Player
{
    /// <summary>
    /// The local diver as creatures see them, and what their attacks do: knock air out
    /// of the tank, shove, frighten, grab and (in one case) swallow.
    /// </summary>
    public sealed class DiverPrey : IPreyEffects
    {
        public readonly Prey Prey = new Prey();
        private readonly DiverController _diver;
        private readonly OxygenSystem _oxygen;
        private readonly GameStateService _state;

        /// <summary>Game time of the last creature attack (for the HUD flash and death memo).</summary>
        public float LastHurtAt = -100f;
        /// <summary>Game time of the last swarm nibble.</summary>
        public float LastDrainAt = -100f;
        private float _time;
        private float _lastToastAt = -100f;
        /// <summary>Told which kind of creature just hurt or grabbed us (for the bestiary).</summary>
        public Action<CreatureKind> Met;

        public DiverPrey(DiverController diver, OxygenSystem oxygen, GameStateService state)
        {
            _diver = diver;
            _oxygen = oxygen;
            _state = state;
            Prey.Effects = this;
        }

        /// <summary>Copies the diver's current state into what creatures sense.</summary>
        public void Sync(float time, bool alive, float noise, float torchPower, Vector3 torchPos, Vector3 torchDir)
        {
            _time = time;
            Prey.Position = _diver.Position;
            Prey.Velocity = _diver.Velocity;
            Prey.Alive = alive;
            Prey.Surfaced = _diver.Surfaced;
            Prey.Noise = noise;
            Prey.TorchPower = torchPower;
            Prey.TorchPos = torchPos;
            Prey.TorchDir = torchDir;
            if (!alive && Prey.GrabbedBy != null) Release(Prey.GrabbedBy);
        }

        /// <summary>True if a creature hurt us recently enough to blame it for drowning.</summary>
        public bool RecentlyAttacked(float window) => _time - MathF.Max(LastHurtAt, LastDrainAt) < window;

        private void Toast(string text, bool urgent = true)
        {
            if (_time - _lastToastAt < 3f) return;
            _lastToastAt = _time;
            _state.ShowToast(text, urgent);
        }

        public void Hit(Creature by, float airLoss, Vector3 shove)
        {
            if (by != null) Met?.Invoke(by.Def.Kind);
            if (_oxygen.Dead) return;
            _oxygen.Damage(airLoss);
            _oxygen.Scare(0.5f);
            _diver.Velocity += shove;
            LastHurtAt = _time;
            Toast(by?.Def.Kind switch
            {
                CreatureKind.HullCrawler => Memos.Clawed,
                CreatureKind.SiltRay => Memos.RayStung,
                CreatureKind.GlassEel => Memos.EelBit,
                CreatureKind.LureClam => Memos.ClamSnapped,
                CreatureKind.Watcher => Memos.WatcherTouched,
                _ => Memos.Bitten,
            });
        }

        public void Drain(Creature by, float airLoss)
        {
            if (by != null) Met?.Invoke(by.Def.Kind);
            if (_oxygen.Dead) return;
            _oxygen.Damage(airLoss);
            LastDrainAt = _time;
            Toast(by?.Def.Kind == CreatureKind.DriftBell ? Memos.BellStung : Memos.Swarmed);
        }

        public void Scare(float amount) => _oxygen.Scare(amount);

        public void Grab(Creature by, Vector3 anchor)
        {
            if (by != null) Met?.Invoke(by.Def.Kind);
            Prey.GrabbedBy = by;
            _diver.GrabAnchor = anchor;
            LastHurtAt = _time;
            _lastToastAt = -100f;
            Toast(Memos.Grabbed);
        }

        public void Release(Creature by)
        {
            if (Prey.GrabbedBy != by) return;
            Prey.GrabbedBy = null;
            _diver.GrabAnchor = null;
        }

        public void Swallow(Creature by)
        {
            if (by != null) Met?.Invoke(by.Def.Kind);
            if (Prey.GrabbedBy != null) Release(Prey.GrabbedBy);
            _oxygen.Kill(DeathCause.Eaten);
        }
    }
}
