// DEEP CONTRACT: controller rumble and phone vibration (see Game/Input/Haptics.cs).
(function () {
    'use strict';
    let touch = false;
    window.addEventListener('touchstart', () => { touch = true; }, { passive: true, capture: true });
    window.addEventListener('keydown', () => { touch = false; }, { capture: true });

    window.dcHaptics = {
        rumble(strong, weak, ms) {
            let rumbled = false;
            const pads = navigator.getGamepads ? navigator.getGamepads() : [];
            for (const p of pads) {
                const a = p && p.connected && p.vibrationActuator;
                if (!a || !a.playEffect) continue;
                try {
                    a.playEffect('dual-rumble', { startDelay: 0, duration: ms, strongMagnitude: strong, weakMagnitude: weak }).catch(() => { });
                    rumbled = true;
                } catch { }
            }
            // Phones: one buzz (Android browsers; iPhones don't allow it).
            if (!rumbled && touch && navigator.vibrate) {
                try { navigator.vibrate(Math.max(10, Math.round(ms * Math.max(strong, weak)))); } catch { }
            }
        },
    };
})();
