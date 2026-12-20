using System;
using System.Collections.Generic;
using System.Reflection;
using DeepContract.Game.Oxygen;

namespace DeepContract.Game.Core
{
    /// <summary>
    /// Shared state between the game simulation (C#/KNI) and the Blazor UI overlay.
    /// The game writes plain fields every frame; UI components poll them a few times
    /// a second, so the game never touches the DOM and allocates nothing per frame.
    /// The UI writes back only through <see cref="Settings"/> and <see cref="SaveSettings"/>.
    /// </summary>
    /// <summary>Where the player is in the run.</summary>
    public enum GamePhase
    {
        /// <summary>Title screen (the boat bobs in the background).</summary>
        Menu,
        /// <summary>Building a dive site.</summary>
        Loading,
        /// <summary>An expedition in progress (possibly paused or dead).</summary>
        Diving,
        /// <summary>The expedition report, after ending an expedition at the field station.</summary>
        Report,
        /// <summary>Co-op: in a room, waiting for the host to start (or for the next expedition).</summary>
        Lobby,
    }

    public sealed class GameStateService
    {
        /// <summary>Short build identifier (git commit in CI, "dev" locally).</summary>
        public string BuildId { get; }

        /// <summary>Current settings (loaded from localStorage at startup).</summary>
        public Settings Settings = new Settings();
        /// <summary>Persists <see cref="Settings"/>; set up by the page at startup.</summary>
        public Action SaveSettings = () => { };
        /// <summary>localStorage access (null in tests).</summary>
        public LocalStore Store;

        // ---- Run flow ----
        public GamePhase Phase = GamePhase.Menu;
        /// <summary>Diving, but the game is paused (pause menu showing).</summary>
        public bool Paused;
        /// <summary>Real seconds since this shift began (the HUD shortens its hints after a while).</summary>
        public float ShiftElapsed;
        /// <summary>The shift hasn't started yet (first pause of the day says "clock in").</summary>
        public bool ShiftNotStarted;
        /// <summary>
        /// A request from the UI, carried out by the game on its next frame: "play", "resume",
        /// "quit-to-menu", "report-dive", "report-menu", "respawn", "reset-profile", and for co-op
        /// "coop-host", "coop-join:CODE", "coop-start", "coop-leave".
        /// </summary>
        public string Command = "";
        public bool HasSave;
        public string SaveSummary = "";
        public List<RunRecord> BestRuns = new List<RunRecord>();
        /// <summary>Index of the run just finished in <see cref="BestRuns"/>, or -1.</summary>
        public int NewRecordIndex = -1;

        // ---- Menu navigation (keyboard / controller), counted by the game, consumed by the UI ----
        public int NavUp, NavDown, NavLeft, NavRight, NavSelect, NavBack;

        // ---- Today's survey ----
        public int SurveyNumber = 1;
        public string SurveyDate = "";
        public const int MaxOrders = 4;
        public int OrderCount;
        public readonly string[] OrderText = new string[MaxOrders];
        public readonly int[] OrderGoal = new int[MaxOrders];
        public readonly int[] OrderProgress = new int[MaxOrders];
        public readonly int[] OrderReward = new int[MaxOrders];
        /// <summary>Research waiting in the scanner (lost if you die before reaching the boat).</summary>
        public int PendingResearch;
        public int PendingCount;
        public int ResearchToday;

        // ---- Expedition report ----
        public string DayEndTitle = "";
        public string DayEndReason = "";
        public string DayEndMemo = "";
        public int EarnedToday;

        // ---- The bioscanner ----
        public bool Scanning;
        public float ScanProgress;
        public string ScanLabel = "";
        public string ScanSub = "";
        public int ScanStrain;
        public int ScanDist;
        /// <summary>A lab terminal in reach ("" if none), and how far a log download has got.</summary>
        public string LabPrompt = "";
        public float DownloadProgress;
        public int ArchiveChanged;

        // ---- Lifecycle ----
        /// <summary>True once the world is generated and frames are being drawn.</summary>
        public bool IsRunning;
        /// <summary>Shown while the game is busy before the first frame.</summary>
        public string LoadingMessage = "Charting the seabed…";

