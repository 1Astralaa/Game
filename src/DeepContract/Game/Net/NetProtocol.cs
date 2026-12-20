namespace DeepContract.Game.Net
{
    /// <summary>
    /// Every co-op message starts with one of these bytes. The host's browser runs the
    /// world (creatures, the clock, money, every item); everyone else sends requests and
    /// their own diver's state, and draws what the host tells them.
    /// </summary>
    public enum MsgType : byte
    {
        // ---- Crew member → host ----
        Hello = 1,          // protocol, build, name
        PlayerState,        // own diver: flags, position, velocity, look, torch, air, noise
        ReqPickUp,          // item id
        ReqDrop,            // item id, position, yaw, charge
        ReqDeposit,         // n, item ids (hand in at the boat)
        ReqConsume,         // item id (canister used, last flare thrown...)
        ReqBuy,             // shop index, hands free
        ReqBasketTake,
        ReqBasketPlace,     // position, yaw
        ReqBasketLoad,      // n, item ids
        ReqBasketSend,
        ReqFlare,           // position, velocity
        ReqNoiseMaker,      // position
        ReqHarpoon,         // from, direction
        ReqNoise,           // position, loudness, range
        ReqStruggle,
        ReqDied,            // cause
        ReqClockOut,        // end the expedition for the crew (from the field station)
        ReqResearch,        // type, key, value: an uploaded discovery, a lab visit or a depth record

        // ---- Host → crew ----
        Welcome = 64,       // your slot
        Reject,             // reason
        Roster,             // 4 × (active, name)
        Snapshot,           // research, survey progress, divers, creatures (10 times a second)
        Site,               // ocean seed, creature seed, survey date, days dived, phase
        Items,              // every item + the basket
        Toast,              // text, urgent
        TerminalReply,      // text
        Hit,                // creature, air, shove
        Drain,              // air
        Scare,              // amount
        Grab,               // creature, anchor
        Release,            // creature
        Swallow,            // creature
        FlareThrown,        // from slot, position, velocity
        NoiseMakerDropped,  // from slot, position
        Shot,               // from slot, from, to, result (0 miss, 1 stunned, 2 shrugged off)
        DayEnd,             // the expedition report
        Review,             // (unused: kept so later message numbers don't move)
        SessionEnd,         // reason
        Receipt,            // an itemised delivery receipt
    }

    public enum CoopRole { None, Host, Client }

    /// <summary>Bits in <see cref="MsgType.PlayerState"/>.</summary>
    [System.Flags]
    public enum DiverFlags : byte
    {
        None = 0,
        Alive = 1,
        Surfaced = 2,
        AtBoat = 4,
        Sprinting = 8,
        Grabbed = 16,
        TorchOn = 32,
        OnBoat = 64,
    }

    public static class NetConst
    {
        /// <summary>Bump when messages change, so mismatched builds refuse each other politely.</summary>
        public const int Protocol = 8;
        public const int MaxPlayers = 4;
        public const float StateRate = 1f / 15f;
        public const float SnapshotRate = 1f / 10f;
        /// <summary>How long a crew member looks for the host before giving up (seconds).</summary>
        public const float JoinTimeout = 25f;

        /// <summary>Suit stripe colours, one per crew slot.</summary>
        public static readonly Microsoft.Xna.Framework.Vector3[] SlotColors =
        {
            new Microsoft.Xna.Framework.Vector3(0.95f, 0.76f, 0.19f), // Company yellow
            new Microsoft.Xna.Framework.Vector3(0.95f, 0.42f, 0.18f), // orange
            new Microsoft.Xna.Framework.Vector3(0.25f, 0.85f, 0.80f), // teal
            new Microsoft.Xna.Framework.Vector3(0.85f, 0.40f, 0.90f), // violet
        };

        public static readonly string[] SlotCss = { "#f4c430", "#f26b2e", "#40d9cc", "#d966e6" };
    }
}
