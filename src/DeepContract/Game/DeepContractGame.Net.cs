using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using DeepContract.Game.Company;
using DeepContract.Game.Core;
using DeepContract.Game.Creatures;
using DeepContract.Game.Loot;
using DeepContract.Game.Net;
using DeepContract.Game.Oxygen;
using DeepContract.Game.Rendering;
using DeepContract.Game.World;

namespace DeepContract.Game
{
    /// <summary>
    /// Co-op (1–4 divers). The host's browser is the authority: it runs the creatures, the
    /// clock, the money and every item, and sends a snapshot ten times a second. Each crew
    /// member flies their own diver locally and sends its state to the host fifteen times a
    /// second; everything else they do (picking up, handing in, buying, harpoon shots) is a
    /// request the host applies and then tells everyone about.
    /// </summary>
    public sealed partial class DeepContractGame : ISalvageNet, ICoopEffects
    {
        private CoopRole _role;
        private int _mySlot;
        private readonly CoopPlayer[] _players = { new CoopPlayer(0), new CoopPlayer(1), new CoopPlayer(2), new CoopPlayer(3) };
        private readonly Prey[] _allPrey = new Prey[NetConst.MaxPlayers];
        /// <summary>Which creatures the last snapshot included (scratch, so reading one allocates nothing).</summary>
        private readonly bool[] _sentCreature = new bool[4096];
        private readonly RemotePrey[] _remotePrey = new RemotePrey[NetConst.MaxPlayers];
        private readonly MsgWriter _w = new MsgWriter(64 * 1024);
        private readonly MsgReader _r = new MsgReader(64 * 1024);
        private readonly int[] _idScratch = new int[64];

        private int _hostPeer;
        private bool _welcomed;
        private float _joinTimer, _helloTimer, _stateTimer, _snapshotTimer, _itemsTimer;
        private int _creatureSeed;
        private float _allDeadFor;
        private int _ownedMask = -1;
        private float _hourFromHost = -1f;

        // The last shift report / review, re-sent to anyone who joins while it's showing.
        private readonly byte[] _screenMsg = new byte[8192];
        private int _screenLen;

        // Items a crew member just let go of, so a snapshot from before the host heard about
        // it doesn't put them straight back in their hands.
        private readonly int[] _releasedId = new int[16];
        private readonly float[] _releasedAt = new float[16];
        private int _releasedNext;
        private int _pendingPick = -1;
        private float _pendingPickAt;
        private readonly Func<int, bool> _recentlyReleased;

        // Spectating (dead in co-op).
        private bool _spectating;
        private int _spectateSlot = -1;
        private float _viewTorchPower;
        private Vector3 _viewTorchDir = Vector3.Forward;
        private readonly MateView[] _mates = new MateView[NetConst.MaxPlayers];

        private bool Coop => _role != CoopRole.None;
        private bool IsHost => _role == CoopRole.Host;
        private bool IsClient => _role == CoopRole.Client;
        /// <summary>This machine decides what happens (single player or the co-op host).</summary>
        public bool Authority => _role != CoopRole.Client;

        private string MyName
        {
            get
            {
                string n = CleanName(_state.Settings.PlayerName);
                return n.Length > 0 ? n : "Diver";
            }
        }

        // ---------- Set-up ----------

        private void InitCoop()
        {
            for (int i = 0; i < NetConst.MaxPlayers; i++)
                _remotePrey[i] = new RemotePrey(_players[i], this);
            SetMySlot(0);
        }

        private void SetMySlot(int slot)
        {
            _mySlot = slot;
            _salvage.MySlot = slot;
            _state.MySlot = slot;
            for (int i = 0; i < NetConst.MaxPlayers; i++)
            {
                _allPrey[i] = i == slot ? _prey.Prey : _players[i].Prey;
                _players[i].Prey.Effects = IsHost && i != slot ? _remotePrey[i] : null;
                if (i != slot && !_players[i].Active) _players[i].Prey.Alive = false;
            }
        }

        private static string CleanName(string name)
        {
            name = (name ?? "").Trim();
            var sb = new System.Text.StringBuilder(name.Length);
            foreach (char c in name)
                if (!char.IsControl(c) && c != '<' && c != '>') sb.Append(c);
            name = sb.ToString().Trim();
            return name.Length > 16 ? name.Substring(0, 16) : name;
        }

        private static string MakeCode()
        {
            // No 0/O, 1/I/L: codes get read out loud.
            const string alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
            var rng = new Random();
            var c = new char[6];
            for (int i = 0; i < c.Length; i++) c[i] = alphabet[rng.Next(alphabet.Length)];
            return new string(c);
        }