        // ---- Performance ----
        public float Fps;
        /// <summary>Average milliseconds of game CPU work per frame.</summary>
        public float CpuFrameMs;
        /// <summary>Slowest single frame of the last half second (CPU ms), to spot hitches.</summary>
        public float CpuPeakMs;
        /// <summary>Render resolution actually in use (quality level times auto resolution).</summary>
        public float RenderScale = 1f;
        public int ChunksDrawn;

        // ---- Diver ----
        public float Depth;
        public string ZoneName = "";
        public float Speed;
        public bool Surfaced = true;
        /// <summary>Standing on the boat (walking, not swimming).</summary>
        public bool OnBoat;
        /// <summary>The local diver's position (for testing).</summary>
        public Microsoft.Xna.Framework.Vector3 DiverPosition;
        public bool Sprinting;
        public bool TorchOn;
        public bool HasTorch;
        public float DistanceToBoat;
        /// <summary>Depth of the seabed directly below the diver.</summary>
        public float SeabedDepth;
        /// <summary>Deepest point reached since the last respawn.</summary>
        public float MaxDepth;
        /// <summary>Compass heading in degrees (0 = north, 90 = east, towards the deep).</summary>
        public float Heading;
        /// <summary>Boat direction relative to where you're looking, -180..180 degrees.</summary>
        public float BoatBearing;

        // ---- Oxygen and suit ----
        public float Oxygen;
        public float OxygenCapacity = 120f;
        /// <summary>Tank seconds used per real second right now.</summary>
        public float OxygenDrain;
        /// <summary>Net tank seconds gained per second while refilling (0 when not).</summary>
        public float OxygenRefill;
        public bool OutOfAir;
        public float BreathHold;
        public float BreathHoldMax = OxygenTuning.BreathHoldSeconds;
        public bool InVent;
        public float Fear;
        public float Pulse;
        public float PressureStress;
        public float DepthRating = 120f;
        public float Battery = 1f;
        public bool BatteryLow;

        // ---- Research ----
        /// <summary>Research points (RP) to spend at the field station.</summary>
        public int Credits;
        /// <summary>Today's recovery order item, and how many of them are catalogued / wanted.</summary>
        public string TargetName = "";
        public int TargetsDeposited;
        public int TargetsRequired;
        /// <summary>Lifetime profile, for the title screen.</summary>
        public int ProfileDays, ProfileExpeditions, ProfileDeaths, ProfileSpecies, ProfileStrains, ProfileLogs;
        public float ProfileDeepest;

        // ---- Hands ----
        public const int SlotCount = Player.Inventory.SlotCount;
        public const int HandSlots = Player.Inventory.HandSlots;
        /// <summary>Tool-belt slots owned (0-2): shown to the side of the hands.</summary>
        public int BeltSlots;
        public readonly string[] SlotName = new string[SlotCount];
        public readonly int[] SlotValue = new int[SlotCount];
        public readonly float[] SlotKg = new float[SlotCount];
        public readonly bool[] SlotIsTool = new bool[SlotCount];
        /// <summary>Tool charge 0..1, or -1 if it has none.</summary>
        public readonly float[] SlotCharge = new float[SlotCount];
        public readonly bool[] SlotIsTarget = new bool[SlotCount];
        public int ActiveSlot;
        public float LoadKg;
        /// <summary>Swim speed multiplier from carried weight.</summary>
        public float LoadFactor = 1f;
        /// <summary>What interact would do (empty if nothing), without the key.</summary>
        public string Prompt = "";
        /// <summary>Touch: what the action button does right now ("TAKE", "OPEN", "HAND IN"...), or "" for nothing.</summary>
        public string TouchAction = "";
        /// <summary>Hint for using the item in hand ("" if none).</summary>
        public string UseHint = "";
        public bool ScooterRunning;

        // ---- Winch basket ----
        public bool BasketOwned;
        public string BasketStatus = "";
        public int BasketItems;
        public int BasketValue;

        // ---- The boat hub ----
        /// <summary>A hub panel opened from a station aboard: "guide", "archive", "log", or "" for none.</summary>
        public string HubPanel = "";
        /// <summary>The terminal or a hub panel is up (gameplay waits behind it).</summary>
        public bool OverlayOpen => TerminalOpen || HubPanel.Length > 0;
        /// <summary>Floating labels over the hub stations when you're aboard, in screen percent.</summary>
        public const int MaxStationTags = 12;
        public readonly bool[] StationTagVisible = new bool[MaxStationTags];
        public readonly float[] StationTagX = new float[MaxStationTags], StationTagY = new float[MaxStationTags];
        public readonly string[] StationTagName = new string[MaxStationTags];
        public readonly bool[] StationTagTarget = new bool[MaxStationTags];

