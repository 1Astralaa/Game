// DEEP CONTRACT: on-screen controls for phones and tablets.
// Left side: a floating stick to swim (push past the ring to sprint). Right side: drag to
// look. Buttons for up/down, use, the action button (labelled with what it does), drop,
// torch (once you own one), map, pause and full screen. The game reads the state once a
// frame through dcTouch.read(view) (a Float64 view, see InputManager.cs) and keeps the
// buttons in step through dcTouch.setContext.
(function () {
    'use strict';

    // Bits in the held / pressed masks (keep in step with InputManager.cs).
    const B = { up: 1, down: 2, use: 4, interact: 8, drop: 16, torch: 32, map: 64, pause: 128, sprint: 256, scan: 512 };

    const st = {
        active: false,
        moveX: 0, moveY: 0, lookX: 0, lookY: 0,
        held: 0, pressed: 0,
        stickId: -1, stickX: 0, stickY: 0,
        lookId: -1, lastX: 0, lastY: 0,
        buttons: new Map(), // pointerId -> bit
    };
    const STICK_RADIUS = 58;

    let root, stickBase, stickKnob, actBtn, torchBtn;

    function build() {
        root = document.createElement('div');
        root.id = 'touch-ui';
        root.innerHTML = `
            <div class="t-stick"><div class="t-knob"></div></div>
            <div class="t-btn t-up" data-b="up">▲</div>
            <div class="t-btn t-down" data-b="down">▼</div>
            <div class="t-btn t-use" data-b="use">USE</div>
            <div class="t-btn t-interact idle" data-b="interact"><span>ACT</span></div>
            <div class="t-btn t-drop" data-b="drop">DROP</div>
            <div class="t-btn t-torch" data-b="torch" hidden>TORCH</div>
            <div class="t-btn t-scan" data-b="scan">SCAN</div>
            <div class="t-top">
                <div class="t-btn t-map" data-b="map">MAP</div>
                <div class="t-btn t-pause" data-b="pause">❚❚</div>
                <div class="t-btn t-full" data-full="1">⛶</div>
            </div>
            <div class="t-help">Left thumb: swim (push past the ring to sprint) · Right thumb: look</div>`;
        const holder = document.getElementById('canvasHolder');
        (holder && holder.parentNode ? holder.parentNode : document.body).insertBefore(root, holder ? holder.nextSibling : null);
        stickBase = root.querySelector('.t-stick');
        stickKnob = root.querySelector('.t-knob');
        actBtn = root.querySelector('.t-interact');
        torchBtn = root.querySelector('.t-torch');

        root.addEventListener('pointerdown', down, { passive: false });
        root.addEventListener('pointermove', move, { passive: false });
        root.addEventListener('pointerup', up, { passive: false });
        root.addEventListener('pointercancel', up, { passive: false });
        root.addEventListener('contextmenu', e => e.preventDefault());
        // Stop the page from scrolling or zooming while you play.
        root.addEventListener('touchstart', e => e.preventDefault(), { passive: false });
        root.addEventListener('touchmove', e => e.preventDefault(), { passive: false });
        setActive(st.active);
    }

    function down(e) {
        e.preventDefault();
        const btn = e.target.closest && e.target.closest('.t-btn');
        try { root.setPointerCapture(e.pointerId); } catch { }
        if (btn) {
            if (btn.dataset.full) { toggleFullscreen(); return; }
            const bit = B[btn.dataset.b];
            st.buttons.set(e.pointerId, bit);
            st.held |= bit;
            st.pressed |= bit;
            btn.classList.add('on');
            return;
        }
        if (e.clientX < window.innerWidth * 0.42 && st.stickId < 0) {
            st.stickId = e.pointerId;
            st.stickX = e.clientX; st.stickY = e.clientY;
            stickBase.style.left = e.clientX + 'px';
            stickBase.style.top = e.clientY + 'px';
            stickBase.classList.add('on');
            stickKnob.style.transform = 'translate(-50%, -50%)';
            st.moveX = st.moveY = 0;
        } else if (st.lookId < 0) {
            st.lookId = e.pointerId;
            st.lastX = e.clientX; st.lastY = e.clientY;
        }
    }

    function move(e) {
        if (e.pointerId === st.stickId) {
            e.preventDefault();
            let dx = e.clientX - st.stickX, dy = e.clientY - st.stickY;
            const len = Math.hypot(dx, dy);
            if (len > STICK_RADIUS) { dx *= STICK_RADIUS / len; dy *= STICK_RADIUS / len; }
            st.moveX = dx / STICK_RADIUS;
            st.moveY = -dy / STICK_RADIUS;
            const sprint = len > STICK_RADIUS * 1.15;
            if (sprint) st.held |= B.sprint; else st.held &= ~B.sprint;
            stickBase.classList.toggle('sprint', sprint);
            stickKnob.style.transform = `translate(calc(-50% + ${dx}px), calc(-50% + ${dy}px))`;
        } else if (e.pointerId === st.lookId) {
            e.preventDefault();
            st.lookX += e.clientX - st.lastX;
            st.lookY += e.clientY - st.lastY;
            st.lastX = e.clientX; st.lastY = e.clientY;
        }
    }

    function up(e) {
        if (st.buttons.has(e.pointerId)) {
            const bit = st.buttons.get(e.pointerId);
            st.buttons.delete(e.pointerId);
            let still = false;
            for (const b of st.buttons.values()) if (b === bit) still = true;
            if (!still) {
                st.held &= ~bit;
                const el = root.querySelector(`.t-btn[data-b="${Object.keys(B).find(k => B[k] === bit)}"]`);
                if (el) el.classList.remove('on');
            }
        }
        if (e.pointerId === st.stickId) {
            st.stickId = -1;
            st.moveX = st.moveY = 0;
            st.held &= ~B.sprint;
            stickBase.classList.remove('on', 'sprint');
        }
        if (e.pointerId === st.lookId) st.lookId = -1;
    }

    function reset() {
        st.moveX = st.moveY = st.lookX = st.lookY = 0;
        st.held = st.pressed = 0;
        st.stickId = st.lookId = -1;
        st.buttons.clear();
        if (root) {
            stickBase.classList.remove('on', 'sprint');
            for (const el of root.querySelectorAll('.t-btn.on')) el.classList.remove('on');
        }
    }

    function setActive(on) {
        st.active = on;
        if (!on) reset();
        if (root) root.classList.toggle('active', on);
        // Lets the HUD make room for the buttons (see .dc-touch in the stylesheets).
        document.body.classList.toggle('dc-touch', on);
    }

    function setContext(torch, action) {
        if (!root) return;
        torchBtn.hidden = !torch;
        actBtn.classList.toggle('idle', !action);
        actBtn.classList.toggle('long', !!action && action.length > 5);
        actBtn.firstElementChild.textContent = action || 'ACT';
    }

    function toggleFullscreen() {
        const d = document;
        if (d.fullscreenElement || d.webkitFullscreenElement) (d.exitFullscreen || d.webkitExitFullscreen).call(d);
        else {
            const el = d.documentElement;
            const req = el.requestFullscreen || el.webkitRequestFullscreen;
            if (req) {
                const p = req.call(el, { navigationUI: 'hide' });
                if (p && p.then) p.then(() => { try { screen.orientation.lock('landscape').catch(() => { }); } catch { } }).catch(() => { });
            }
        }
    }

    const out = new Float64Array(6);

    window.dcTouch = {
        setActive(on) { if (on !== st.active) setActive(on); },
        setContext,
        // [moveX, moveForward, lookDX (px), lookDY (px), held mask, pressed mask]
        read(view) {
            out[0] = st.moveX; out[1] = st.moveY; out[2] = st.lookX; out[3] = st.lookY;
            out[4] = st.held; out[5] = st.pressed;
            st.lookX = st.lookY = 0; st.pressed = 0;
            view.set(out);
        },
    };

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', build);
    else build();
})();