        private static string NormalizeCode(string code)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char ch in (code ?? "").ToUpperInvariant())
                if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            return sb.ToString();
        }

        // ---------- Starting, joining, leaving ----------

        private void HostSession()
        {
            if (Coop) return;
            string code = MakeCode();
            NetBridge.Open(code);
            _role = CoopRole.Host;
            foreach (var p in _players) p.Reset();
            SetMySlot(0);
            _players[0].Active = true;
            _players[0].Name = MyName;
            _salvage.Net = this;
            _screenLen = 0;
            _state.Coop = true;
            _state.CoopHost = true;
            _state.CoopFailed = false;
            _state.RoomCode = code;
            _state.CoopStatus = "Waiting for your crew. Share the code.";
            _state.MenuNotice = "";
            _state.Phase = GamePhase.Lobby;
            PublishRoster();
            Console.WriteLine($"[coop] hosting room {code}{(NetBridge.IsLocal() ? " (local test transport)" : "")}");
        }

        private void JoinSession(string rawCode)
        {
            if (Coop) return;
            string code = NormalizeCode(rawCode);
            if (code.Length != 6)
            {
                _state.MenuNotice = "Room codes are 6 letters and numbers.";
                return;
            }
            NetBridge.Open(code);
            _role = CoopRole.Client;
            foreach (var p in _players) p.Reset();
            SetMySlot(0);
            _welcomed = false;
            _joinTimer = 0f;
            _helloTimer = 0.5f;
            _hostPeer = 0;
            _salvage.Net = this;
            _state.Coop = true;
            _state.CoopHost = false;
            _state.CoopFailed = false;
            _state.RoomCode = code;
            _state.CoopStatus = "Looking for the host…";
            _state.MenuNotice = "";
            _state.Phase = GamePhase.Lobby;
            PublishRoster();
            Console.WriteLine($"[coop] joining room {code}");
        }

        /// <summary>Leaves the room (the host takes everyone with them) and goes back to the title screen.</summary>
        private void LeaveSession(string reason, bool failed = false)
        {
            if (!Coop) return;
            if (IsHost)
            {
                _w.Begin(MsgType.SessionEnd).Str("The host ended the session.");
                Broadcast();
            }
            NetBridge.Close();
            if (_prey.Prey.GrabbedBy != null) _prey.Release(_prey.Prey.GrabbedBy);
            bool wasClient = IsClient;
            _role = CoopRole.None;
            foreach (var p in _players) p.Reset();
            SetMySlot(0);
            _salvage.Net = null;
            _spectating = false;
            _state.Spectating = false;
            _state.Coop = false;
            _state.CoopHost = false;
            _state.RoomCode = "";
            _state.CoopFailed = failed;
            PublishRoster();
            if (wasClient)
            {
                // The run belonged to the host: put your own save back behind the title screen.
                _salvage.ResetRun();
                _save = _state.Store?.LoadRun();
                if (_save != null) ApplySaveToRun(_save);
            }
            QuitToMenu();
            _state.MenuNotice = reason ?? "";
        }

        // ---------- Receiving ----------

        /// <summary>Handles connection events and every message that has arrived. Runs at the start of each frame.</summary>
        private readonly int[] _leaves = new int[16];
        private int _leaveCount;

        private void PumpNet(float dt)
        {
            if (!Coop) { _leaveCount = 0; return; }
            if (IsHost)
            {
                // A room that never opened (e.g. no secure context) would otherwise wait forever.
                _helloTimer -= dt;
                if (_helloTimer <= 0f)
                {
                    _helloTimer = 1f;
                    if (NetBridge.Status() == "failed")
                    {
                        LeaveSession("Couldn't open a room: " + NetBridge.Error(), failed: true);
                        return;
                    }
                }
            }
            if (IsClient && !_welcomed)
            {
                _joinTimer += dt;
                _helloTimer -= dt;
                if (_helloTimer <= 0f)
                {
                    _helloTimer = 1f;
                    SendHello(0);
                    if (NetBridge.Status() == "failed")
                    {
                        LeaveSession("Couldn't open a connection: " + NetBridge.Error(), failed: true);
                        return;
                    }
                }
                if (_joinTimer > NetConst.JoinTimeout)
                {
                    LeaveSession("Couldn't find a host with that code. Check the code, and that the host is still in the lobby. Some networks (school, office, some mobile data) block peer-to-peer games.", failed: true);
                    return;
                }
            }

            // Joins first, then messages, then leaves: a peer's last words (e.g. "the host ended
            // the session") arrive before the notice that it has gone.
            while (NetBridge.EventCount() > 0 && _leaveCount < _leaves.Length)
            {
                string ev = NetBridge.PollEvent();
                int colon = ev.IndexOf(':');
                if (colon < 0 || !int.TryParse(ev.AsSpan(colon + 1), out int peer)) continue;
                if (ev.StartsWith("join")) OnPeerJoined(peer);
                else _leaves[_leaveCount++] = peer;
            }

            for (int n = 0; n < 512 && Coop; n++)
            {
                // While a dive site is being built, leave the rest queued until it's ready.
                if (_afterLoad != null) return;
                int len = NetBridge.Poll(_r.Buffer);
                if (len == 0) break;
                if (len < 0) continue;
                _r.Reset(len);
                int from = NetBridge.LastPeer();
                var type = (MsgType)_r.U8();
                try
                {
                    if (IsHost) HostReceive(type, from);
                    else ClientReceive(type, from);
                }
                catch (Exception e)
                {
                    Console.WriteLine($"[coop] bad {type} message: {e.Message}");
                }
            }

            for (int i = 0; i < _leaveCount && Coop; i++) OnPeerLeft(_leaves[i]);
            _leaveCount = 0;
        }

        private void OnPeerJoined(int peer)
        {
            if (IsClient && !_welcomed) SendHello(peer);
        }

        private void OnPeerLeft(int peer)
        {
            if (IsHost)
            {
                int slot = SlotOfPeer(peer);
                if (slot >= 0) PlayerLeft(slot);
            }
            else if (_welcomed && peer == _hostPeer)
            {
                LeaveSession("Lost contact with the host. They may have closed the game, or the connection dropped.");
            }
        }

        private int SlotOfPeer(int peer)
        {
            for (int i = 0; i < NetConst.MaxPlayers; i++)
                if (i != _mySlot && _players[i].Active && _players[i].Peer == peer) return i;
            return -1;
        }

        // ---------- Host ----------

        private void HostReceive(MsgType type, int peer)
        {
            if (type == MsgType.Hello) { OnHello(peer); return; }
            int slot = SlotOfPeer(peer);
            if (slot < 0) return;
            CoopPlayer p = _players[slot];
            switch (type)
            {
                case MsgType.PlayerState:
                    ReadPlayerState(p);
                    break;
                case MsgType.ReqPickUp:
                    _salvage.HostPickUp(slot, _r.I32());
                    break;
                case MsgType.ReqDrop:
                {
                    int id = _r.I32();
                    Vector3 at = _r.Vec3();
                    float yaw = _r.F32(), charge = _r.F32();
                    if (at == Vector3.Zero) at = p.DrawPos;
                    _salvage.HostDrop(slot, id, at, yaw, charge);
                    break;
                }
                case MsgType.ReqDeposit:
                    _salvage.HostDeposit(slot, ReadIds(), p.Name + ": ");
                    break;
                case MsgType.ReqConsume:
                    _salvage.HostConsume(slot, _r.I32());
                    break;
                case MsgType.ReqBuy:
                {
                    int index = _r.U8();
                    bool free = _r.Bool();
                    string reply = _salvage.BuyFor(slot, index, free);
                    _w.Begin(MsgType.TerminalReply).Str(reply);
                    SendTo(peer);
                    break;
                }
                case MsgType.ReqBasketTake: _salvage.HostBasketTake(slot); break;
                case MsgType.ReqBasketPlace:
                {
                    Vector3 at = _r.Vec3();
                    _salvage.HostBasketPlace(slot, at, _r.F32());
                    break;
                }
                case MsgType.ReqBasketLoad: _salvage.HostBasketLoad(slot, ReadIds()); break;
                case MsgType.ReqBasketSend: _salvage.HostBasketSend(); break;
                case MsgType.ReqFlare:
                {
                    Vector3 from = _r.Vec3(), vel = _r.Vec3();
                    _creatures.Distractions.ThrowFlare(from, vel);
                    _creatures.Noise.Emit(from, 0.2f);
                    RelayFlare(slot, from, vel);
                    break;
                }
                case MsgType.ReqNoiseMaker:
                {
                    Vector3 at = _r.Vec3();
                    _creatures.Distractions.DropNoiseMaker(at);
                    RelayNoiseMaker(slot, at);
                    break;
                }
                case MsgType.ReqHarpoon:
                {
                    Vector3 from = _r.Vec3(), dir = _r.Vec3();
                    if (dir.LengthSquared() > 0.01f) HostHarpoon(slot, from, Vector3.Normalize(dir));
                    break;
                }
                case MsgType.ReqNoise:
                {
                    Vector3 at = _r.Vec3();
                    float loud = _r.F32(), range = _r.F32();
                    _creatures.Noise.Emit(at, MathHelper.Clamp(loud, 0f, 2f), MathHelper.Clamp(range, 0.1f, 3f));
                    break;
                }
                case MsgType.ReqCourse:
                {
                    int k = _r.U8();
                    if (_state.Phase == GamePhase.Diving) HostSetCourse(k, p.Name);
                    break;
                }
                case MsgType.ReqClockOut:
                    if (_state.Phase == GamePhase.Diving && p.HasState && p.Alive)
                        ClockOut(p.Name);
                    break;
                case MsgType.ReqStruggle:
                    _creatures.HolderOf(p.Prey)?.Struggle();
                    break;
                case MsgType.ReqDied:
                {
                    var cause = (DeathCause)_r.U8();
                    p.Flags &= ~DiverFlags.Alive;
                    p.Prey.Alive = false;
                    if (p.Prey.GrabbedBy is KelpStrangler k) k.Retract(12f);
                    _salvage.Run.Deaths++;
                    Announce($"{p.Name} {DeathVerb(cause)}.");
                    break;
                }
            }
        }

        private ReadOnlySpan<int> ReadIds()
        {
            int n = Math.Min((int)_r.U8(), _idScratch.Length);
            for (int i = 0; i < n; i++) _idScratch[i] = _r.I32();
            return new ReadOnlySpan<int>(_idScratch, 0, n);
        }

        private static string DeathVerb(DeathCause cause) => cause switch
        {
            DeathCause.Crushed => "was crushed by the pressure",
            DeathCause.Eaten => "was eaten",
            DeathCause.LeftBehind => "was left behind",
            _ => "drowned",
        };

        private void OnHello(int peer)
        {
            int protocol = _r.I32();
            _r.Str(); // build id (for logs)
            string name = CleanName(_r.Str());
            if (protocol != NetConst.Protocol)
            {
                _w.Begin(MsgType.Reject).Str("Your game version doesn't match the host's. Both of you: reload the page to get the latest version.");
                SendTo(peer);
                return;
            }
            int slot = SlotOfPeer(peer);
            bool fresh = slot < 0;
            if (fresh)
            {
                for (int i = 0; i < NetConst.MaxPlayers && slot < 0; i++)
                    if (i != _mySlot && !_players[i].Active) slot = i;
                if (slot < 0)
                {
                    _w.Begin(MsgType.Reject).Str("That crew is full (4 divers is the most the Company insures).");
                    SendTo(peer);
                    return;
                }
                CoopPlayer p = _players[slot];
                p.Reset();
                p.Active = true;
                p.Peer = peer;
                p.Name = UniqueName(name.Length > 0 ? name : "Diver " + (slot + 1), slot);
                p.Prey.Effects = _remotePrey[slot];
            }
            _w.Begin(MsgType.Welcome).U8((byte)slot);
            SendTo(peer);
            BroadcastRoster();
            SendJoinSync(peer);
            if (fresh) Announce($"{_players[slot].Name} joined the crew.");
        }

        private string UniqueName(string name, int slot)
        {
            string candidate = name;
            for (int n = 2; n < 10; n++)
            {
                bool taken = false;
                for (int i = 0; i < NetConst.MaxPlayers; i++)
                    if (i != slot && _players[i].Active && _players[i].Name == candidate) taken = true;
                if (!taken) return candidate;
                candidate = $"{name} {n}";
            }
            return candidate;
        }

        /// <summary>Catches a newcomer up: the dive site, the items, and any report on screen.</summary>
        private void SendJoinSync(int peer)
        {
            GamePhase phase = _state.Phase;
            if (phase != GamePhase.Diving && phase != GamePhase.DayEnd && phase != GamePhase.Review) return;
            WriteSite(phase);
            SendTo(peer);
            WriteItems();
            SendTo(peer);
            if (phase != GamePhase.Diving && _screenLen > 0)
                NetBridge.Send(peer, _screenMsg.AsSpan(0, _screenLen));
        }

        /// <summary>Someone left: whatever they carried sinks where they were.</summary>
        private void PlayerLeft(int slot)
        {
            CoopPlayer p = _players[slot];
            Vector3 at = p.HasState ? p.DrawPos : _world.Boat.Position;
            if (p.Prey.GrabbedBy is KelpStrangler k) k.Retract(12f);
            int n = 0;
            foreach (var it in _salvage.Items.Items)
            {
                if (it.State != ItemState.Carried || it.Holder != slot) continue;
                _salvage.Items.Drop(it, at + new Vector3((n++ - 1.5f) * 0.4f, 0f, 0f), n * 1.3f);
                it.Holder = -1;
            }
            Basket b = _salvage.Items.Basket;
            if (b.Phase == BasketPhase.Carried && b.Holder == slot) { b.Place(at, 0f); b.Holder = -1; }
            _salvage.ItemsDirty = true;
            string name = p.Name;
            p.Reset();
            BroadcastRoster();
            Announce($"{name} left the crew.");
        }

        private void ReadPlayerState(CoopPlayer p)
        {
            var flags = (DiverFlags)_r.U8();
            p.Position = _r.Vec3();
            p.Velocity = _r.Vec3();
            p.Yaw = _r.F32();
            p.Pitch = _r.F32();
            p.Torch = _r.Unit();
            p.Noise = _r.F32();
            p.Air = _r.Unit();
            // Once the host has seen a death, only a new day brings them back.
            if (IsHost && p.HasState && !p.Alive && _state.Phase == GamePhase.Diving) flags &= ~DiverFlags.Alive;
            if (!p.HasState) p.DrawPos = p.Position;
            p.Flags = flags;
            p.HasState = true;
            p.ReceivedAt = _time;
            if (IsHost && p.Alive) _salvage.Run.Deepest = MathF.Max(_salvage.Run.Deepest, -p.Position.Y);
        }

        private void HostHarpoon(int slot, Vector3 from, Vector3 dir)
        {
            Creature hit = _creatures.FireHarpoon(from, dir, _time, out bool stunned);
            byte result = hit == null ? (byte)0 : stunned ? (byte)1 : (byte)2;
            _w.Begin(MsgType.Shot).U8((byte)slot);
            _w.Vec3(from); _w.Vec3(_creatures.ShotTo); _w.U8(result);
            Broadcast();
            if (slot == _mySlot) _state.ShowToast(HarpoonToast(result));
        }

        private static string HarpoonToast(byte result) => result == 0 ? Memos.HarpoonMiss : result == 1 ? Memos.HarpoonHit : Memos.HarpoonShrug;

        private void RelayFlare(int fromSlot, Vector3 from, Vector3 vel)
        {
            _w.Begin(MsgType.FlareThrown).U8((byte)fromSlot);
            _w.Vec3(from); _w.Vec3(vel);
            Broadcast();
        }

        private void RelayNoiseMaker(int fromSlot, Vector3 at)
        {
            _w.Begin(MsgType.NoiseMakerDropped).U8((byte)fromSlot);
            _w.Vec3(at);
            Broadcast();
        }

        // ---------- Crew member ----------

        private void SendHello(int peer)
        {
            _w.Begin(MsgType.Hello).I32(NetConst.Protocol);
            _w.Str(_state.BuildId);
            _w.Str(MyName);
            NetBridge.Send(peer, _w.Span);
        }

        private void ClientReceive(MsgType type, int peer)
        {
            // Only the host talks to us (other crew members are in the room too).
            if (_welcomed && peer != _hostPeer) return;
            switch (type)
            {
                case MsgType.Welcome:
                {
                    int slot = _r.U8();
                    bool first = !_welcomed;
                    _welcomed = true;
                    _hostPeer = peer;
                    SetMySlot(slot);
                    if (first)
                    {
                        _state.CoopStatus = "On the crew. Waiting for the host to start the shift…";
                        Console.WriteLine($"[coop] joined as slot {slot}");
                    }
                    break;
                }
                case MsgType.Reject:
                    LeaveSession(_r.Str(), failed: true);
                    break;
                case MsgType.SessionEnd:
                    LeaveSession(_r.Str());
                    break;
                case MsgType.Roster:
                    ReadRoster();
                    break;
                case MsgType.Snapshot:
                    ReadSnapshot();
                    break;
                case MsgType.Site:
                    ReadSite();
                    break;
                case MsgType.Items:
                    ReadItems();
                    break;
                case MsgType.Toast:
                {
                    string text = _r.Str();
                    _state.ShowToast(text, _r.Bool());
                    break;
                }
                case MsgType.TerminalReply:
                    _state.TerminalMessage = _r.Str();
                    break;
                case MsgType.Receipt:
                {
                    var rc = new Receipt { Title = _r.Str(), By = _r.Str() };
                    int lines = _r.U8();
                    for (int i = 0; i < lines; i++) rc.Lines.Add((_r.Str(), _r.I32()));
                    rc.TargetBonus = _r.I32();
                    rc.Before = _r.I32();
                    rc.After = _r.I32();
                    rc.Quota = _r.I32();
                    _state.ShowReceipt(rc);
                    break;
                }
                case MsgType.Hit:
                {
                    Creature by = _creatures.At(_r.I16());
                    float air = _r.F32();
                    Vector3 shove = _r.Vec3();
                    _prey.Hit(by, air, shove);
                    break;
                }
                case MsgType.Drain:
                    _prey.Drain(null, _r.F32());
                    break;
                case MsgType.Scare:
                    _prey.Scare(_r.F32());
                    break;
                case MsgType.Grab:
                {
                    Creature by = _creatures.At(_r.I16());
                    Vector3 anchor = _r.Vec3();
                    if (by != null && !_oxygen.Dead) _prey.Grab(by, anchor);
                    break;
                }
                case MsgType.Release:
                {
                    Creature by = _creatures.At(_r.I16());
                    if (by != null && _prey.Prey.GrabbedBy == by)
                    {
                        _prey.Release(by);
                        if (!_oxygen.Dead) _state.ShowToast(Memos.BrokeFree);
                    }
                    break;
                }
                case MsgType.Swallow:
                    _prey.Swallow(_creatures.At(_r.I16()));
                    break;
                case MsgType.FlareThrown:
                {
                    int from = _r.U8();
                    Vector3 pos = _r.Vec3(), vel = _r.Vec3();
                    if (from != _mySlot) _creatures.Distractions.ThrowFlare(pos, vel);
                    break;
                }
                case MsgType.NoiseMakerDropped:
                {
                    int from = _r.U8();
                    Vector3 at = _r.Vec3();
                    if (from != _mySlot) _creatures.Distractions.DropNoiseMaker(at);
                    break;
                }
                case MsgType.Shot:
                {
                    int from = _r.U8();
                    _creatures.ShotFrom = _r.Vec3();
                    _creatures.ShotTo = _r.Vec3();
                    _creatures.ShotTime = _time;
                    byte result = _r.U8();
                    if (from == _mySlot) _state.ShowToast(HarpoonToast(result));
                    break;
                }
                case MsgType.DayEnd:
                    ReadDayEnd();
                    break;
                case MsgType.Review:
                    ReadReview();
                    break;
            }
        }

        // ---------- Roster ----------

        private void BroadcastRoster()
        {
            _w.Begin(MsgType.Roster);
            for (int i = 0; i < NetConst.MaxPlayers; i++)
            {
                _w.Bool(_players[i].Active);
                _w.Str(_players[i].Active ? _players[i].Name : "");
            }
            Broadcast();
            PublishRoster();
        }

        private void ReadRoster()
        {
            for (int i = 0; i < NetConst.MaxPlayers; i++)
            {
                bool active = _r.Bool();
                string name = _r.Str();
                CoopPlayer p = _players[i];
                if (!active) { if (p.Active) p.Reset(); continue; }
                if (!p.Active) { p.Active = true; p.HasState = false; }
                p.Name = name;
            }
            PublishRoster();
        }

        private void PublishRoster()
        {
            for (int i = 0; i < NetConst.MaxPlayers; i++)
            {
                _state.CrewActive[i] = Coop && _players[i].Active;
                _state.CrewName[i] = _players[i].Name;
            }
            _state.RosterVersion++;
        }

        // ---------- Snapshots ----------

        private void WriteSnapshot()
        {
            var run = _salvage.Run;
            var c = run.Contract;
            _w.Begin(MsgType.Snapshot).F32(_shift.Hour);
            _w.I32(run.Credits);
            _w.I32(run.TotalEarned);
            _w.I32(c.Deposited);
            _w.I32(c.Quota);
            _w.U8((byte)c.DaysLeft);
            _w.U8((byte)c.DaysTotal);
            _w.I16((short)c.Number);
            _w.U8((byte)c.TargetsDeposited);
            _w.U8((byte)c.TargetsRequired);
            _w.I32(c.TargetBonus);
            _w.I16((short)Array.IndexOf(ItemCatalog.All, c.Target));
            _w.I32(OwnedMask());
            _w.U8((byte)run.CourseChoice);

            int count = 0;
            for (int i = 0; i < NetConst.MaxPlayers; i++) if (_players[i].Active && _players[i].HasState) count++;
            _w.U8((byte)count);
            for (int i = 0; i < NetConst.MaxPlayers; i++)
            {
                CoopPlayer p = _players[i];
                if (!p.Active || !p.HasState) continue;
                _w.U8((byte)i);
                _w.U8((byte)p.Flags);
                _w.Vec3(p.Position);
                _w.Vec3(p.Velocity);
                _w.F32(p.Yaw);
                _w.F32(p.Pitch);
                _w.Unit(p.Torch);
                _w.Unit(p.Air);
            }

            // The regions creatures have been placed in, in order, so crew members can place
            // the same ones (same seed) and match creatures by index.
            var regions = _creatures.Regions;
            _w.I16((short)regions.Count);
            for (int i = 0; i < regions.Count; i++)
            {
                _w.I16((short)(regions[i] >> 32));
                _w.I16((short)(int)regions[i]);
            }

            // Only creatures near a diver: the rest are dozing and stay where they are.
            var all = _creatures.All;
            int awake = 0;
            for (int i = 0; i < all.Count; i++) if (_creatures.IsAwake(all[i])) awake++;
            _w.I16((short)awake);
            for (int i = 0; i < all.Count; i++)
            {
                Creature cr = all[i];
                if (!_creatures.IsAwake(cr)) continue;
                _w.I16((short)i);
                _w.Vec3(cr.Position);
                _w.Vec3(cr.Velocity);
                _w.Vec3(cr.Forward);
                _w.U8((byte)cr.State);
                _w.U8(_creatures.PreySlot(cr.Target));
                cr.GetNetExtra(out float a, out float b);
                _w.F32(a);
                _w.F32(b);
            }
        }

        private int OwnedMask()
        {
            int mask = 0;
            var owned = _salvage.Run.Owned;
            for (int i = 0; i < owned.Length && i < 31; i++) if (owned[i]) mask |= 1 << i;
            return mask;
        }

        private void ReadSnapshot()
        {
            var run = _salvage.Run;
            var c = run.Contract;
            float hour = _r.F32();
            run.Credits = _r.I32();
            run.TotalEarned = _r.I32();
            c.Deposited = _r.I32();
            c.Quota = _r.I32();
            c.DaysLeft = _r.U8();
            c.DaysTotal = _r.U8();
            c.Number = _r.I16();
            c.TargetsDeposited = _r.U8();
            c.TargetsRequired = _r.U8();
            c.TargetBonus = _r.I32();
            int target = _r.I16();
            if (target >= 0 && target < ItemCatalog.All.Length) c.Target = ItemCatalog.All[target];
            int mask = _r.I32();
            run.CourseChoice = _r.U8();
            if (mask != _ownedMask)
            {
                _ownedMask = mask;
                for (int i = 0; i < run.Owned.Length && i < 31; i++) run.Owned[i] = (mask & (1 << i)) != 0;
                _salvage.ApplyGear();
            }
            if (_state.Phase == GamePhase.Diving) _hourFromHost = hour;

            int count = _r.U8();
            for (int n = 0; n < count; n++)
            {
                int slot = _r.U8();
                var flags = (DiverFlags)_r.U8();
                Vector3 pos = _r.Vec3(), vel = _r.Vec3();
                float yaw = _r.F32(), pitch = _r.F32(), torch = _r.Unit(), air = _r.Unit();
                if (slot >= NetConst.MaxPlayers || slot == _mySlot) continue;
                CoopPlayer p = _players[slot];
                if (!p.HasState) { p.DrawPos = pos; p.DrawYaw = yaw; p.DrawPitch = pitch; }
                p.Flags = flags;
                p.Position = pos;
                p.Velocity = vel;
                p.Yaw = yaw;
                p.Pitch = pitch;
                p.Torch = torch;
                p.Air = air;
                p.HasState = true;
                p.ReceivedAt = _time;
            }

            int regionCount = _r.I16();
            var mine = _creatures.Regions;
            bool match = mine.Count <= regionCount;
            for (int i = 0; i < regionCount; i++)
            {
                int rx = _r.I16(), rz = _r.I16();
                long key = WorldLayout.Key(rx, rz);
                if (i < mine.Count)
                {
                    if (mine[i] != key) match = false;
                    continue;
                }
                if (!match) continue;
                _creatures.ActivateRegion(rx, rz);
            }
            if (!match)
            {
                // Out of step (a new day crossed a snapshot): start over and catch up next time.
                _creatures.Reset(_creatureSeed, _world, _allPrey, _salvage.Run.Contract.Number);
            }

            var all = _creatures.All;
            for (int i = 0; i < all.Count && i < _sentCreature.Length; i++) _sentCreature[i] = false;
            int creatures = _r.I16();
            for (int n = 0; n < creatures; n++)
            {
                int i = _r.I16();
                Vector3 pos = _r.Vec3(), vel = _r.Vec3(), fwd = _r.Vec3();
                var state = (CreatureState)_r.U8();
                int targetSlot = _r.U8();
                float a = _r.F32(), b = _r.F32();
                if (!match) continue;
                if (i >= 0 && i < _sentCreature.Length) _sentCreature[i] = true;
                _creatures.At(i)?.ApplyNet(pos, vel, fwd, state, targetSlot == 255 ? null : _creatures.PreyAt(targetSlot), a, b);
            }
            // Ones the host has stopped sending have dozed off: hold them still.
            for (int i = 0; i < all.Count && i < _sentCreature.Length; i++)
                if (!_sentCreature[i]) all[i].HoldPuppet();
        }

        // ---------- The dive site and its items ----------

        private void WriteSite(GamePhase phase)
        {
            var run = _salvage.Run;
            _w.Begin(MsgType.Site).I32(run.SiteSeed);
            _w.I32(_creatureSeed);
            _w.I16((short)run.Contract.Number);
            _w.U8((byte)run.Contract.DaysLeft);
            _w.U8((byte)run.Contract.DaysTotal);
            _w.U8((byte)phase);
            _w.F32(_shift.Hour);
        }

        /// <summary>Host: a new shift (or dive site) has started.</summary>
        private void BroadcastSite()
        {
            if (!IsHost) return;
            _screenLen = 0;
            WriteSite(GamePhase.Diving);
            Broadcast();
            _salvage.ItemsDirty = true;
            _itemsTimer = 0f;
        }

        private void ReadSite()
        {
            int seed = _r.I32();
            int creatureSeed = _r.I32();
            int contract = _r.I16();
            int daysLeft = _r.U8(), daysTotal = _r.U8();
            var phase = (GamePhase)_r.U8();
            float hour = _r.F32();
            Load(seed == _state.WorldSeed ? "Kitting up…" : "Sailing to the crew's dive site…", () =>
            {
                var run = _salvage.Run;
                bool newSite = seed != _state.WorldSeed || run.Contract.Number != contract;
                run.SiteSeed = seed;
                if (run.Contract.Number != contract) run.Contract = Contract.For(contract);
                run.Contract.DaysLeft = daysLeft;
                run.Contract.DaysTotal = daysTotal;
                if (newSite) BuildSite(seed);
                _creatureSeed = creatureSeed;
                _creatures.Reset(creatureSeed, _world, _allPrey, contract);
                _world.Vents.RefillAll();
                if (phase == GamePhase.Diving)
                {
                    Respawn();
                    _shift.Reset();
                    _shift.SetHour(hour);
                    _hourFromHost = hour;
                    _padPaused = false;
                    _state.Phase = GamePhase.Diving;
                    _state.ShiftNotStarted = true;
                    _state.TerminalOpen = false;
                    _state.ShowToast($"Day {run.Contract.Day} of {run.Contract.DaysTotal}. {Memos.Pick(Memos.DayStart, _memoCounter++)} The boat leaves at 18:00.");
                }
                else
                {
                    _state.Phase = GamePhase.Lobby;
                    _state.CoopStatus = "The crew is between shifts. You'll join the next one.";
                }
            });
        }

        private void WriteItems()
        {
            var items = _salvage.Items.Items;
            int count = 0;
            for (int i = 0; i < items.Count; i++) if (items[i].State != ItemState.Deposited) count++;
            _w.Begin(MsgType.Items).I16((short)count);
            for (int i = 0; i < items.Count; i++)
            {
                WorldItem it = items[i];
                if (it.State == ItemState.Deposited) continue;
                _w.I32(it.Id);
                _w.I16((short)Array.IndexOf(ItemCatalog.All, it.Def));
                _w.I32(it.Value);
                _w.U8((byte)it.State);
                _w.U8((byte)(it.Holder + 1));
                _w.Vec3(it.Position);
                _w.F32(it.Yaw);
                _w.F32(it.Tilt);
                _w.F32(it.Charge);
                _w.Bool(it.Resting);
                _w.F32(it.FallSpeed);
            }
            Basket b = _salvage.Items.Basket;
            _w.U8((byte)b.Phase);
            _w.U8((byte)(b.Holder + 1));
            _w.Vec3(b.Position);
            _w.F32(b.Yaw);
            _w.I32(b.Unlocked ? b.Item.Id : -1);
            _w.U8((byte)b.Contents.Count);
            for (int i = 0; i < b.Contents.Count; i++) _w.I32(b.Contents[i].Id);
        }

        private readonly Dictionary<int, WorldItem> _byId = new Dictionary<int, WorldItem>();
        private readonly List<WorldItem> _incoming = new List<WorldItem>(160);

        private void ReadItems()
        {
            var list = _salvage.Items.Items;
            _byId.Clear();
            foreach (var it in list) _byId[it.Id] = it;
            _incoming.Clear();
            int count = _r.I16();
            for (int n = 0; n < count; n++)
            {
                int id = _r.I32();
                int def = _r.I16();
                int value = _r.I32();
                var state = (ItemState)_r.U8();
                int holder = _r.U8() - 1;
                Vector3 pos = _r.Vec3();
                float yaw = _r.F32(), tilt = _r.F32(), charge = _r.F32();
                bool resting = _r.Bool();
                float fall = _r.F32();
                if (def < 0 || def >= ItemCatalog.All.Length) continue;
                ItemDef d = ItemCatalog.All[def];
                bool known = _byId.TryGetValue(id, out WorldItem it) && it.Def == d;
                if (!known) it = new WorldItem { Id = id, Def = d, Charge = charge };
                // Your own tool's charge is yours to track (the host's copy lags behind).
                bool keepCharge = known && holder == _mySlot && it.Holder == _mySlot && it.State == ItemState.Carried;
                it.Value = value;
                it.State = state;
                it.Holder = holder;
                it.Position = pos;
                it.Yaw = yaw;
                it.Tilt = tilt;
                if (!keepCharge) it.Charge = charge;
                it.Resting = resting;
                it.FallSpeed = fall;
                _incoming.Add(it);
            }
            list.Clear();
            list.AddRange(_incoming);

            Basket b = _salvage.Items.Basket;
            var phase = (BasketPhase)_r.U8();
            int bHolder = _r.U8() - 1;
            Vector3 bPos = _r.Vec3();
            float bYaw = _r.F32();
            int itemId = _r.I32();
            if (itemId < 0) { if (b.Unlocked) b.Lock(); }
            else if (!b.Unlocked || b.Item.Id != itemId) b.Unlock(ItemCatalog.Get("basket"), itemId);
            if (itemId >= 0)
            {
                // Keep the local motion when it's only moving the way it was anyway.
                if (b.Phase != phase || Vector3.DistanceSquared(b.Position, bPos) > 4f) b.Position = bPos;
                b.Phase = phase;
                b.Holder = bHolder;
                b.Yaw = bYaw;
            }
            b.Contents.Clear();
            int inBasket = _r.U8();
            for (int i = 0; i < inBasket; i++)
            {
                int id = _r.I32();
                WorldItem it = _salvage.Find(id);
                if (it != null) b.Contents.Add(it);
            }
            _salvage.SyncHands(_recentlyReleased);
            if (_pendingPick >= 0 && _salvage.Find(_pendingPick)?.State != ItemState.InWorld) _pendingPick = -1;
        }

        private bool RecentlyReleased(int id)
        {
            for (int i = 0; i < _releasedId.Length; i++)
                if (_releasedId[i] == id && _time - _releasedAt[i] < 2f) return true;
            return false;
        }

        private void MarkReleased(int id)
        {
            _releasedId[_releasedNext] = id;
            _releasedAt[_releasedNext] = _time;
            _releasedNext = (_releasedNext + 1) % _releasedId.Length;
        }

        // ---------- Shift reports and reviews ----------

        /// <summary>Host: sends the shift report (and keeps it for anyone joining while it's up).</summary>
        private void BroadcastDayEnd()
        {
            if (!IsHost) return;
            _salvage.ItemsDirty = false;
            WriteItems();
            Broadcast();
            _w.Begin(MsgType.DayEnd).Str(_state.DayEndTitle);
            _w.Str(_state.DayEndReason);
            _w.Str(_state.DayEndMemo);
            _w.I32(_state.EarnedToday);
            _w.U8((byte)_state.DayEndDaysLeft);
            _w.U8((byte)_salvage.Run.Contract.DaysTotal);
            // Totals as they stand after the end-of-day collection: snapshots stop once the day is over.
            _w.I32(_salvage.Run.Credits);
            _w.I32(_salvage.Run.Contract.Deposited);
            _w.I32(_salvage.Run.Contract.Quota);
            _w.U8((byte)_salvage.Run.Contract.TargetsDeposited);
            CacheScreen();
            Broadcast();
        }

        private void ReadDayEnd()
        {
            _state.DayEndTitle = _r.Str();
            _state.DayEndReason = _r.Str();
            _state.DayEndMemo = _r.Str();
            _state.EarnedToday = _r.I32();
            _state.DayEndDaysLeft = _r.U8();
            _salvage.Run.Contract.DaysTotal = _r.U8();
            _salvage.Run.Contract.DaysLeft = _state.DayEndDaysLeft;
            _salvage.Run.Credits = _r.I32();
            _salvage.Run.Contract.Deposited = _r.I32();
            _salvage.Run.Contract.Quota = _r.I32();
            _salvage.Run.Contract.TargetsDeposited = _r.U8();
            EnterScreen(GamePhase.DayEnd);
        }

        private void BroadcastReview(string ending)
        {
            if (!IsHost) return;
            _w.Begin(MsgType.Review).Bool(_state.ReviewPassed);
            _w.Str(_state.ReviewRating);
            _w.Str(_state.ReviewMemo);
            _w.I32(_state.ReviewOvertime);
            _w.I32(_state.NextContractNumber);
            _w.I32(_state.NextQuota);
            _w.Str(_state.NextTargetName);
            _w.I32(_state.RunEarned);
            _w.I32(_state.RunContracts);
            _w.I32(_state.RunDays);
            _w.I32(_state.RunDeaths);
            _w.I32(_state.RunDeepest);
            _w.Str(ending ?? "");
            _w.Str(_salvage.Run.StartedOn);
            _w.I32(_salvage.Run.Contract.Number);
            _w.I32(_salvage.Run.Contract.Quota);
            _w.I32(_salvage.Run.Contract.Deposited);
            _w.I32(_salvage.Run.Credits);
            CacheScreen();
            Broadcast();
        }

        private void ReadReview()
        {
            _state.ReviewPassed = _r.Bool();
            _state.ReviewDeceased = false;
            _state.ReviewRating = _r.Str();
            _state.ReviewMemo = _r.Str();
            _state.ReviewOvertime = _r.I32();
            _state.NextContractNumber = _r.I32();
            _state.NextQuota = _r.I32();
            _state.NextTargetName = _r.Str();
            _state.RunEarned = _r.I32();
            _state.RunContracts = _r.I32();
            _state.RunDays = _r.I32();
            _state.RunDeaths = _r.I32();
            _state.RunDeepest = _r.I32();
            string ending = _r.Str();
            string startedOn = _r.Str();
            var c = _salvage.Run.Contract;
            c.Number = _r.I32();
            c.Quota = _r.I32();
            c.Deposited = _r.I32();
            _salvage.Run.Credits = _r.I32();
            _state.Credits = _salvage.Run.Credits;
            _state.NewRecordIndex = -1;
            if (!_state.ReviewPassed && ending.Length > 0)
            {
                // The crew's run is over: it goes in your best runs too.
                RecordRun(new RunRecord
                {
                    Date = startedOn,
                    Earned = _state.RunEarned,
                    ContractsCompleted = _state.RunContracts,
                    DaysDived = _state.RunDays,
                    Deepest = _state.RunDeepest,
                    Ending = ending + " (co-op)",
                });
            }
            EnterScreen(GamePhase.Review);
        }

        private void CacheScreen()
        {
            _screenLen = Math.Min(_w.Length, _screenMsg.Length);
            Array.Copy(_w.Buffer, _screenMsg, _screenLen);
        }

        private void EnterScreen(GamePhase phase)
        {
            _state.TerminalOpen = false;
            _spectating = false;
            _state.Spectating = false;
            _padPaused = false;
            _state.Phase = phase;
        }

        // ---------- Every frame ----------

        /// <summary>Sends what this frame changed: your diver's state, or (host) snapshots and items.</summary>
        private void NetSend(float dt)
        {
            if (!Coop) return;
            bool diving = _state.Phase == GamePhase.Diving;
            if (IsClient)
            {
                if (!_welcomed || !diving) return;
                _stateTimer -= dt;
                if (_stateTimer > 0f) return;
                _stateTimer = NetConst.StateRate;
                WriteLocalState(_players[_mySlot]);
                _w.Begin(MsgType.PlayerState).U8((byte)_players[_mySlot].Flags);
                _w.Vec3(_diver.Position);
                _w.Vec3(_diver.Velocity);
                _w.F32(_diver.Yaw);
                _w.F32(_diver.Pitch);
                _w.Unit(_torch.Power);
                _w.F32(_prey.Prey.Noise);
                _w.Unit(_oxygen.Fraction);
                NetBridge.Send(_hostPeer, _w.Span);
                return;
            }

            // Host.
            WriteLocalState(_players[_mySlot]);
            _itemsTimer -= dt;
            if (_salvage.ItemsDirty && _itemsTimer <= 0f)
            {
                _salvage.ItemsDirty = false;
                _itemsTimer = 0.1f;
                WriteItems();
                Broadcast();
            }
            if (!diving) return;
            FlushRemoteEffects(dt);
            _snapshotTimer -= dt;
            if (_snapshotTimer > 0f) return;
            _snapshotTimer = NetConst.SnapshotRate;
            WriteSnapshot();
            Broadcast();
        }

        private void WriteLocalState(CoopPlayer me)
        {
            var flags = DiverFlags.None;
            if (!_oxygen.Dead) flags |= DiverFlags.Alive;
            if (_diver.Surfaced) flags |= DiverFlags.Surfaced;
            if (AtBoat) flags |= DiverFlags.AtBoat;
            if (_diver.Sprinting) flags |= DiverFlags.Sprinting;
            if (_prey.Prey.GrabbedBy != null) flags |= DiverFlags.Grabbed;
            if (_torch.On) flags |= DiverFlags.TorchOn;
            if (_diver.OnBoat) flags |= DiverFlags.OnBoat;
            me.Flags = flags;
            me.Position = me.DrawPos = _diver.Position;
            me.Velocity = _diver.Velocity;
            me.Yaw = me.DrawYaw = _diver.Yaw;
            me.Pitch = me.DrawPitch = _diver.Pitch;
            me.Torch = _torch.Power;
            me.Air = _oxygen.Fraction;
            me.Noise = _prey.Prey.Noise;
            me.HasState = true;
            me.ReceivedAt = _time;
        }

        private void FlushRemoteEffects(float dt)
        {
            for (int i = 0; i < NetConst.MaxPlayers; i++)
            {
                if (i == _mySlot || !_players[i].Active) continue;
                RemotePrey rp = _remotePrey[i];
                rp.FlushTimer -= dt;
                if (rp.FlushTimer > 0f) continue;
                rp.FlushTimer = 0.2f;
                if (rp.PendingDrain > 0f)
                {
                    _w.Begin(MsgType.Drain).F32(rp.PendingDrain);
                    SendTo(_players[i].Peer);
                    rp.PendingDrain = 0f;
                }
                if (rp.PendingScare > 0f)
                {
                    _w.Begin(MsgType.Scare).F32(rp.PendingScare);
                    SendTo(_players[i].Peer);
                    rp.PendingScare = 0f;
                }
            }
        }

        /// <summary>Smooths other divers and feeds them to the creatures. Runs before creatures update.</summary>
        private void UpdateCrew(float dt)
        {
            if (!Coop) return;
            for (int i = 0; i < NetConst.MaxPlayers; i++)
            {
                if (i == _mySlot) continue;
                CoopPlayer p = _players[i];
                if (!p.Active) { p.Prey.Alive = false; continue; }
                p.Smooth(dt, _time);
                p.SyncPrey();
            }

            if (IsClient)
            {
                // The host's clock is the clock.
                if (_hourFromHost >= 0f && MathF.Abs(_hourFromHost - _shift.Hour) > 0.02f) _shift.SetHour(_hourFromHost);
                _hourFromHost = -1f;
                return;
            }

            // Host: when every diver is dead, the day is over.
            bool anyAlive = !_oxygen.Dead;
            for (int i = 0; i < NetConst.MaxPlayers; i++)
                if (i != _mySlot && _players[i].Active && _players[i].HasState && _players[i].Alive) anyAlive = true;
            _allDeadFor = anyAlive ? 0f : _allDeadFor + dt;
            if (_allDeadFor > 5f && _state.Phase == GamePhase.Diving)
            {
                _allDeadFor = 0f;
                EndDay("No survivors", "The whole crew was lost. The Company sent a smaller boat to collect the paperwork.");
            }
        }

        // ---------- Spectating ----------

        private void UpdateSpectating()
        {
            _state.Spectating = _spectating;
            if (!_spectating) { _state.SpectateSlot = -1; return; }
            int dir = _input.MenuRight || _input.UsePressed || _state.SpectateNext ? 1 : _input.MenuLeft ? -1 : 0;
            _state.SpectateNext = false;
            bool valid = _spectateSlot >= 0 && Watchable(_spectateSlot);
            if (!valid || dir != 0)
            {
                int start = _spectateSlot < 0 ? 0 : _spectateSlot;
                int step = dir == 0 ? 1 : dir;
                int found = -1;
                for (int k = 1; k <= NetConst.MaxPlayers; k++)
                {
                    int s = ((start + step * k) % NetConst.MaxPlayers + NetConst.MaxPlayers) % NetConst.MaxPlayers;
                    if (Watchable(s)) { found = s; break; }
                }
                _spectateSlot = found;
            }
            _state.SpectateSlot = _spectateSlot;
        }

        private bool Watchable(int slot) =>
            slot != _mySlot && _players[slot].Active && _players[slot].HasState && _players[slot].Alive;

        /// <summary>Puts the camera in the watched diver's head (or orbits the boat if nobody's left).</summary>
        private void ApplySpectateCamera()
        {
            if (_spectateSlot < 0)
            {
                UpdateMenuCamera();
                _viewTorchPower = 0f;
                return;
            }
            CoopPlayer p = _players[_spectateSlot];
            _camera.Position = p.DrawPos;
            _camera.Yaw = p.DrawYaw;
            _camera.Pitch = p.DrawPitch;
            _camera.Roll = 0f;
            _viewTorchPower = p.Torch;
            _viewTorchDir = Camera.DirectionFrom(p.DrawYaw, p.DrawPitch);
        }

        // ---------- Drawing other divers ----------

        private void UpdateMateViews()
        {
            for (int i = 0; i < NetConst.MaxPlayers; i++)
            {
                CoopPlayer p = _players[i];
                ref MateView m = ref _mates[i];
                m.Visible = Coop && i != _mySlot && p.Active && p.HasState && p.Alive && !(_spectating && i == _spectateSlot)
                            && _state.Phase == GamePhase.Diving;
                if (!m.Visible) continue;
                m.Position = p.DrawPos;
                m.Yaw = p.DrawYaw;
                m.Pitch = p.DrawPitch;
                m.Torch = p.Torch;
                m.Color = NetConst.SlotColors[i];
                m.Swim = p.Velocity.Length();
                m.Standing = p.OnBoat;
                m.Up = Vector3.Up;
                if (m.Standing)
                {
                    // Their boat bobs to their own clock, not ours: put them on the floor of
                    // the boat as we see it (deck, cabin or crew room), leaning as it leans.
                    Boat boat = _world.Boat;
                    Vector3 local = Vector3.Transform(p.DrawPos, boat.Inverse);
                    if (Boat.FloorAt(local.X, local.Z, local.Y - Player.DiverController.EyeHeight + 0.7f, out float floor))
                        local.Y = floor + Player.DiverController.EyeHeight;
                    m.Position = Vector3.Transform(local, boat.World);
                    m.Up = Vector3.Normalize(Vector3.TransformNormal(Vector3.Up, boat.World));
                }
            }
        }

        /// <summary>The nearest three other divers' torches light the water too.</summary>
        private void SetMateTorches()
        {
            _renderer.Mates = _mates;
            int k = 0;
            for (int i = 0; i < NetConst.MaxPlayers && k < 3; i++)
            {
                ref MateView m = ref _mates[i];
                if (!m.Visible || m.Torch <= 0.05f) continue;
                Vector3 dir = Camera.DirectionFrom(m.Yaw, m.Pitch);
                _env.MateTorch[k] = new Vector4(m.Position + new Vector3(0f, 0.15f, 0f) + dir * 0.2f, 1.7f * m.Torch);
                _env.MateTorchDir[k] = dir;
                k++;
            }
            for (; k < 3; k++) _env.MateTorch[k] = Vector4.Zero;
        }

        private void PublishCrew()
        {
            if (!Coop) return;
            Matrix viewProj = _camera.View * _camera.Projection;
            for (int i = 0; i < NetConst.MaxPlayers; i++)
            {
                CoopPlayer p = _players[i];
                bool me = i == _mySlot;
                _state.CrewAlive[i] = me ? !_oxygen.Dead : p.HasState && p.Alive;
                _state.CrewAir[i] = me ? _oxygen.Fraction : p.Air;
                _state.CrewAtBoat[i] = me ? AtBoat : p.AtBoat;
                _state.TagVisible[i] = false;
                if (!_mates[i].Visible) continue;
                Vector3 head = p.DrawPos + new Vector3(0f, p.OnBoat ? 0.3f : 0.7f, 0f); // standing mates are drawn with the head 0.3 m below the eyes
                Vector4 clip = Vector4.Transform(new Vector4(head, 1f), viewProj);
                if (clip.W < 0.2f) continue;
                float x = clip.X / clip.W, y = clip.Y / clip.W;
                if (x < -1.1f || x > 1.1f || y < -1.1f || y > 1.1f) continue;
                _state.TagVisible[i] = true;
                _state.TagX[i] = (x * 0.5f + 0.5f) * 100f;
                _state.TagY[i] = (0.5f - y * 0.5f) * 100f;
                _state.TagDist[i] = (int)Vector3.Distance(p.DrawPos, _camera.Position);
            }
        }

        // ---------- ISalvageNet: what the salvage system asks of the host ----------

        public void PickUp(int itemId)
        {
            if (IsHost) { _salvage.HostPickUp(_mySlot, itemId); return; }
            if (_pendingPick == itemId && _time - _pendingPickAt < 1f) return;
            _pendingPick = itemId;
            _pendingPickAt = _time;
            _w.Begin(MsgType.ReqPickUp).I32(itemId);
            SendHost();
        }

        public void Deposit(int[] ids, int count)
        {
            if (IsHost) { _salvage.HostDeposit(_mySlot, new ReadOnlySpan<int>(ids, 0, count), MyName + ": "); return; }
            _w.Begin(MsgType.ReqDeposit).U8((byte)count);
            for (int i = 0; i < count; i++) { _w.I32(ids[i]); MarkReleased(ids[i]); }
            SendHost();
        }

        public void Drop(WorldItem item, Vector3 at, float yaw)
        {
            if (IsHost) { _salvage.ItemsDirty = true; return; }
            MarkReleased(item.Id);
            _w.Begin(MsgType.ReqDrop).I32(item.Id);
            _w.Vec3(at);
            _w.F32(yaw);
            _w.F32(item.Charge);
            SendHost();
        }

        public void Consume(WorldItem item)
        {
            if (IsHost) { _salvage.ItemsDirty = true; return; }
            MarkReleased(item.Id);
            _w.Begin(MsgType.ReqConsume).I32(item.Id);
            SendHost();
        }

        public void BasketTake()
        {
            if (IsHost) { _salvage.HostBasketTake(_mySlot); return; }
            _w.Begin(MsgType.ReqBasketTake);
            SendHost();
        }

        public void BasketPlace(Vector3 at, float yaw)
        {
            if (IsHost) { _salvage.ItemsDirty = true; return; }
            if (_salvage.Items.Basket.Item != null) MarkReleased(_salvage.Items.Basket.Item.Id);
            _w.Begin(MsgType.ReqBasketPlace).Vec3(at);
            _w.F32(yaw);
            SendHost();
        }

        public void BasketLoad(int[] ids, int count)
        {
            if (IsHost) { _salvage.HostBasketLoad(_mySlot, new ReadOnlySpan<int>(ids, 0, count)); return; }
            _w.Begin(MsgType.ReqBasketLoad).U8((byte)count);
            for (int i = 0; i < count; i++) { _w.I32(ids[i]); MarkReleased(ids[i]); }
            SendHost();
        }

        public void BasketSend()
        {
            if (IsHost) { _salvage.HostBasketSend(); return; }
            _w.Begin(MsgType.ReqBasketSend);
            SendHost();
        }

        public void Flare(Vector3 from, Vector3 velocity)
        {
            if (IsHost) { RelayFlare(_mySlot, from, velocity); return; }
            _w.Begin(MsgType.ReqFlare).Vec3(from);
            _w.Vec3(velocity);
            SendHost();
        }

        public void NoiseMaker(Vector3 at)
        {
            if (IsHost) { RelayNoiseMaker(_mySlot, at); return; }
            _w.Begin(MsgType.ReqNoiseMaker).Vec3(at);
            SendHost();
        }

        public void Harpoon(Vector3 from, Vector3 dir)
        {
            if (IsHost) { HostHarpoon(_mySlot, from, dir); return; }
            _w.Begin(MsgType.ReqHarpoon).Vec3(from);
            _w.Vec3(dir);
            SendHost();
        }

        public void Noise(Vector3 at, float loudness, float range)
        {
            if (IsHost) return;
            _w.Begin(MsgType.ReqNoise).Vec3(at);
            _w.F32(loudness);
            _w.F32(range);
            SendHost();
        }

        public string Buy(int index, bool handsFree)
        {
            if (IsHost) return _salvage.BuyFor(_mySlot, index, handsFree);
            _w.Begin(MsgType.ReqBuy).U8((byte)index);
            _w.Bool(handsFree);
            SendHost();
            return "Placing your order with the Company…";
        }

        public void SendReceipt(Receipt r, int slot)
        {
            if (slot < 0 || slot == _mySlot) _state.ShowReceipt(r);
            if (!IsHost || slot == _mySlot) return;
            _w.Begin(MsgType.Receipt).Str(r.Title);
            _w.Str(r.By);
            int lines = Math.Min(r.Lines.Count, 255);
            _w.U8((byte)lines);
            for (int i = 0; i < lines; i++) { _w.Str(r.Lines[i].Name); _w.I32(r.Lines[i].Value); }
            _w.I32(r.TargetBonus);
            _w.I32(r.Before);
            _w.I32(r.After);
            _w.I32(r.Quota);
            if (slot < 0) Broadcast();
            else if (_players[slot].Active) SendTo(_players[slot].Peer);
        }

        public void Announce(string text)
        {
            _state.ShowToast(text);
            if (!IsHost) return;
            _w.Begin(MsgType.Toast).Str(text);
            _w.Bool(false);
            Broadcast();
        }

        // ---------- ICoopEffects: creatures hurting crew on other machines ----------

        public void SendHit(CoopPlayer p, Creature by, float air, Vector3 shove)
        {
            _w.Begin(MsgType.Hit).I16((short)_creatures.IndexOf(by));
            _w.F32(air);
            _w.Vec3(shove);
            SendTo(p.Peer);
        }

        public void SendGrab(CoopPlayer p, Creature by, Vector3 anchor)
        {
            _w.Begin(MsgType.Grab).I16((short)_creatures.IndexOf(by));
            _w.Vec3(anchor);
            SendTo(p.Peer);
        }

        public void SendRelease(CoopPlayer p, Creature by)
        {
            _w.Begin(MsgType.Release).I16((short)_creatures.IndexOf(by));
            SendTo(p.Peer);
        }

        public void SendSwallow(CoopPlayer p, Creature by)
        {
            _w.Begin(MsgType.Swallow).I16((short)_creatures.IndexOf(by));
            SendTo(p.Peer);
        }

        // ---------- Sending ----------

        private void SendTo(int peer) { if (peer > 0) NetBridge.Send(peer, _w.Span); }
        private void SendHost() { if (_welcomed) NetBridge.Send(_hostPeer, _w.Span); }

        /// <summary>To every crew member (host only).</summary>
        private void Broadcast()
        {
            for (int i = 0; i < NetConst.MaxPlayers; i++)
                if (i != _mySlot && _players[i].Active && _players[i].Peer > 0) NetBridge.Send(_players[i].Peer, _w.Span);
        }

        /// <summary>Testing aid: who's in the crew and what they're doing.</summary>
        public static string DescribeCrew() => _currentGame?.CrewText() ?? "";

        private string CrewText()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(FormattableString.Invariant($"role={_role} slot={_mySlot} code={_state.RoomCode} welcomed={_welcomed} status={_state.CoopStatus}\n"));
            for (int i = 0; i < NetConst.MaxPlayers; i++)
            {
                CoopPlayer p = _players[i];
                if (!p.Active) continue;
                Vector3 pos = i == _mySlot ? _diver.Position : p.DrawPos;
                bool alive = i == _mySlot ? !_oxygen.Dead : p.Alive;
                sb.Append(FormattableString.Invariant($"{i},{p.Name},{pos.X:0.0},{pos.Y:0.0},{pos.Z:0.0},{(alive ? "alive" : "dead")},{(i == _mySlot ? "me" : "")}\n"));
            }
            return sb.ToString();
        }
    }

    /// <summary>What the renderer needs to draw another diver.</summary>
    public struct MateView
    {
        public bool Visible;
        public Vector3 Position;
        public float Yaw, Pitch;
        public float Torch;
        public Vector3 Color;
        public float Swim;
        /// <summary>On the boat's deck: drawn upright, walking.</summary>
        public bool Standing;
        /// <summary>Standing: the boat's up (it rolls), so they lean with the deck.</summary>
        public Vector3 Up;
    }
}