        // ---- Terminal ----
        public bool TerminalOpen;
        public int TerminalIndex;
        /// <summary>Shop item the UI asked to buy (-1 = none). The game clears it.</summary>
        public int PurchaseRequest = -1;
        /// <summary>Set by the UI's close button.</summary>
        public bool TerminalCloseRequested;
        public string TerminalMessage = "";
        /// <summary>Per shop item: null if it can be bought now, else why not ("Owned", "Can't afford"...).</summary>
        public string[] ShopStatus = Array.Empty<string>();
        /// <summary>Tomorrow's dive sites, chosen at the helm (or the terminal), and which one is set.</summary>

        // ---- Creatures ----
        /// <summary>Held by a Kelp Strangler.</summary>
        public bool Grabbed;
        /// <summary>How tightly (0..1); struggling brings it down.</summary>
        public float Grip;
        /// <summary>Game time of the last creature attack (for the red flash).</summary>
        public float HurtAt = -100f;
        /// <summary>A Shiver swarm is nibbling at your hoses right now.</summary>
        public bool Swarmed;
        /// <summary>How close the Leviathan is (0 = far away, 1 = right here).</summary>
        public float LeviathanNear;
        /// <summary>The Leviathan is chasing you.</summary>
        public bool Hunted;
        public int CreaturesDrawn;

        // ---- Sonar (screen positions in percent, while a ping is showing) ----
        public const int MaxSonar = 48;
        public readonly float[] SonarX = new float[MaxSonar];
        public readonly float[] SonarY = new float[MaxSonar];
        /// <summary>See <c>SonarKind</c>: 0 salvage, 1 contract target, 2 vent, 3 creature, 4 Leviathan.</summary>
        public readonly int[] SonarKind = new int[MaxSonar];
        public readonly int[] SonarDist = new int[MaxSonar];
        public int SonarCount;
        public float SonarFade;

        // ---- Death ----
        /// <summary>Value of salvage dropped where you died.</summary>
        public int SalvageLost;
        /// <summary>Scanner entries lost with the diver (not yet uploaded at the boat).</summary>
        public int ResearchLost;
        public bool Dead;
        public DeathCause DeathCause;
        public string DeathMemo = "";
        /// <summary>Seconds spent underwater before dying.</summary>
        public float DiveSeconds;
        /// <summary>True once the death screen will accept a respawn.</summary>
        public bool CanRespawn;
        /// <summary>Set by the UI's respawn button; the game clears it.</summary>
        public bool RespawnRequested;

        // ---- Messages ----
        /// <summary>Game clock (seconds), used by the UI to time messages.</summary>
        public float GameTime;
        public string Toast = "";
        public float ToastAt = -100f;
        public bool ToastUrgent;
        public int ToastId;
        /// <summary>Bumped when a bestiary entry is found (menus redraw their NEW badge).</summary>
        public int BestiaryChanged;

        // ---- Input ----
        public InputDevice ActiveDevice = InputDevice.Unknown;
        public bool PointerLocked;

        // ---- World ----
        public int WorldSeed;

        /// <summary>True while the first-launch questions (device, then motion) are waiting for an answer.</summary>
        public bool NeedsDeviceChoice => Settings.PreferredDevice == InputDevice.Unknown || !Settings.MotionChosen;

        /// <summary>The HUD and gameplay overlays show only during a shift.</summary>
        public bool InShift => IsRunning && Phase == GamePhase.Diving;

