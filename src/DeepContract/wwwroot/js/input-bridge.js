// DEEP CONTRACT: browser input helpers.
// KNI already reads the keyboard, mouse buttons and gamepads. This adds the bits it can't
// do: Pointer Lock mouse-look deltas, spotting touch input (for device auto-detection)
// and the canvas render scale. The C# side calls these through [JSImport].
(function () {
    'use strict';

    const state = {
        dx: 0,
        dy: 0,
        wantLock: false,
        touched: false,
        mouseActive: false,
        renderScale: 1,
        releasedByGame: false,
    };

    function canvas() { return document.getElementById('theCanvas'); }

    // Called from index.html on load and window resize.
    function resizeCanvas() {
        const c = canvas();
        const holder = document.getElementById('canvasHolder');
        if (!c || !holder) return;
        const scale = Math.min(state.renderScale, window.devicePixelRatio || 1) || 1;
        c.width = Math.max(1, Math.round(holder.clientWidth * scale));
        c.height = Math.max(1, Math.round(holder.clientHeight * scale));
    }

    window.dcInput = {
        resizeCanvas,
        takeMouseDX() { const v = state.dx; state.dx = 0; return v; },
        takeMouseDY() { const v = state.dy; state.dy = 0; return v; },
        isPointerLocked() { return document.pointerLockElement === canvas() && !!canvas(); },
        setWantPointerLock(want) {
            const was = state.wantLock;
            state.wantLock = want;
            if (!want && document.pointerLockElement) {
                // The game took the mouse back (a menu opened): remember to return it.
                state.releasedByGame = true;
                document.exitPointerLock();
            }
            if (want && !was && state.releasedByGame) {
                state.releasedByGame = false;
                // Browsers only allow locking right after a user gesture; the key press or
                // click that closed the menu usually still counts. If not, "Click to dive" shows.
                const c = canvas();
                const active = !navigator.userActivation || navigator.userActivation.isActive;
                if (c && active && !window.dcInput.isPointerLocked()) {
                    try {
                        const p = c.requestPointerLock();
                        if (p && p.catch) p.catch(() => { });
                    } catch { }
                }
            }
        },
        // Lock the pointer now, if the browser still counts this as part of a user gesture
        // (a click on "Resume", or a key press moments ago).
        requestLock() {
            const c = canvas();
            if (!c || window.dcInput.isPointerLocked()) return;
            const active = !navigator.userActivation || navigator.userActivation.isActive;
            if (!active) return;
            try {
                const p = c.requestPointerLock();
                if (p && p.catch) p.catch(() => { });
            } catch { }
        },
        isHidden() { return document.hidden; },
        takeTouched() { const v = state.touched; state.touched = false; return v; },
        takeMouseActivity() { const v = state.mouseActive; state.mouseActive = false; return v; },
        canvasSize() {
            const c = canvas();
            return c ? c.width * 65536 + c.height : 0;
        },
        setRenderScale(scale) {
            if (scale === state.renderScale) return;
            state.renderScale = scale;
            resizeCanvas();
        },
    };

    // Mouse counts as "in use" only when it's driving the game (locked look, or clicking the
    // game itself), so clicking a menu button with the mouse doesn't flip a controller
    // player back to keyboard & mouse.
    document.addEventListener('mousemove', (e) => {
        if (window.dcInput.isPointerLocked()) {
            // Clamp rare huge spikes some browsers report when the lock engages.
            state.dx += Math.max(-250, Math.min(250, e.movementX || 0));
            state.dy += Math.max(-250, Math.min(250, e.movementY || 0));
            state.mouseActive = true;
        }
    });

    document.addEventListener('pointerdown', (e) => {
        if (e.pointerType === 'touch' || e.pointerType === 'pen') state.touched = true;
        else if (e.target === canvas()) state.mouseActive = true;
    }, { passive: true });

    // KNI's own touch handling (on window) cancels touchend, which stops the browser from
    // turning a tap into a click on the menus. The game reads touch through its own
    // on-screen controls (touch-controls.js), so keep touch events from reaching it.
    for (const t of ['touchstart', 'touchmove', 'touchend', 'touchcancel'])
        document.addEventListener(t, (e) => e.stopPropagation(), { passive: true });

    // Pointer Lock may only be requested from a user gesture, so do it on click.
    document.addEventListener('click', (e) => {
        const c = canvas();
        if (state.wantLock && c && !window.dcInput.isPointerLocked() && e.target === c) {
            const p = c.requestPointerLock({ unadjustedMovement: true });
            // Some browsers don't support unadjustedMovement; retry plainly.
            if (p && p.catch) p.catch(() => c.requestPointerLock());
        }
    });
})();
