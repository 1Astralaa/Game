using System;
using System.Runtime.InteropServices.JavaScript;

namespace DeepContract.Game.Net
{
    /// <summary>
    /// Calls into <c>wwwroot/js/net-bridge.js</c>, the peer-to-peer transport. Messages
    /// cross as spans over WebAssembly memory, so sending and polling allocate nothing.
    /// </summary>
    internal static partial class NetBridge
    {
        [JSImport("globalThis.dcNet.open")]
        internal static partial void Open(string code);

        [JSImport("globalThis.dcNet.close")]
        internal static partial void Close();

        /// <summary>idle, connecting, open, failed or closed.</summary>
        [JSImport("globalThis.dcNet.status")]
        internal static partial string Status();

        [JSImport("globalThis.dcNet.error")]
        internal static partial string Error();

        [JSImport("globalThis.dcNet.isLocal")]
        internal static partial bool IsLocal();

        /// <summary>Sends to one peer, or to everyone with <paramref name="peer"/> 0.</summary>
        [JSImport("globalThis.dcNet.send")]
        internal static partial void Send(int peer, [JSMarshalAs<JSType.MemoryView>] Span<byte> data);

        /// <summary>Copies the next message into <paramref name="buffer"/>; returns its length (0 = none).</summary>
        [JSImport("globalThis.dcNet.poll")]
        internal static partial int Poll([JSMarshalAs<JSType.MemoryView>] Span<byte> buffer);

        /// <summary>Who sent the message returned by the last <see cref="Poll"/>.</summary>
        [JSImport("globalThis.dcNet.lastPeer")]
        internal static partial int LastPeer();

        /// <summary>How many join/leave events are waiting (cheap to poll every frame).</summary>
        [JSImport("globalThis.dcNet.eventCount")]
        internal static partial int EventCount();

        /// <summary>"join:N", "leave:N", or "" when there are no more.</summary>
        [JSImport("globalThis.dcNet.pollEvent")]
        internal static partial string PollEvent();
    }
}