        // ---- Co-op ----
        public const int MaxCrew = 4;
        /// <summary>In a co-op room (hosting or joined).</summary>
        public bool Coop;
        /// <summary>A note on the title screen (e.g. why a co-op session ended).</summary>
        public string MenuNotice = "";
        public bool CoopHost;
        public string RoomCode = "";
        /// <summary>What the lobby says (e.g. "Looking for the host…").</summary>
        public string CoopStatus = "";
        /// <summary>Joining failed: show the help text about networks.</summary>
        public bool CoopFailed;
        /// <summary>Your crew slot (-1 until the host has let you in).</summary>
        public int MySlot;
        public readonly bool[] CrewActive = new bool[MaxCrew];
        public readonly string[] CrewName = { "", "", "", "" };
        public readonly bool[] CrewAlive = new bool[MaxCrew];
        public readonly float[] CrewAir = new float[MaxCrew];
        public readonly bool[] CrewAtBoat = new bool[MaxCrew];
        /// <summary>Changes whenever the roster changes (so the UI knows to redraw).</summary>
        public int RosterVersion;

        // Name tags over other divers, in screen percent.
        public readonly bool[] TagVisible = new bool[MaxCrew];

        // ---- The map screen ----
        public bool MapOpen;
        /// <summary>Touch screens get an on-screen MAP button (there's no key to press).</summary>
        /// <summary>0, 1, 2: how far out the map is zoomed (see <see cref="MapSpans"/>).</summary>
        public int MapZoom = 1;
        public static readonly float[] MapSpans = { 240f, 600f, 1500f };
        /// <summary>The depth chart (a data URL) and how many metres across it is.</summary>
        public string MapImage = "";
        public float MapSpan = 600f;
        public float MapContour = 10f;
        /// <summary>Things on the map, positioned in percent of the chart.</summary>
        public readonly List<MapMark> MapMarks = new List<MapMark>(64);
        /// <summary>Grid lines (percent across / down) every <see cref="MapGridStep"/> metres.</summary>
        public readonly List<float> MapGridX = new List<float>(16), MapGridY = new List<float>(16);
        public float MapGridStep = 100f;
        /// <summary>Bumped whenever the marks change, so the map panel knows to redraw.</summary>
        public int MapVersion;

        // ---- The boat marker: where the boat is on screen (or the nearest edge towards it) ----
        public bool BoatMarkVisible;
        /// <summary>Screen position, percent of width / height.</summary>
        public float BoatMarkX, BoatMarkY;
        /// <summary>True when the boat is off screen: the marker sits on the edge and points at it.</summary>
        public bool BoatMarkEdge;
        /// <summary>Which way the marker's arrow points (degrees, 0 = up, clockwise) when on the edge.</summary>
        public float BoatMarkAngle;
        /// <summary>0 = over the boat, 1 = on the screen edge; eased, so the diamond and arrow cross-fade.</summary>
        public float BoatMarkEdgeAmount;
        public int BoatMarkDist;
        public readonly float[] TagX = new float[MaxCrew];
        public readonly float[] TagY = new float[MaxCrew];
        public readonly int[] TagDist = new int[MaxCrew];

        /// <summary>Dead in co-op: watching a crewmate until the shift ends.</summary>
        public bool Spectating;
        /// <summary>Slot being watched (-1 = nobody left alive).</summary>
        public int SpectateSlot = -1;
        /// <summary>The spectate banner was tapped / clicked: watch the next diver.</summary>
        public bool SpectateNext;
        /// <summary>An inventory slot tapped on the HUD (touch), or -1.</summary>
        public int SlotRequest = -1;

        /// <summary>The last delivery's receipt (HUD card), its id and when it arrived.</summary>
        public Receipt Receipt;
        public int ReceiptId;
        public float ReceiptAt = -100f;

        public void ShowReceipt(Receipt r)
        {
            Receipt = r;
            ReceiptAt = GameTime;
            ReceiptId++;
        }

        /// <summary>Shows a short Company message on the HUD.</summary>
        public void ShowToast(string text, bool urgent = false)
        {
            Toast = text;
            ToastAt = GameTime;
            ToastUrgent = urgent;
            ToastId++;
        }

        public GameStateService()
        {
            BuildId = "dev";
            foreach (var attr in typeof(GameStateService).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
            {
                if (attr.Key == "BuildId" && !string.IsNullOrEmpty(attr.Value))
                    BuildId = attr.Value;
            }
        }
    }

    public enum MapMarkKind { Me, Boat, Crew, Wreck, Vent, Cargo }

    /// <summary>A marker on the map screen: where (percent of the chart), which way it faces, and a label.</summary>
    public struct MapMark
    {
        public MapMarkKind Kind;
        public float X, Y;
        public float Angle;
        public bool Clamped;
        public string Label;
        public string Css;
    }
}
