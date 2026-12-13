// DEEP CONTRACT: co-op transport.
// Peer-to-peer rooms through Trystero (WebRTC, with Nostr relays for matchmaking), so
// there's no game server. The C# side (Game/Net) owns the protocol: it hands us byte
// arrays to send and polls received ones every frame through [JSImport].
//
// Peers get small numbers (1, 2, 3...) in the order we meet them, so C# never handles
// Trystero's long peer ids.
//
// Testing aids (URL parameters):
//   ?net=local          use a BroadcastChannel instead: tabs of the same browser can play
//                       together with no network at all.
//   ?relay=wss://...    use these Nostr relays (comma separated) instead of Trystero's list.
(function () {
    'use strict';

    const APP_ID = 'deep-contract-coop-v1';
    const params = new URLSearchParams(location.search);

    const s = {
        status: 'idle',     // idle | connecting | open | failed | closed
        error: '',
        transport: null,    // { send(peerIndex, bytes), leave() }
        byId: new Map(),    // trystero peer id -> index
        byIndex: new Map(), // index -> trystero peer id
        nextIndex: 1,
        inbox: [],          // { peer, data: Uint8Array }
        events: [],         // 'join:3', 'leave:3'
        lastPeer: 0,
        worker: null,
    };

    function peerIndex(id) {
        let i = s.byId.get(id);
        if (i === undefined) {
            i = s.nextIndex++;
            s.byId.set(id, i);
            s.byIndex.set(i, id);
        }
        return i;
    }

    function onJoin(id) {
        const i = peerIndex(id);
        s.events.push('join:' + i);
    }

    function onLeave(id) {
        const i = s.byId.get(id);
        if (i === undefined) return;
        s.byId.delete(id);
        s.byIndex.delete(i);
        s.events.push('leave:' + i);
    }

    function onData(id, data) {
        let bytes;
        if (data instanceof Uint8Array) bytes = data;
        else if (data instanceof ArrayBuffer) bytes = new Uint8Array(data);
        else if (ArrayBuffer.isView(data)) bytes = new Uint8Array(data.buffer, data.byteOffset, data.byteLength);
        else return;
        if (!s.byId.has(id)) onJoin(id);
        s.inbox.push({ peer: s.byId.get(id), data: bytes });
    }

    // ---------- Trystero (the real thing) ----------

    async function openTrystero(roomId, code) {
        if (!window.isSecureContext || !(window.crypto && crypto.subtle))
            throw new Error('online play needs the game to be opened over https (or localhost).');
        const { joinRoom } = await import('./trystero-nostr.js');
        const config = { appId: APP_ID, password: 'dc-' + code };
        const relays = params.get('relay');
        if (relays) config.relayConfig = { urls: relays.split(','), redundancy: relays.split(',').length };
        const room = joinRoom(config, roomId);
        const action = room.makeAction('m');
        room.onPeerJoin(ctx => onJoin(ctx.peerId));
        room.onPeerLeave(ctx => onLeave(ctx.peerId));
        room.onError(err => { console.warn('[net] room error', err && err.code, err && err.message); });
        action.onMessage((data, ctx) => onData(ctx.peerId, data));
        return {
            send(peer, bytes) {
                if (peer > 0) {
                    const id = s.byIndex.get(peer);
                    if (id) action.send(bytes, { target: id }).catch(() => { });
                } else if (s.byId.size > 0) {
                    action.send(bytes).catch(() => { });
                }
            },
            leave() { room.leave(); },
        };
    }

    // ---------- BroadcastChannel (same-browser testing) ----------

    function openLocal(roomId) {
        const me = Math.random().toString(36).slice(2, 10);
        const ch = new BroadcastChannel('dc-net-' + roomId);
        ch.onmessage = e => {
            const m = e.data;
            if (!m || m.from === me) return;
            if (m.to && m.to !== me) return;
            if (m.kind === 'hi') {
                const known = s.byId.has(m.from);
                if (!known) onJoin(m.from);
                if (!m.reply) ch.postMessage({ kind: 'hi', from: me, to: m.from, reply: true });
            } else if (m.kind === 'bye') {
                onLeave(m.from);
            } else if (m.kind === 'data') {
                onData(m.from, m.data);
            }
        };
        ch.postMessage({ kind: 'hi', from: me });
        const bye = () => ch.postMessage({ kind: 'bye', from: me });
        window.addEventListener('pagehide', bye);
        return {
            send(peer, bytes) {
                if (peer > 0) {
                    const id = s.byIndex.get(peer);
                    if (id) ch.postMessage({ kind: 'data', from: me, to: id, data: bytes });
                } else {
                    ch.postMessage({ kind: 'data', from: me, data: bytes });
                }
            },
            leave() { bye(); window.removeEventListener('pagehide', bye); ch.close(); },
        };
    }

    // ---------- Keep ticking in a background tab ----------
    // Browsers stop requestAnimationFrame in hidden tabs, which would freeze the whole
    // crew if the host switched tabs. A worker timer isn't throttled as hard, so while
    // we're in a room and hidden, it ticks the game instead (about 20 times a second).

    function startBackgroundTicks() {
        if (s.worker) return;
        const src = 'setInterval(() => postMessage(0), 50);';
        s.worker = new Worker(URL.createObjectURL(new Blob([src], { type: 'text/javascript' })));
        s.worker.onmessage = () => {
            if (document.hidden && window.theInstance && s.transport) {
                try { window.theInstance.invokeMethod('TickDotNet'); } catch (e) { console.error(e); }
            }
        };
    }

    function stopBackgroundTicks() {
        if (!s.worker) return;
        s.worker.terminate();
        s.worker = null;
    }

    // ---------- API for C# ----------

    async function open(code) {
        close();
        s.status = 'connecting';
        s.error = '';
        const roomId = 'room-' + code;
        try {
            s.transport = params.get('net') === 'local' ? openLocal(roomId) : await openTrystero(roomId, code);
            s.status = 'open';
            startBackgroundTicks();
        } catch (e) {
            console.error('[net] could not open the room', e);
            s.status = 'failed';
            s.error = String(e && e.message || e);
            s.transport = null;
        }
    }

    function close() {
        if (s.transport) {
            try { s.transport.leave(); } catch (e) { }
        }
        s.transport = null;
        s.byId.clear();
        s.byIndex.clear();
        s.inbox.length = 0;
        s.events.length = 0;
        s.status = 'idle';
        stopBackgroundTicks();
    }

    window.dcNet = {
        // Hosting and joining are the same thing at this level: both join the room for
        // the code. Who is the host is decided by the game protocol.
        open(code) { open(code); },
        close,
        status() { return s.status; },
        error() { return s.error; },
        isLocal() { return params.get('net') === 'local'; },

        // bytes: a MemoryView from C# (valid only during this call), so copy it.
        send(peer, bytes) {
            if (!s.transport) return;
            s.transport.send(peer, bytes.slice());
        },

        // Copies the next received message into the C# buffer. Returns its length,
        // 0 if there's nothing waiting, or -1 if the buffer is too small (message dropped).
        poll(buffer) {
            const m = s.inbox.shift();
            if (!m) return 0;
            s.lastPeer = m.peer;
            if (m.data.length > buffer.length) return -1;
            buffer.set(m.data, 0);
            return m.data.length;
        },
        lastPeer() { return s.lastPeer; },
        pollEvent() { return s.events.shift() || ''; },
        eventCount() { return s.events.length; },
    };
})();
