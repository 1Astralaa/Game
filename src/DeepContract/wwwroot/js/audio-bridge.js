// DEEP CONTRACT: procedural audio. Every sound is synthesised with the Web Audio API at
// runtime (oscillators, filtered noise, envelopes): there are no sound files.
//
// The C# side (Game/Audio/GameAudio.cs) calls, through [JSImport]:
//   dcAudio.frame(view)            once per frame: depth, air, pulse, fear... (a Float64 view)
//   dcAudio.play(id, vol, pan, pitch, muffle)   a one-shot sound effect
//   dcAudio.setVolumes(master, effects, ambience, music)
// Browsers only allow audio after a click or key press, so the context starts on the first one.
(function () {
    'use strict';

    // Frame slots (keep in step with GameAudio.cs).
    const F_IN_GAME = 0, F_UNDERWATER = 1, F_DEPTH = 2, F_SPEED = 3, F_SPRINT = 4, F_AIR = 5,
        F_OUT_OF_AIR = 6, F_PULSE = 7, F_FEAR = 8, F_LEVI = 9, F_SWARM = 10, F_SCOOTER = 11,
        F_VENT = 12, F_DEAD = 13, F_DUCK = 14, F_GRABBED = 15, F_MENU = 16, F_BOAT = 17, F_COUNT = 18;

    // Sound ids (keep in step with SfxId in Sfx.cs).
    const S = {
        UiMove: 0, UiSelect: 1, UiBack: 2, Memo: 3, MemoUrgent: 4, Torch: 5, PickUp: 6, Drop: 7,
        Deposit: 8, Buy: 9, Denied: 10, Winch: 11, Flare: 12, NoiseMaker: 13, Harpoon: 14,
        HarpoonHit: 15, Sonar: 16, Hurt: 17, Grab: 18, BreakFree: 19, Death: 20, Horn: 21,
        Splash: 22, Gasp: 23, Canister: 24, Bell: 25, JawCry: 26, JawSnap: 27, Skitter: 28,
        Creak: 29, Click: 30, LeviMoan: 31, LeviRoar: 32, Stun: 33, Bubbles: 34, Terminal: 35,
        Footstep: 36, Land: 37, Climb: 38,
    };
    const UI_SOUNDS = new Set([S.UiMove, S.UiSelect, S.UiBack, S.Memo, S.MemoUrgent, S.Terminal, S.Denied, S.Buy]);

    const f = new Float64Array(F_COUNT);
    const vol = { master: 0.8, effects: 1, ambience: 0.8, music: 0.7 };
    let ctx = null;
    let meter = null, out, master, ui, sfx, water, amb, noiseBuf, brownBuf;
    let musicVol, musicBus, musicDry, musicVerb, musicEcho;
    const layers = {};
    let nextBreath = 0, nextBeat = 0, nextAlarm = 0, nextVentBubble = 0;
    let ambVerb = null, nextSting = 0, stingSeed = 1;
    let nextLife = 0, nextHorror = 0, horrorBus = null, horrorVerb = null, horrorUntil = 0;
    let lastFrame = 0, hidden = false;

    // ---------- Setup ----------

    // Browsers based on Chromium (Chrome, Brave, Edge, Opera) and Safari only let a page
    // make sound after the player has clicked, tapped or pressed a key, and a context made
    // before that can stay paused for good. So the audio starts on the first gesture.
    let gestured = false, lastResumeTry = 0;

    function ensure() {
        if (ctx) return true;
        if (!gestured) return false;
        const AC = window.AudioContext || window.webkitAudioContext;
        if (!AC) return false;
        try { ctx = new AC({ latencyHint: 'interactive' }); } catch { return false; }

        const comp = ctx.createDynamicsCompressor();
        comp.threshold.value = -14; comp.ratio.value = 4; comp.attack.value = 0.004; comp.release.value = 0.25;
        comp.connect(ctx.destination);
        out = ctx.createGain(); out.gain.value = 0; out.connect(comp);       // fades in, mutes when hidden
        meter = ctx.createAnalyser(); meter.fftSize = 2048; comp.connect(meter);
        master = ctx.createGain(); master.connect(out);
        ui = ctx.createGain(); ui.connect(master);
        water = ctx.createBiquadFilter(); water.type = 'lowpass'; water.frequency.value = 18000; water.Q.value = 0.5;
        water.connect(master);
        sfx = ctx.createGain(); sfx.connect(water);
        amb = ctx.createGain(); amb.connect(master);
        buildMusicBus();

        noiseBuf = makeNoise(false);
        brownBuf = makeNoise(true);
        buildAmbience();
        applyVolumes();
        out.gain.setTargetAtTime(1, ctx.currentTime, 0.4);
        return true;
    }

    // Write samples into a buffer. copyToChannel, not the array getChannelData() returns:
    // browsers with fingerprinting protection (Brave Shields, some privacy modes) can hand
    // back a copy from getChannelData, so writes into it were lost and the buffer stayed
    // silent: no noise, no water, no reverb.
    function writeChannel(buf, ch, data) {
        if (buf.copyToChannel) buf.copyToChannel(data, ch);
        else buf.getChannelData(ch).set(data);
    }

    function makeNoise(brown) {
        const len = ctx.sampleRate * 3;
        const buf = ctx.createBuffer(1, len, ctx.sampleRate);
        const d = new Float32Array(len);
        let last = 0;
        for (let i = 0; i < len; i++) {
            const w = Math.random() * 2 - 1;
            if (brown) { last = (last + 0.02 * w) / 1.02; d[i] = last * 3.5; } else d[i] = w;
        }
        writeChannel(buf, 0, d);
        return buf;
    }

    function loopNoise(brown) {
        const s = ctx.createBufferSource();
        s.buffer = brown ? brownBuf : noiseBuf;
        s.loop = true;
        s.loopStart = Math.random();
        s.start(0, Math.random() * 2);
        return s;
    }

    function filter(type, freq, q) {
        const fl = ctx.createBiquadFilter();
        fl.type = type; fl.frequency.value = freq; if (q !== undefined) fl.Q.value = q;
        return fl;
    }

    function gain(v) { const g = ctx.createGain(); g.gain.value = v; return g; }

    function osc(type, freq) { const o = ctx.createOscillator(); o.type = type; o.frequency.value = freq; o.start(); return o; }

    /** A slow wobble added onto an AudioParam. */
    function lfo(param, rate, depth) {
        const o = osc('sine', rate), g = gain(depth);
        o.connect(g); g.connect(param);
    }

    function buildAmbience() {
        // There is no sea bed of sound any more. Out on the water it's quiet: your own
        // breathing and footsteps, the boat's engine when you're near it, the creatures,
        // and now and then something far away (see stingers below).

        // A long, cold reverb for the distant sounds.
        ambVerb = ctx.createConvolver();
        const len = Math.floor(ctx.sampleRate * 5.5);
        const ir = ctx.createBuffer(2, len, ctx.sampleRate);
        for (let c = 0; c < 2; c++) {
            const d = new Float32Array(len);
            for (let i = 0; i < len; i++) d[i] = (Math.random() * 2 - 1) * Math.pow(1 - i / len, 2.6);
            writeChannel(ir, c, d);
        }
        ambVerb.buffer = ir;
        const verbTone = filter('lowpass', 1600, 0.5), verbOut = gain(0.9);
        ambVerb.connect(verbTone); verbTone.connect(verbOut); verbOut.connect(amb);
        layers.verbOut = verbOut;

        // The boat's diesel idling: a slow throb you hear on deck and close to the hull.
        const engine = gain(0), ef = filter('lowpass', 170, 1.2), throb = gain(0.6);
        for (const hz of [36, 72.3, 108.5]) { const o = osc('sawtooth', hz); o.connect(ef); }
        const pulse = osc('sine', 7.2), pg = gain(0.4); pulse.connect(pg); pg.connect(throb.gain);
        ef.connect(throb); throb.connect(engine); engine.connect(amb);
        layers.engine = engine;

        // Water moving past when you swim hard: a soft, low rush (no hiss: it read as wind).
        const swish = gain(0), sw = loopNoise(true), swf = filter('lowpass', 220, 0.7);
        sw.connect(swf); swf.connect(swish); swish.connect(sfx);
        layers.swish = swish; layers.swishFilter = swf;

        // The sea itself: a very low, slowly swelling murmur you feel more than hear.
        const sea = gain(0), sn0 = loopNoise(true), seaf = filter('lowpass', 120, 0.7);
        lfo(seaf.frequency, 0.06, 35);
        const swell = gain(0.75); lfo(swell.gain, 0.045, 0.25);
        sn0.connect(seaf); seaf.connect(swell); swell.connect(sea); sea.connect(amb);
        layers.sea = sea;

        // Dread: a dissonant pad that creeps in with fear.
        const dread = gain(0), df = filter('lowpass', 700);
        for (const hz of [55, 58.3, 82.4]) { const o = osc('triangle', hz); o.connect(df); }
        const high = osc('sine', 1244); lfo(high.frequency, 5.5, 9);
        const hg = gain(0.05); high.connect(hg); hg.connect(df);
        df.connect(dread); dread.connect(amb);
        layers.dread = dread;

        // The Leviathan: a sub-bass presence you feel before you see.
        const levi = gain(0), lf = filter('lowpass', 110, 1.5);
        for (const hz of [27.5, 30.9, 36.7]) { const o = osc('sawtooth', hz); o.connect(lf); }
        lfo(lf.frequency, 0.13, 40);
        lf.connect(levi); levi.connect(amb);
        layers.levi = levi;

        // Reef shivers: a swarm of tiny clicking mouths.
        const swarm = gain(0), sn = loopNoise(false), sf = filter('bandpass', 3200, 6), sam = gain(0.5);
        const am = osc('square', 31); const amg = gain(0.5); am.connect(amg); amg.connect(sam.gain);
        sn.connect(sf); sf.connect(sam); sam.connect(swarm); swarm.connect(sfx);
        layers.swarm = swarm;

        // Scooter motor.
        const scooter = gain(0), mo = osc('sawtooth', 92), mf = filter('lowpass', 520, 2);
        lfo(mo.frequency, 9, 3);
        mo.connect(mf); mf.connect(scooter); scooter.connect(sfx);
        layers.scooter = scooter;

        // Vent: a steady roar of rising bubbles.
        const vent = gain(0), vn = loopNoise(false), vf = filter('bandpass', 380, 1.2);
        vn.connect(vf); vf.connect(vent); vent.connect(sfx);
        layers.vent = vent;
    }

    function applyVolumes() {
        if (!ctx) return;
        const t = ctx.currentTime;
        master.gain.setTargetAtTime(vol.master, t, 0.05);
        sfx.gain.setTargetAtTime(vol.effects, t, 0.05);
        ui.gain.setTargetAtTime(vol.effects * 0.8, t, 0.05);
        amb.gain.setTargetAtTime(vol.ambience, t, 0.05);
        musicVol.gain.setTargetAtTime(vol.music, t, 0.05);
    }

    // ---------- Building blocks for one-shots ----------

    /** An oscillator sweeping f0 -> f1 with an attack/decay envelope. */
    function tone(dest, t, type, f0, f1, dur, g, attack) {
        const o = ctx.createOscillator(), e = ctx.createGain();
        o.type = type;
        o.frequency.setValueAtTime(f0, t);
        if (f1 !== f0) o.frequency.exponentialRampToValueAtTime(Math.max(1, f1), t + dur);
        const a = attack || 0.005;
        e.gain.setValueAtTime(0.0001, t);
        e.gain.exponentialRampToValueAtTime(g, t + a);
        e.gain.exponentialRampToValueAtTime(0.0001, t + dur);
        o.connect(e); e.connect(dest);
        o.start(t); o.stop(t + dur + 0.05);
    }

    /** Filtered noise with an envelope; the filter can sweep f0 -> f1. */
    function hiss(dest, t, type, f0, f1, q, dur, g, attack, brown) {
        const s = ctx.createBufferSource(), fl = ctx.createBiquadFilter(), e = ctx.createGain();
        s.buffer = brown ? brownBuf : noiseBuf;
        fl.type = type; fl.Q.value = q;
        fl.frequency.setValueAtTime(f0, t);
        if (f1 !== f0) fl.frequency.exponentialRampToValueAtTime(Math.max(20, f1), t + dur);
        const a = attack || 0.005;
        e.gain.setValueAtTime(0.0001, t);
        e.gain.exponentialRampToValueAtTime(g, t + a);
        e.gain.exponentialRampToValueAtTime(0.0001, t + dur);
        s.connect(fl); fl.connect(e); e.connect(dest);
        s.start(t, Math.random() * 2); s.stop(t + dur + 0.05);
    }

    function bubbles(dest, t, count, spread, g) {
        for (let i = 0; i < count; i++) {
            const at = t + Math.random() * spread, f0 = 260 + Math.random() * 700;
            tone(dest, at, 'sine', f0, f0 * (1.6 + Math.random()), 0.03 + Math.random() * 0.04, g * (0.4 + Math.random() * 0.6), 0.003);
        }
    }

    // ---------- One-shot sounds ----------

    function play(id, v, pan, pitch, muffle) {
        if (!ensure() || hidden) return;
        if (ctx.state === 'suspended') return;
        v = Math.max(0, Math.min(2, v || 1));
        if (v < 0.01) return;
        pitch = pitch || 1;
        const t = ctx.currentTime + 0.005;
        let dest;
        if (UI_SOUNDS.has(id)) dest = ui;
        else {
            dest = sfx;
            if (muffle > 0.02) {
                const m = filter('lowpass', 9000 * Math.pow(0.07, Math.min(1, muffle)), 0.7);
                m.connect(dest); dest = m;
                setTimeout(() => m.disconnect(), 6000);
            }
        }
        if (pan) {
            const p = ctx.createStereoPanner();
            p.pan.value = Math.max(-1, Math.min(1, pan));
            p.connect(dest); dest = p;
            setTimeout(() => p.disconnect(), 6000);
        }
        const g = gain(v); g.connect(dest); dest = g;
        setTimeout(() => g.disconnect(), 6000);
        const P = pitch;

        switch (id) {
            case S.UiMove: tone(dest, t, 'sine', 900 * P, 900 * P, 0.045, 0.12); break;
            case S.UiSelect: tone(dest, t, 'sine', 660, 660, 0.06, 0.16); tone(dest, t + 0.06, 'sine', 990, 990, 0.09, 0.16); break;
            case S.UiBack: tone(dest, t, 'sine', 600, 360, 0.1, 0.14); break;
            case S.Terminal: tone(dest, t, 'square', 1760 * P, 1760 * P, 0.03, 0.05); break;
            case S.Memo:
                tone(dest, t, 'square', 1046, 1046, 0.06, 0.05);
                tone(dest, t + 0.08, 'square', 1318, 1318, 0.09, 0.05);
                break;
            case S.MemoUrgent:
                for (let i = 0; i < 3; i++) tone(dest, t + i * 0.12, 'square', 622, 622, 0.08, 0.08);
                break;
            case S.Denied: tone(dest, t, 'square', 190, 190, 0.11, 0.08); tone(dest, t + 0.14, 'square', 150, 150, 0.16, 0.08); break;
            case S.Torch:
                hiss(dest, t, 'highpass', 3500, 3500, 0.7, 0.02, 0.35);
                tone(dest, t, 'square', 2400, 1800, 0.015, 0.08);
                break;
            case S.PickUp:
                hiss(dest, t, 'bandpass', 1400, 500, 1.2, 0.18, 0.3, 0.02);
                tone(dest, t + 0.03, 'triangle', 420, 640, 0.09, 0.12);
                break;
            case S.Drop:
                tone(dest, t, 'sine', 320, 140, 0.16, 0.25);
                bubbles(dest, t + 0.05, 5, 0.3, 0.08);
                break;
            case S.Deposit:
                // Ka-ching: the Company's favourite sound.
                hiss(dest, t, 'highpass', 5000, 5000, 0.5, 0.08, 0.15);
                tone(dest, t, 'square', 1568, 1568, 0.06, 0.08);
                tone(dest, t + 0.07, 'triangle', 2093, 2093, 0.55, 0.22);
                tone(dest, t + 0.07, 'sine', 4186, 4186, 0.35, 0.05);
                break;
            case S.Buy:
                tone(dest, t, 'triangle', 880, 880, 0.07, 0.15);
                tone(dest, t + 0.07, 'triangle', 1320, 1320, 0.12, 0.15);
                hiss(dest, t + 0.05, 'highpass', 5000, 5000, 0.5, 0.06, 0.1);
                break;
            case S.Winch:
                tone(dest, t, 'sawtooth', 70, 120, 1.3, 0.12, 0.1);
                for (let i = 0; i < 14; i++) hiss(dest, t + i * 0.085, 'bandpass', 2200, 2200, 3, 0.03, 0.18);
                break;
            case S.Flare:
                tone(dest, t, 'sine', 900, 200, 0.06, 0.3);
                hiss(dest, t + 0.03, 'highpass', 2600, 1800, 0.6, 1.6, 0.28, 0.05);
                break;
            case S.NoiseMaker:
                for (let i = 0; i < 8; i++) tone(dest, t + i * 0.08, 'triangle', i % 2 ? 1900 : 1450, i % 2 ? 1700 : 1300, 0.06, 0.18);
                break;
            case S.Harpoon:
                hiss(dest, t, 'bandpass', 900, 300, 1.5, 0.15, 0.6);
                tone(dest, t, 'sine', 200, 55, 0.18, 0.5);
                bubbles(dest, t + 0.05, 8, 0.4, 0.07);
                break;
            case S.HarpoonHit:
                tone(dest, t, 'sine', 140, 45, 0.22, 0.55);
                hiss(dest, t, 'lowpass', 900, 300, 0.8, 0.15, 0.3);
                break;
            case S.Sonar:
                tone(dest, t, 'sine', 1480, 1450, 1.3, 0.3, 0.01);
                tone(dest, t + 0.42, 'sine', 1480, 1450, 0.9, 0.09, 0.01);
                tone(dest, t + 0.84, 'sine', 1480, 1450, 0.7, 0.03, 0.01);
                break;
            case S.Hurt:
                tone(dest, t, 'sine', 95, 38, 0.32, 0.9);
                hiss(dest, t, 'lowpass', 700, 200, 0.7, 0.25, 0.5, 0.005, true);
                break;
            case S.Grab:
                hiss(dest, t, 'bandpass', 300, 900, 5, 0.45, 0.5, 0.03);
                tone(dest, t, 'sawtooth', 70, 55, 0.5, 0.15, 0.05);
                break;
            case S.BreakFree:
                hiss(dest, t, 'bandpass', 1800, 300, 1.5, 0.3, 0.35);
                bubbles(dest, t, 10, 0.4, 0.08);
                break;
            case S.Death:
                tone(dest, t, 'sine', 220, 36, 2.6, 0.45, 0.02);
                hiss(dest, t, 'lowpass', 600, 80, 0.7, 3, 0.5, 0.05, true);
                bubbles(dest, t, 26, 1.4, 0.1);
                break;
            case S.Horn:
                // Ship's horn: two detuned saws through a soft filter.
                for (const hz of [110, 138.6, 110.6]) {
                    const o = ctx.createOscillator(), fl = filter('lowpass', 900, 0.8), e = ctx.createGain();
                    o.type = 'sawtooth'; o.frequency.value = hz * P;
                    e.gain.setValueAtTime(0.0001, t);
                    e.gain.exponentialRampToValueAtTime(0.09, t + 0.15);
                    e.gain.setValueAtTime(0.09, t + 1.6);
                    e.gain.exponentialRampToValueAtTime(0.0001, t + 2.2);
                    o.connect(fl); fl.connect(e); e.connect(dest);
                    o.start(t); o.stop(t + 2.3);
                }
                break;
            case S.Splash:
                hiss(dest, t, 'bandpass', 1400, 400, 0.8, 0.6, 0.45, 0.01);
                bubbles(dest, t + 0.1, 14, 0.6, 0.08);
                break;
            case S.Gasp:
                hiss(dest, t, 'bandpass', 900, 2600, 1.5, 0.4, 0.4, 0.05);
                break;
            case S.Canister:
                hiss(dest, t, 'highpass', 4500, 3000, 0.7, 0.9, 0.3, 0.02);
                break;
            case S.Bell:
                tone(dest, t, 'sine', 784, 784, 1.6, 0.18, 0.005);
                tone(dest, t, 'sine', 1568, 1568, 1.0, 0.06, 0.005);
                tone(dest, t, 'sine', 2350, 2350, 0.5, 0.03, 0.005);
                break;
            case S.JawCry: {
                // A wailing call, wobbling as it falls.
                const o = ctx.createOscillator(), fl = filter('lowpass', 1100, 3), e = ctx.createGain();
                o.type = 'sawtooth';
                o.frequency.setValueAtTime(330 * P, t);
                o.frequency.exponentialRampToValueAtTime(170 * P, t + 1.3);
                const vib = ctx.createOscillator(), vg = gain(14 * P); vib.frequency.value = 7; vib.connect(vg); vg.connect(o.frequency);
                e.gain.setValueAtTime(0.0001, t);
                e.gain.exponentialRampToValueAtTime(0.22, t + 0.15);
                e.gain.exponentialRampToValueAtTime(0.0001, t + 1.4);
                o.connect(fl); fl.connect(e); e.connect(dest);
                o.start(t); vib.start(t); o.stop(t + 1.5); vib.stop(t + 1.5);
                break;
            }
            case S.JawSnap:
                hiss(dest, t, 'highpass', 2500, 2500, 0.7, 0.04, 0.5);
                tone(dest, t, 'square', 220 * P, 60 * P, 0.12, 0.3);
                break;
            case S.Skitter:
                for (let i = 0; i < 18; i++) hiss(dest, t + Math.random() * 0.6, 'bandpass', 3000 + Math.random() * 2500, 3000, 8, 0.02, 0.25);
                break;
            case S.Creak: {
                const o = ctx.createOscillator(), fl = filter('bandpass', 420, 12), e = ctx.createGain();
                o.type = 'sawtooth';
                o.frequency.setValueAtTime(38 * P, t);
                o.frequency.linearRampToValueAtTime(65 * P, t + 0.5);
                o.frequency.linearRampToValueAtTime(30 * P, t + 1.0);
                fl.frequency.setValueAtTime(300, t);
                fl.frequency.exponentialRampToValueAtTime(900, t + 1.0);
                e.gain.setValueAtTime(0.0001, t);
                e.gain.exponentialRampToValueAtTime(0.5, t + 0.1);
                e.gain.exponentialRampToValueAtTime(0.0001, t + 1.1);
                o.connect(fl); fl.connect(e); e.connect(dest);
                o.start(t); o.stop(t + 1.2);
                break;
            }
            case S.Click:
                for (let i = 0; i < 3; i++) hiss(dest, t + i * 0.09 + Math.random() * 0.02, 'bandpass', 2600 * P, 2600 * P, 6, 0.025, 0.4);
                break;
            case S.LeviMoan: {
                const fl = filter('lowpass', 260, 2), e = ctx.createGain();
                for (const hz of [46, 48.5, 92]) {
                    const o = ctx.createOscillator();
                    o.type = hz > 80 ? 'sine' : 'sawtooth';
                    o.frequency.setValueAtTime(hz * P, t);
                    o.frequency.exponentialRampToValueAtTime(hz * 0.7 * P, t + 4);
                    o.connect(fl); o.start(t); o.stop(t + 4.2);
                }
                e.gain.setValueAtTime(0.0001, t);
                e.gain.exponentialRampToValueAtTime(0.8, t + 1.2);
                e.gain.exponentialRampToValueAtTime(0.0001, t + 4.1);
                fl.connect(e); e.connect(dest);
                break;
            }
            case S.LeviRoar:
                hiss(dest, t, 'lowpass', 500, 120, 1, 2.2, 0.9, 0.1, true);
                tone(dest, t, 'sawtooth', 70, 28, 2.0, 0.5, 0.1);
                break;
            case S.Stun:
                tone(dest, t, 'sine', 1300, 280, 0.3, 0.2);
                hiss(dest, t, 'bandpass', 1500, 600, 2, 0.2, 0.2);
                break;
            case S.Bubbles:
                bubbles(dest, t, 12, 0.5, 0.1);
                break;
            case S.Footstep: {
                // A boot on steel grating: a soft thump and a short metallic tick.
                const r = 0.9 + Math.random() * 0.2;
                tone(dest, t, 'sine', 95 * r * P, 60 * r * P, 0.09, 0.35, 0.003);
                hiss(dest, t, 'bandpass', 2400 * r, 1500 * r, 3, 0.06, 0.12, 0.002);
                tone(dest, t + 0.004, 'triangle', 640 * r * P, 600 * r * P, 0.05, 0.04, 0.002);
                break;
            }
            case S.Land:
                tone(dest, t, 'sine', 80 * P, 45 * P, 0.22, 0.6, 0.004);
                hiss(dest, t, 'bandpass', 1800, 900, 2, 0.12, 0.2, 0.002);
                tone(dest, t + 0.01, 'triangle', 420 * P, 380 * P, 0.25, 0.06, 0.003);
                break;
            case S.Climb:
                // Hands on the ladder, water running off you.
                tone(dest, t, 'triangle', 520, 500, 0.08, 0.08, 0.002);
                tone(dest, t + 0.35, 'triangle', 560, 540, 0.08, 0.08, 0.002);
                hiss(dest, t + 0.1, 'highpass', 3000, 2000, 0.6, 0.9, 0.12, 0.05);
                for (let i = 0; i < 6; i++) tone(dest, t + 0.4 + Math.random() * 0.8, 'sine', 1400 + Math.random() * 900, 700, 0.04, 0.04, 0.002);
                break;
        }
    }


    // ---------- Distant sounds ----------
    // Most of the time the sea is silent. Every half a minute or so, something far away
    // makes a noise: more often, and worse, the deeper you are.

    function srand() {
        stingSeed = (stingSeed * 1103515245 + 12345) >>> 0;
        return stingSeed / 4294967296;
    }

    function stingers(t, under, depth01, nearBoat) {
        if (nextSting === 0) { stingSeed = (Math.random() * 1e9) >>> 0; nextSting = t + 10 + srand() * 15; return; }
        if (t < nextSting) return;
        const gap = under ? 34 - 20 * depth01 : 55;
        nextSting = t + gap * (0.6 + srand() * 0.8);
        const pan = (srand() * 2 - 1) * 0.85;
        const p = ctx.createStereoPanner(); p.pan.value = pan;
        const g = gain(under ? 0.5 + 0.5 * depth01 : 0.6);
        const tf = filter('lowpass', under ? 900 - 400 * depth01 : 2600, 0.6);
        g.connect(tf); tf.connect(p); p.connect(ambVerb);
        const dry = gain(0.25); p.connect(dry); dry.connect(amb);
        setTimeout(() => { g.disconnect(); tf.disconnect(); p.disconnect(); dry.disconnect(); }, 14000);
        const r = srand();
        if (!under) {
            // Topside: the boat's hull and gear complaining.
            if (r < 0.5 || nearBoat > 0.3) hullCreak(g, t);
            else distantThud(g, t, 0.6);
            return;
        }
        if (r < 0.22) whaleMoan(g, t, depth01);
        else if (r < 0.42) metalGroan(g, t);
        else if (r < 0.58) knocks(g, t);
        else if (r < 0.72) distantThud(g, t, 1);
        else if (r < 0.86) farPing(g, t);
        else scrape(g, t);
    }

    /** Something very big, very far off, calling. */
    function whaleMoan(dest, t, depth01) {
        const o = ctx.createOscillator(), o2 = ctx.createOscillator(), e = ctx.createGain(), bp = filter('bandpass', 300, 3);
        const base = 70 + srand() * 50 - depth01 * 25, dur = 3.5 + srand() * 3;
        o.type = 'sawtooth'; o2.type = 'sine';
        o.frequency.setValueAtTime(base, t);
        o.frequency.linearRampToValueAtTime(base * (1.4 + srand() * 0.5), t + dur * 0.45);
        o.frequency.linearRampToValueAtTime(base * 0.8, t + dur);
        o2.frequency.setValueAtTime(base * 2.02, t);
        o2.frequency.linearRampToValueAtTime(base * 2.6, t + dur * 0.5);
        o2.frequency.linearRampToValueAtTime(base * 1.7, t + dur);
        bp.frequency.setValueAtTime(220, t); bp.frequency.linearRampToValueAtTime(520, t + dur * 0.5); bp.frequency.linearRampToValueAtTime(180, t + dur);
        const vib = ctx.createOscillator(), vg = gain(base * 0.03); vib.frequency.value = 4.5; vib.connect(vg); vg.connect(o.frequency);
        e.gain.setValueAtTime(0, t); e.gain.linearRampToValueAtTime(0.5, t + dur * 0.3); e.gain.linearRampToValueAtTime(0, t + dur);
        o.connect(bp); o2.connect(bp); bp.connect(e); e.connect(dest);
        for (const n of [o, o2, vib]) { n.start(t); n.stop(t + dur + 0.1); }
    }

    /** A sunken hull somewhere, bending under the pressure. */
    function metalGroan(dest, t) {
        const s = ctx.createBufferSource(); s.buffer = brownBuf; s.loop = true;
        const bp = filter('bandpass', 140, 16), e = ctx.createGain();
        const dur = 2.5 + srand() * 2.5;
        bp.frequency.setValueAtTime(170 + srand() * 80, t);
        bp.frequency.exponentialRampToValueAtTime(50 + srand() * 25, t + dur);
        e.gain.setValueAtTime(0, t); e.gain.linearRampToValueAtTime(3.2, t + dur * 0.3); e.gain.linearRampToValueAtTime(0, t + dur);
        s.connect(bp); bp.connect(e); e.connect(dest);
        s.start(t, srand() * 2); s.stop(t + dur + 0.1);
    }

    /** Knocking on metal. Two to five knocks, unevenly spaced. */
    function knocks(dest, t) {
        const n = 2 + Math.floor(srand() * 4);
        let at = t;
        for (let i = 0; i < n; i++) {
            const o = ctx.createOscillator(), e = ctx.createGain();
            o.type = 'sine';
            o.frequency.setValueAtTime(180 + srand() * 40, at); o.frequency.exponentialRampToValueAtTime(90, at + 0.25);
            e.gain.setValueAtTime(0, at); e.gain.linearRampToValueAtTime(0.8, at + 0.004); e.gain.exponentialRampToValueAtTime(0.001, at + 0.35);
            o.connect(e); e.connect(dest); o.start(at); o.stop(at + 0.4);
            at += 0.35 + srand() * 0.7;
        }
    }

    /** A heavy, distant impact. */
    function distantThud(dest, t, size) {
        const o = ctx.createOscillator(), e = ctx.createGain();
        o.type = 'sine';
        o.frequency.setValueAtTime(48 * (1.2 - 0.2 * size), t); o.frequency.exponentialRampToValueAtTime(26, t + 1.8);
        e.gain.setValueAtTime(0, t); e.gain.linearRampToValueAtTime(0.9 * size, t + 0.02); e.gain.exponentialRampToValueAtTime(0.001, t + 2.6);
        o.connect(e); e.connect(dest); o.start(t); o.stop(t + 2.7);
        hiss(dest, t, 'lowpass', 300, 80, 0.7, 1.6, 0.5 * size, 0.01, true);
    }

    /** A sonar ping from nowhere. Nobody else down here has sonar. */
    function farPing(dest, t) {
        const f0 = 1050 + srand() * 300;
        for (let i = 0; i < 2; i++) {
            const at = t + i * (1.6 + srand());
            const o = ctx.createOscillator(), e = ctx.createGain();
            o.type = 'sine'; o.frequency.setValueAtTime(f0, at); o.frequency.linearRampToValueAtTime(f0 * 0.985, at + 0.6);
            e.gain.setValueAtTime(0, at); e.gain.linearRampToValueAtTime(0.16, at + 0.01); e.gain.exponentialRampToValueAtTime(0.001, at + 0.9);
            o.connect(e); e.connect(dest); o.start(at); o.stop(at + 1);
        }
    }

    /** Something dragging itself along rock. */
    function scrape(dest, t) {
        const dur = 1.8 + srand() * 2;
        const s = ctx.createBufferSource(); s.buffer = noiseBuf; s.loop = true;
        const bp = filter('bandpass', 600, 5), e = ctx.createGain(), am = ctx.createOscillator(), amg = gain(0.5);
        bp.frequency.setValueAtTime(380, t); bp.frequency.linearRampToValueAtTime(900 + srand() * 500, t + dur);
        am.frequency.value = 9 + srand() * 8; am.connect(amg); amg.connect(e.gain);
        e.gain.setValueAtTime(0, t); e.gain.linearRampToValueAtTime(0.7, t + dur * 0.4); e.gain.linearRampToValueAtTime(0, t + dur);
        s.connect(bp); bp.connect(e); e.connect(dest);
        s.start(t, srand() * 2); s.stop(t + dur + 0.1); am.start(t); am.stop(t + dur + 0.1);
    }

    /** The boat's steel creaking as it rolls. */
    function hullCreak(dest, t) {
        const o = ctx.createOscillator(), fl = filter('bandpass', 380, 10), e = ctx.createGain();
        const dur = 0.9 + srand() * 0.8;
        o.type = 'sawtooth';
        o.frequency.setValueAtTime(34 + srand() * 10, t);
        o.frequency.linearRampToValueAtTime(58 + srand() * 20, t + dur * 0.5);
        o.frequency.linearRampToValueAtTime(30, t + dur);
        fl.frequency.setValueAtTime(260, t); fl.frequency.linearRampToValueAtTime(520, t + dur);
        e.gain.setValueAtTime(0, t); e.gain.linearRampToValueAtTime(0.6, t + 0.08); e.gain.linearRampToValueAtTime(0, t + dur);
        o.connect(fl); fl.connect(e); e.connect(dest); o.start(t); o.stop(t + dur + 0.05);
    }


    // ---------- Sea life ----------
    // Every few seconds underwater, something alive makes a noise somewhere around you:
    // snapping shrimp crackling on the reef, dolphins whistling and clicking, fish
    // grunting, whales singing far off, a stream of bubbles. The deeper you go, the fewer
    // friendly voices and the more of the old, wrong sounds (see stingers above).

    function lifeDest(t, under, depth01, level) {
        const pan = (Math.random() * 2 - 1) * 0.9;
        const p = ctx.createStereoPanner(); p.pan.value = pan;
        const g = gain(level);
        const tf = filter('lowpass', 3800 - 2200 * depth01, 0.6);
        g.connect(tf); tf.connect(p);
        const wet = gain(0.6), dry = gain(0.7);
        p.connect(wet); wet.connect(ambVerb); p.connect(dry); dry.connect(amb);
        setTimeout(() => { g.disconnect(); tf.disconnect(); p.disconnect(); wet.disconnect(); dry.disconnect(); }, 16000);
        return g;
    }

    function seaLife(t, depth01) {
        if (nextLife === 0) { nextLife = t + 2 + Math.random() * 3; return; }
        if (t < nextLife) return;
        nextLife = t + 4 + depth01 * 6 + Math.random() * 7;
        const r = Math.random();
        if (depth01 < 0.25) {
            // The reef: busy and alive.
            const g = lifeDest(t, true, depth01, 0.55);
            if (r < 0.3) shrimp(g, t, 1);
            else if (r < 0.5) dolphin(g, t);
            else if (r < 0.65) clickTrain(g, t);
            else if (r < 0.85) fishGrunt(g, t);
            else bubbleStream(g, t);
        } else if (depth01 < 0.6) {
            // The kelp and the wrecks: quieter, bigger animals further off.
            const g = lifeDest(t, true, depth01, 0.5);
            if (r < 0.3) whaleSong(g, t, depth01);
            else if (r < 0.45) fishGrunt(g, t);
            else if (r < 0.6) clickTrain(g, t);
            else if (r < 0.75) shrimp(g, t, 0.5);
            else if (r < 0.88) bubbleStream(g, t);
            else metalGroan(g, t);
        } else {
            // The deep: hardly anything alive, and what there is sounds wrong.
            const g = lifeDest(t, true, depth01, 0.45);
            if (r < 0.35) whaleSong(g, t, depth01);
            else if (r < 0.5) bubbleStream(g, t);
            else if (r < 0.65) clickTrain(g, t, 0.6);
            else if (r < 0.8) knocks(g, t);
            else scrape(g, t);
        }
    }

    /** A burst of sharp clicks on one noise source (cheap: one node, many envelope spikes). */
    function clicks(dest, times, ftype, freq, q, amp) {
        if (!times.length) return;
        const s = ctx.createBufferSource(); s.buffer = noiseBuf; s.loop = true;
        const fl = filter(ftype, freq, q), e = gain(0);
        e.gain.setValueAtTime(0, Math.max(0, times[0][0] - 0.01));
        for (const [tc, a] of times) {
            e.gain.setValueAtTime(amp * a, tc);
            e.gain.setTargetAtTime(0, tc + 0.0008, 0.0025);
        }
        s.connect(fl); fl.connect(e); e.connect(dest);
        const end = times[times.length - 1][0] + 0.1;
        s.start(Math.max(0, times[0][0] - 0.01), Math.random() * 2); s.stop(end);
    }

    /** Snapping shrimp: the reef's endless crackle, swelling and fading. */
    function shrimp(dest, t, density) {
        const dur = 1.5 + Math.random() * 2.5, n = Math.floor((50 + Math.random() * 90) * density);
        const times = [];
        for (let i = 0; i < n; i++) {
            const x = Math.random();
            times.push([t + x * dur, (0.3 + Math.random() * 0.7) * Math.sin(Math.PI * x)]);
        }
        times.sort((a, b) => a[0] - b[0]);
        clicks(dest, times, 'highpass', 2200, 0.7, 0.5);
    }

    /** Echolocation: a click train that speeds up as it closes in on something. */
    function clickTrain(dest, t, level) {
        const n = 18 + Math.floor(Math.random() * 30);
        let at = t, gap = 0.07 + Math.random() * 0.05;
        const times = [];
        for (let i = 0; i < n; i++) { times.push([at, 0.6 + 0.4 * Math.random()]); at += gap; gap *= 0.94 + Math.random() * 0.03; gap = Math.max(0.008, gap); }
        clicks(dest, times, 'bandpass', 1900 + Math.random() * 900, 3, 0.55 * (level || 1));
    }

    /** Dolphins chattering: rising and falling whistles, two or three in a row. */
    function dolphin(dest, t) {
        const n = 1 + Math.floor(Math.random() * 3);
        let at = t;
        for (let i = 0; i < n; i++) {
            const dur = 0.35 + Math.random() * 0.6, f0 = 1500 + Math.random() * 900, f1 = f0 * (0.7 + Math.random() * 0.9);
            const o = ctx.createOscillator(), e = ctx.createGain(), vib = ctx.createOscillator(), vg = gain(f0 * 0.03);
            o.type = 'sine';
            o.frequency.setValueAtTime(f0, at);
            o.frequency.exponentialRampToValueAtTime(Math.max(600, f0 * 1.35), at + dur * 0.4);
            o.frequency.exponentialRampToValueAtTime(Math.max(500, f1), at + dur);
            vib.frequency.value = 9 + Math.random() * 8; vib.connect(vg); vg.connect(o.frequency);
            e.gain.setValueAtTime(0, at); e.gain.linearRampToValueAtTime(0.09, at + 0.04); e.gain.linearRampToValueAtTime(0, at + dur);
            o.connect(e); e.connect(dest);
            o.start(at); vib.start(at); o.stop(at + dur + 0.05); vib.stop(at + dur + 0.05);
            at += dur + 0.1 + Math.random() * 0.4;
        }
        if (Math.random() < 0.5) clickTrain(dest, at + 0.2, 0.6);
    }

    /** A grunting fish: a run of low, buzzy croaks. */
    function fishGrunt(dest, t) {
        const n = 3 + Math.floor(Math.random() * 7), f0 = 80 + Math.random() * 70, lp = filter('lowpass', 420, 2);
        lp.connect(dest);
        let at = t;
        for (let i = 0; i < n; i++) {
            const o = ctx.createOscillator(), e = ctx.createGain();
            o.type = 'square'; o.frequency.setValueAtTime(f0 * (0.95 + Math.random() * 0.1), at);
            o.frequency.linearRampToValueAtTime(f0 * 0.85, at + 0.07);
            e.gain.setValueAtTime(0, at); e.gain.linearRampToValueAtTime(0.25, at + 0.008); e.gain.exponentialRampToValueAtTime(0.001, at + 0.08);
            o.connect(e); e.connect(lp); o.start(at); o.stop(at + 0.1);
            at += 0.09 + Math.random() * 0.05;
        }
    }

    /** A far-off whale singing a short phrase: moans, up-sweeps and a low groan. */
    function whaleSong(dest, t, depth01) {
        const n = 2 + Math.floor(Math.random() * 3);
        let at = t;
        for (let i = 0; i < n; i++) {
            whaleMoan(dest, at, depth01);
            at += 2.2 + Math.random() * 2.5;
        }
    }

    /** Bubbles rising from somewhere: a vent, a wreck breathing out. */
    function bubbleStream(dest, t) {
        bubbles(dest, t, 18 + Math.floor(Math.random() * 20), 1.5 + Math.random() * 2, 0.12);
    }

    // ---------- Horror tracks ----------
    // Every few minutes underwater, a piece of music creeps in for about a minute, then
    // goes. Three pieces, each generated on the fly (so never quite the same twice):
    // "Pressure" (a crushing drone and a slow heartbeat), "Drowned Lullaby" (a warped music
    // box) and "Choir Below" (voices that shouldn't be down here). Music volume.

    function buildHorrorBus() {
        if (!musicVol) buildMusicBus();
        horrorBus = gain(0); horrorBus.connect(musicVol);
        horrorVerb = ctx.createConvolver();
        const len = Math.floor(ctx.sampleRate * 5);
        const ir = ctx.createBuffer(2, len, ctx.sampleRate);
        for (let c = 0; c < 2; c++) {
            const d = new Float32Array(len);
            for (let i = 0; i < len; i++) d[i] = (Math.random() * 2 - 1) * Math.pow(1 - i / len, 2.8);
            writeChannel(ir, c, d);
        }
        horrorVerb.buffer = ir;
        const vt = filter('lowpass', 2000, 0.5), vo = gain(0.7);
        horrorVerb.connect(vt); vt.connect(vo); vo.connect(horrorBus);
    }

    function horror(t, depth01) {
        if (!horrorBus) buildHorrorBus();
        if (nextHorror === 0) { nextHorror = t + 90 + Math.random() * 90; return; }
        if (t < nextHorror || t < horrorUntil) return;
        nextHorror = t + 200 + Math.random() * 200 - depth01 * 60;
        const pick = Math.floor(Math.random() * 3);
        const dur = pick === 0 ? pressure(t) : pick === 1 ? lullaby(t) : choir(t);
        horrorUntil = t + dur;
        horrorBus.gain.cancelScheduledValues(t);
        horrorBus.gain.setValueAtTime(horrorBus.gain.value, t);
        horrorBus.gain.linearRampToValueAtTime(1, t + 0.5);
    }

    function stopHorror(t) {
        if (!horrorBus || horrorUntil <= t) return;
        horrorUntil = 0;
        horrorBus.gain.cancelScheduledValues(t);
        horrorBus.gain.setTargetAtTime(0, t, 0.8);
    }

    /** A gain envelope: 0 -> peak over `rise`, hold, -> 0 by `end` (seconds after t). */
    function swellGain(t, peak, rise, hold, end) {
        const g = ctx.createGain();
        g.gain.setValueAtTime(0, t);
        g.gain.linearRampToValueAtTime(peak, t + rise);
        g.gain.setValueAtTime(peak, t + hold);
        g.gain.linearRampToValueAtTime(0, t + end);
        return g;
    }

    function horrorOut(node, wet) {
        node.connect(horrorBus);
        const w = gain(wet === undefined ? 0.8 : wet); node.connect(w); w.connect(horrorVerb);
    }

    /** "Pressure": a crushing low drone, glassy beating up high, a slow heartbeat. ~50 s. */
    function pressure(t) {
        const D = 50;
        const g = swellGain(t, 0.2, 18, 38, D), lp = filter('lowpass', 70, 1.4);
        lp.frequency.setValueAtTime(70, t); lp.frequency.linearRampToValueAtTime(420, t + 30); lp.frequency.linearRampToValueAtTime(90, t + D);
        for (const [m, det] of [[26, -7], [26, 6], [27, 0], [33, 3]]) {
            const o = ctx.createOscillator(); o.type = 'sawtooth'; o.frequency.value = hz(m); o.detune.value = det;
            o.connect(lp); o.start(t); o.stop(t + D + 0.2);
        }
        lp.connect(g); horrorOut(g, 0.6);
        const glass = swellGain(t + 12, 0.018, 18, 30, D - 12);
        for (const m of [88, 89]) {
            const o = ctx.createOscillator(); o.type = 'sine'; o.frequency.value = hz(m);
            const v = ctx.createOscillator(), vg = gain(5); v.frequency.value = 4 + Math.random() * 2; v.connect(vg); vg.connect(o.frequency);
            o.connect(glass); o.start(t + 12); v.start(t + 12); o.stop(t + D); v.stop(t + D);
        }
        horrorOut(glass, 1);
        for (let at = 10, k = 0; at < D - 6; at += 2.4 - Math.min(1, k * 0.04), k++) {
            const o = ctx.createOscillator(), e = ctx.createGain(), lvl = 0.12 + 0.25 * Math.min(1, k / 12);
            o.type = 'sine'; o.frequency.setValueAtTime(58, t + at); o.frequency.exponentialRampToValueAtTime(30, t + at + 0.35);
            e.gain.setValueAtTime(0, t + at); e.gain.linearRampToValueAtTime(lvl, t + at + 0.01); e.gain.exponentialRampToValueAtTime(0.001, t + at + 0.45);
            o.connect(e); horrorOut(e, 0.3); o.start(t + at); o.stop(t + at + 0.5);
        }
        const b = ctx.createOscillator(), be = ctx.createGain();
        b.type = 'sine'; b.frequency.setValueAtTime(50, t + D - 5); b.frequency.exponentialRampToValueAtTime(24, t + D - 2);
        be.gain.setValueAtTime(0, t + D - 5); be.gain.linearRampToValueAtTime(0.45, t + D - 4.97); be.gain.exponentialRampToValueAtTime(0.001, t + D - 1.5);
        b.connect(be); horrorOut(be, 1); b.start(t + D - 5); b.stop(t + D - 1.4);
        return D;
    }

    /** "Drowned Lullaby": a music box, out of tune and sagging, over a low pad. ~46 s. */
    function lullaby(t) {
        const D = 46;
        const pad = swellGain(t, 0.05, 8, 38, D), plp = filter('lowpass', 600, 0.7);
        for (const m of [38, 45, 50, 53]) for (const det of [-9, 9]) {
            const o = ctx.createOscillator(); o.type = 'triangle'; o.frequency.value = hz(m); o.detune.value = det;
            o.connect(plp); o.start(t); o.stop(t + D + 0.1);
        }
        plp.connect(pad); horrorOut(pad, 0.7);
        const tune = [74, 77, 81, 79, 77, 76, 74, 73, 74, 77, 82, 81, 79, 77, 76, 77, 74];
        let at = 3, i = 0, step = 1.25;
        while (at < D - 4) {
            const m = tune[i % tune.length], sag = 1 + Math.min(0.5, at / D * 0.5);
            const f0 = hz(m) * Math.pow(2, (Math.random() - 0.5) * 0.06) / Math.pow(1.03, at / 10);
            const e = ctx.createGain();
            e.gain.setValueAtTime(0, t + at); e.gain.linearRampToValueAtTime(0.07, t + at + 0.004); e.gain.exponentialRampToValueAtTime(0.0008, t + at + 2.4);
            for (const [mul, lv] of [[1, 1], [2.76, 0.2], [5.4, 0.05]]) {
                const o = ctx.createOscillator(); o.type = 'sine';
                o.frequency.setValueAtTime(f0 * mul, t + at); o.frequency.exponentialRampToValueAtTime(f0 * mul * 0.97, t + at + 2.2);
                const og = gain(lv); o.connect(og); og.connect(e); o.start(t + at); o.stop(t + at + 2.5);
            }
            horrorOut(e, 1);
            at += step * sag * (Math.random() < 0.2 ? 1.5 : 1);
            i++;
        }
        return D;
    }

    /** "Choir Below": slow, close-clustered voices that drift and fall. ~56 s. */
    function choir(t) {
        const D = 56;
        const notes = [50, 51, 55, 56];
        notes.forEach((m, i) => {
            const start = t + i * 6, end = t + D;
            const o = ctx.createOscillator(); o.type = 'sawtooth';
            o.frequency.setValueAtTime(hz(m), start);
            o.frequency.setValueAtTime(hz(m), t + 34);
            o.frequency.exponentialRampToValueAtTime(hz(m - 5), t + 46);
            const v = ctx.createOscillator(), vg = gain(hz(m) * 0.012); v.frequency.value = 4.6 + Math.random(); v.connect(vg); vg.connect(o.frequency);
            const e = swellGain(start, 0.035, 9, D - i * 6 - 10, D - i * 6);
            // Formants: "ah" opening to "oo".
            for (const [fa, fo, lv] of [[700, 320, 1], [1220, 870, 0.5], [2600, 2240, 0.2]]) {
                const bp = filter('bandpass', fa, 9); bp.frequency.setValueAtTime(fa, start); bp.frequency.linearRampToValueAtTime(fo, t + 40);
                const bg = gain(lv * 3); o.connect(bp); bp.connect(bg); bg.connect(e);
            }
            horrorOut(e, 1);
            o.start(start); v.start(start); o.stop(end); v.stop(end);
        });
        const b = ctx.createOscillator(), be = ctx.createGain();
        b.type = 'sine'; b.frequency.setValueAtTime(46, t); b.frequency.exponentialRampToValueAtTime(25, t + 3);
        be.gain.setValueAtTime(0, t); be.gain.linearRampToValueAtTime(0.35, t + 0.03); be.gain.exponentialRampToValueAtTime(0.001, t + 4);
        b.connect(be); horrorOut(be, 1); b.start(t); b.stop(t + 4.1);
        return D;
    }

    // ---------- Menu music ----------
    // "Company Hold Music": a slow, cold piece for the title screen and between shifts.
    // A low drone with a creeping tritone, a minor chord loop (Dm, Bb, Gm, A with a flat
    // ninth), an out-of-tune music box echoing into the dark, and now and then a distant
    // hull groaning or something very large booming far below. Composed on the fly from
    // a seeded sequence, so it never quite repeats.

    const BEAT = 1.15;                 // seconds per beat (about 52 bpm)
    const BAR = 4;                     // beats per bar
    const CHORD_BARS = 2;              // bars per chord
    const hz = m => 440 * Math.pow(2, (m - 69) / 12);
    // MIDI notes: each chord as a low voicing for the pad.
    const CHORDS = [
        [50, 53, 57, 62],              // D minor
        [46, 50, 53, 58],              // B flat
        [43, 46, 50, 55],              // G minor
        [45, 49, 55, 58],              // A7 (flat 9): the unresolved one
    ];
    // Music box notes per chord (D harmonic minor, high up).
    const BOX = [
        [74, 77, 81, 86, 84, 76],
        [70, 74, 77, 82, 81, 79],
        [67, 70, 74, 79, 77, 82],
        [73, 76, 79, 82, 81, 85],
    ];
    let musicOn = false, musicNext = 0, musicBeat = 0, musicSeed = 1, drone = null;

    function buildMusicBus() {
        musicVol = gain(vol.music); musicVol.connect(master);
        musicBus = gain(0); musicBus.connect(musicVol);
        musicDry = gain(1); musicDry.connect(musicBus);
        // A long, dark reverb: an impulse of decaying noise, generated once.
        musicVerb = ctx.createConvolver();
        const len = Math.floor(ctx.sampleRate * 4.5);
        const ir = ctx.createBuffer(2, len, ctx.sampleRate);
        for (let c = 0; c < 2; c++) {
            const d = new Float32Array(len);
            for (let i = 0; i < len; i++) d[i] = (Math.random() * 2 - 1) * Math.pow(1 - i / len, 3.2);
            writeChannel(ir, c, d);
        }
        musicVerb.buffer = ir;
        const verbOut = gain(0.55), verbTone = filter('lowpass', 2400, 0.5);
        musicVerb.connect(verbTone); verbTone.connect(verbOut); verbOut.connect(musicBus);
        // An echo for the music box, getting darker with each repeat.
        musicEcho = ctx.createDelay(2); musicEcho.delayTime.value = BEAT * 0.75;
        const fb = gain(0.42), fbTone = filter('lowpass', 1800, 0.7);
        musicEcho.connect(fbTone); fbTone.connect(fb); fb.connect(musicEcho);
        fbTone.connect(musicDry); fbTone.connect(musicVerb);
    }

    function rand() {
        // Small seeded generator so the piece varies but stays musical.
        musicSeed = (musicSeed * 1664525 + 1013904223) >>> 0;
        return musicSeed / 4294967296;
    }

    function startDrone(t) {
        // D and A far below, plus a G sharp (the tritone) that drifts in and out.
        const g = gain(0), lp = filter('lowpass', 180, 1.2);
        lfo(lp.frequency, 0.045, 70);
        const voices = [];
        for (const [m, det, lvl] of [[26, -6, 0.5], [26, 7, 0.5], [33, 0, 0.35]]) {
            const o = osc('sawtooth', hz(m)); o.detune.value = det;
            const og = gain(lvl); o.connect(og); og.connect(lp); voices.push(o);
        }
        const tri = osc('sine', hz(32)), trig = gain(0);
        lfo(trig.gain, 0.031, 0.12);
        tri.connect(trig); trig.connect(lp); voices.push(tri);
        lp.connect(g); g.connect(musicDry); g.connect(musicVerb);
        g.gain.setTargetAtTime(0.16, t, 3);
        drone = { g, voices };
    }

    function stopDrone(t) {
        if (!drone) return;
        const d = drone; drone = null;
        d.g.gain.setTargetAtTime(0, t, 1);
        setTimeout(() => { for (const o of d.voices) { try { o.stop(); } catch { } } }, 6000);
    }

    /** A slow pad chord: detuned triangles, swelling in and fading out. */
    function padChord(t, notes, dur, level) {
        const g = ctx.createGain(), lp = filter('lowpass', 900, 0.8);
        g.gain.setValueAtTime(0, t);
        g.gain.linearRampToValueAtTime(level, t + dur * 0.35);
        g.gain.setValueAtTime(level, t + dur * 0.7);
        g.gain.linearRampToValueAtTime(0, t + dur + 1.5);
        lp.frequency.setValueAtTime(500, t);
        lp.frequency.linearRampToValueAtTime(1100, t + dur * 0.5);
        lp.frequency.linearRampToValueAtTime(600, t + dur);
        for (const m of notes) {
            for (const det of [-8, 8]) {
                const o = ctx.createOscillator(); o.type = 'triangle';
                o.frequency.value = hz(m); o.detune.value = det + (rand() - 0.5) * 6;
                o.connect(lp); o.start(t); o.stop(t + dur + 1.6);
            }
        }
        lp.connect(g); g.connect(musicDry); g.connect(musicVerb);
    }

    /** One music-box note: a bell-ish sine pair, slightly out of tune, into the echo. */
    function boxNote(t, m, level) {
        const f0 = hz(m) * Math.pow(2, (rand() - 0.5) * 0.03);
        const e = ctx.createGain();
        e.gain.setValueAtTime(0, t);
        e.gain.linearRampToValueAtTime(level, t + 0.004);
        e.gain.exponentialRampToValueAtTime(0.0008, t + 2.6);
        for (const [mul, lv] of [[1, 1], [2.76, 0.22], [5.4, 0.06]]) {
            const o = ctx.createOscillator(); o.type = 'sine'; o.frequency.value = f0 * mul;
            const og = gain(lv); o.connect(og); og.connect(e);
            o.start(t); o.stop(t + 2.7);
        }
        e.connect(musicDry); e.connect(musicEcho); e.connect(musicVerb);
    }

    /** A thin, high, wavering pair a semitone apart: the sound of being watched. */
    function whine(t, dur) {
        const g = ctx.createGain();
        g.gain.setValueAtTime(0, t);
        g.gain.linearRampToValueAtTime(0.012, t + dur * 0.5);
        g.gain.linearRampToValueAtTime(0, t + dur);
        for (const m of [86, 87]) {
            const o = ctx.createOscillator(); o.type = 'sine'; o.frequency.value = hz(m);
            const v = ctx.createOscillator(), vg = gain(4); v.frequency.value = 5 + rand();
            v.connect(vg); vg.connect(o.frequency); v.start(t); v.stop(t + dur);
            o.connect(g); o.start(t); o.stop(t + dur);
        }
        g.connect(musicVerb); g.connect(musicDry);
    }

    /** Something enormous, very far below. */
    function boom(t) {
        const o = ctx.createOscillator(), e = ctx.createGain();
        o.type = 'sine';
        o.frequency.setValueAtTime(52, t);
        o.frequency.exponentialRampToValueAtTime(27, t + 2.4);
        e.gain.setValueAtTime(0, t);
        e.gain.linearRampToValueAtTime(0.38, t + 0.03);
        e.gain.exponentialRampToValueAtTime(0.001, t + 3.2);
        o.connect(e); e.connect(musicDry); e.connect(musicVerb);
        o.start(t); o.stop(t + 3.3);
        hiss(musicVerb, t, 'lowpass', 220, 60, 0.7, 1.4, 0.25, 0.01, true);
    }

    /** A hull somewhere, bending under the pressure. */
    function groan(t) {
        const s = ctx.createBufferSource(); s.buffer = brownBuf; s.loop = true;
        const bp = filter('bandpass', 140, 14), e = ctx.createGain();
        const dur = 2.5 + rand() * 2;
        bp.frequency.setValueAtTime(150 + rand() * 60, t);
        bp.frequency.exponentialRampToValueAtTime(55 + rand() * 20, t + dur);
        e.gain.setValueAtTime(0, t);
        e.gain.linearRampToValueAtTime(1.6, t + dur * 0.3);
        e.gain.linearRampToValueAtTime(0, t + dur);
        s.connect(bp); bp.connect(e); e.connect(musicVerb); e.connect(musicDry);
        s.start(t, rand() * 2); s.stop(t + dur + 0.1);
    }

    function scheduleBeat(t, beat) {
        const barBeat = beat % BAR;
        const bar = Math.floor(beat / BAR);
        const chord = Math.floor(bar / CHORD_BARS) % CHORDS.length;
        const chordStart = barBeat === 0 && bar % CHORD_BARS === 0;
        const loopStart = chordStart && chord === 0;

        if (chordStart) padChord(t, CHORDS[chord], BEAT * BAR * CHORD_BARS, chord === 3 ? 0.05 : 0.04);
        if (loopStart && bar > 0) boom(t);
        if (chordStart && chord === 3) whine(t + BEAT, BEAT * 6);
        // The music box: sparse, a little more restless on the last chord.
        const busy = chord === 3 ? 0.55 : 0.38;
        if (bar > 0 && rand() < busy) {
            const notes = BOX[chord];
            boxNote(t + (rand() < 0.3 ? BEAT * 0.5 : 0), notes[Math.floor(rand() * notes.length)], 0.07);
        }
        if (rand() < 0.035) groan(t + rand() * BEAT);
    }

    function music(on, t) {
        if (on && !musicOn) {
            musicOn = true;
            musicBeat = 0;
            musicNext = t + 0.2;
            musicSeed = (Math.random() * 4294967296) >>> 0;
            musicBus.gain.setTargetAtTime(1, t, 1.2);
            startDrone(t);
        } else if (!on && musicOn) {
            musicOn = false;
            musicBus.gain.setTargetAtTime(0, t, 0.6);
            stopDrone(t);
        }
        if (!musicOn) return;
        // Schedule a little ahead so the timing holds even when frames stutter.
        while (musicNext < t + 0.3) {
            scheduleBeat(musicNext, musicBeat++);
            musicNext += BEAT;
        }
        // Back from a hidden tab: don't try to catch up on every missed beat.
        if (musicNext < t) musicNext = t + 0.1;
    }

    // ---------- The continuous layer, driven each frame ----------

    function frame(view) {
        if (!ensure()) return;
        if (view && view.copyTo) view.copyTo(f); else if (view) f.set(view.slice ? view.slice() : view);
        if (ctx.state !== 'running') {
            if (!hidden && performance.now() - lastResumeTry > 1000) resume();
            return;
        }
        const t = ctx.currentTime;
        lastFrame = t;
        const inGame = f[F_IN_GAME] > 0.5, under = inGame && f[F_UNDERWATER] > 0.5;
        const dead = f[F_DEAD] > 0.5, duck = f[F_DUCK];
        const depth = f[F_DEPTH], depth01 = Math.min(1, depth / 160);
        const k = 0.25; // smoothing time

        // Underwater everything is muffled, more so the deeper you go (and when you're drowning).
        let cutoff = under ? 1500 - 700 * depth01 : 18000;
        if (f[F_OUT_OF_AIR] > 0.5) cutoff *= 0.55;
        water.frequency.setTargetAtTime(cutoff, t, 0.15);

        const d = 1 - 0.6 * duck;
        const menu = f[F_MENU] > 0.5;
        // On the menus there's only the music.
        music(menu, t);
        // The engine, when you're on or beside the boat.
        set(layers.engine, inGame && !menu ? f[F_BOAT] * f[F_BOAT] * 0.09 * d : 0, t, 0.8);
        // Underwater, the distant sounds come through the water filter; topside, the air.
        layers.verbOut.gain.setTargetAtTime(under ? 1.1 : 0.7, t, 0.5);
        if (inGame && !menu && !dead) stingers(t, under, depth01, f[F_BOAT]);
        else nextSting = Math.max(nextSting, t + 8);
        set(layers.swish, under && !dead ? Math.min(0.08, Math.max(0, f[F_SPEED] - 2.5) * 0.02) * d : 0, t, k);
        layers.swishFilter.frequency.setTargetAtTime(160 + f[F_SPEED] * 25, t, k);
        set(layers.sea, under && !dead && !menu ? (0.05 + 0.04 * depth01) * d : 0, t, 1.5);
        if (under && !menu && !dead) { seaLife(t, depth01); horror(t, depth01); }
        else { nextLife = Math.max(nextLife, t + 3); if (nextHorror) nextHorror = Math.max(nextHorror, t + 30); }
        if (menu || dead || !inGame) stopHorror(t);
        set(layers.dread, inGame ? Math.min(0.15, f[F_FEAR] * 0.2) * d : 0, t, 1.2);
        set(layers.levi, inGame ? Math.pow(f[F_LEVI], 1.5) * 0.35 * d : 0, t, 0.8);
        set(layers.swarm, inGame && f[F_SWARM] > 0.5 ? 0.35 : 0, t, 0.1);
        set(layers.scooter, under && f[F_SCOOTER] > 0.5 ? 0.12 : 0, t, 0.08);
        set(layers.vent, under && f[F_VENT] > 0.5 ? 0.22 : 0, t, 0.4);

        if (!inGame || dead || duck > 0.5) { nextBreath = t + 0.5; return; }

        // Breathing through the regulator: a hiss in, a stream of bubbles out.
        // Faster when sprinting or scared; nothing while holding your breath.
        if (under && f[F_OUT_OF_AIR] < 0.5) {
            if (t >= nextBreath) {
                const bpm = 13 + f[F_SPRINT] * 7 + f[F_FEAR] * 10;
                const period = 60 / bpm;
                const inhale = period * 0.38, exhale = period * 0.45;
                hiss(sfx, t, 'bandpass', 1150, 1450, 2.2, inhale, 0.03, inhale * 0.4);
                hiss(sfx, t + inhale + 0.1, 'lowpass', 500, 300, 0.8, exhale, 0.08, 0.08, true);
                bubbles(sfx, t + inhale + 0.1, Math.round(9 + f[F_SPRINT] * 5), exhale, 0.05);
                nextBreath = t + period;
            }
        } else nextBreath = Math.max(nextBreath, t + 0.6);

        // Heartbeat when scared or short of air.
        const air = f[F_AIR], stress = Math.max(f[F_FEAR], air < 0.3 ? (0.3 - air) * 3 : 0, f[F_OUT_OF_AIR] > 0.5 ? 1 : 0, f[F_GRABBED]);
        if (stress > 0.25 && t >= nextBeat) {
            const g = 0.15 + 0.3 * Math.min(1, stress);
            tone(amb, t, 'sine', 70, 38, 0.14, g);
            tone(amb, t + 0.2, 'sine', 60, 34, 0.12, g * 0.6);
            nextBeat = t + 60 / Math.max(50, f[F_PULSE]);
        } else if (stress <= 0.25) nextBeat = Math.max(nextBeat, t);

        // Low-air alarm on the gauge.
        if (under && air < 0.25) {
            if (t >= nextAlarm) {
                const urgent = air < 0.1 || f[F_OUT_OF_AIR] > 0.5;
                tone(ui, t, 'square', 1250, 1250, 0.07, 0.06);
                if (urgent) tone(ui, t + 0.12, 'square', 1250, 1250, 0.07, 0.06);
                nextAlarm = t + (urgent ? 0.7 : 1.4);
            }
        }

        // Vents: big bubbles gulping past.
        if (under && f[F_VENT] > 0.5 && t >= nextVentBubble) {
            bubbles(sfx, t, 4, 0.3, 0.12);
            nextVentBubble = t + 0.25 + Math.random() * 0.4;
        }
    }

    function set(node, v, t, tc) { node.gain.setTargetAtTime(v, t, tc); }

    // ---------- Wiring ----------

    function resume() {
        if (!ctx || ctx.state === 'running' || ctx.state === 'closed') return;
        lastResumeTry = performance.now();
        const p = ctx.resume();
        if (p && p.catch) p.catch(() => { });
    }

    function unlock() {
        gestured = true;
        if (!ensure()) return;
        resume();
    }

    // If the browser still holds the sound back a couple of seconds after the player has
    // clicked or pressed a key (a site setting, a privacy shield), say so, and offer a button:
    // clicking it is a fresh gesture, which is what most browsers wait for.
    let notice = null, blockedSince = 0;
    function checkBlocked() {
        const blocked = gestured && !hidden && (!ctx || ctx.state !== 'running');
        const now = performance.now();
        if (!blocked) { blockedSince = 0; if (notice) notice.hidden = true; return; }
        if (!blockedSince) { blockedSince = now; return; }
        if (now - blockedSince < 2500) return;
        if (!notice) {
            notice = document.createElement('button');
            notice.id = 'dc-sound-blocked';
            notice.type = 'button';
            notice.textContent = '🔇 Your browser is blocking the sound. Click here to turn it on.';
            notice.addEventListener('click', (e) => { e.stopPropagation(); unlock(); });
            document.body.appendChild(notice);
        }
        notice.hidden = false;
    }
    setInterval(checkBlocked, 500);
    // Capture phase on window, so nothing further down (the canvas, the game, the menus)
    // can stop the gesture reaching us. Every event the browsers count as a user gesture.
    for (const ev of ['pointerdown', 'mousedown', 'pointerup', 'mouseup', 'click', 'keydown', 'keyup', 'touchstart', 'touchend'])
        window.addEventListener(ev, unlock, { capture: true, passive: true });

    document.addEventListener('visibilitychange', () => {
        hidden = document.hidden;
        if (!ctx) return;
        out.gain.setTargetAtTime(hidden ? 0 : 1, ctx.currentTime, 0.1);
    });

    window.dcAudio = {
        frame,
        play,
        setVolumes(m, e, a, mu) {
            vol.master = m; vol.effects = e; vol.ambience = a;
            if (mu !== undefined) vol.music = mu;
            applyVolumes();
        },
        // Testing aid: start a horror track now (0, 1 or 2) or play a sea-life sound.
        testHorror(i) { if (!ensure() || ctx.state !== 'running') return 0; if (!horrorBus) buildHorrorBus(); const t = ctx.currentTime; const d = i === 0 ? pressure(t) : i === 1 ? lullaby(t) : choir(t); horrorUntil = t + d; horrorBus.gain.setTargetAtTime(1, t, 0.1); return d; },
        testLife(i) {
            if (!ensure() || ctx.state !== 'running') return '';
            const t = ctx.currentTime + 0.05, g = lifeDest(t, true, 0.2, 0.55);
            const all = [shrimp, dolphin, clickTrain, fishGrunt, whaleSong, bubbleStream];
            const f = all[i % all.length];
            f(g, t, f === shrimp ? 1 : f === whaleSong ? 0.3 : undefined);
            return f.name;
        },
        // Testing aid: is the audio graph running?
        status() { return ctx ? ctx.state : gestured ? 'none' : 'waiting for a click or key'; },
        // Testing aid: loudness of what's playing right now (RMS, 0..1).
        level() {
            if (!meter) return 0;
            const d = new Float32Array(meter.fftSize);
            meter.getFloatTimeDomainData(d);
            let sum = 0;
            for (let i = 0; i < d.length; i++) sum += d[i] * d[i];
            return Math.sqrt(sum / d.length);
        },
    };
})();
