// The parts of the HUD that move every frame. The rest of the HUD is Blazor, polled 10
// times a second, which is fine for numbers but makes anything that slides look jerky.
// The game calls these from its own frame loop ([JSImport], plain numbers, no JSON).
(function () {
    'use strict';
    const SPAN = 150;            // degrees visible across the compass strip
    const FROM = -360, TO = 720; // the track covers three turns so it never runs out
    const WIDTH = TO - FROM;
    const LABELS = { 0: 'N', 45: 'NE', 90: 'E', 135: 'SE', 180: 'S', 225: 'SW', 270: 'W', 315: 'NW' };

    let track = null, boat = null, heading = null, lastText = '', lastHeading = '', lastEdge = null;

    function build(t) {
        t.style.width = (WIDTH / SPAN * 100) + '%';
        const frag = document.createDocumentFragment();
        for (let a = FROM; a <= TO; a += 15) {
            const norm = ((a % 360) + 360) % 360, label = LABELS[norm];
            const tick = document.createElement('div');
            tick.className = 'dc-tick' + (norm % 90 === 0 ? ' cardinal' : label ? ' major' : '');
            tick.style.left = ((a - FROM) / WIDTH * 100) + '%';
            if (label) { const s = document.createElement('span'); s.textContent = label; tick.appendChild(s); if (norm === 0) tick.dataset.n = 'N'; }
            frag.appendChild(tick);
        }
        t.appendChild(frag);
        t.dataset.built = '1';
    }

    function find() {
        track = document.getElementById('dc-compass-track');
        boat = document.getElementById('dc-compass-boat');
        heading = document.getElementById('dc-compass-heading');
        lastText = lastHeading = ''; lastEdge = null;
        if (track && !track.dataset.built) build(track);
    }

    /** Heading in degrees (0 north), the boat's bearing relative to it (-180..180), and its distance (m). */
    function compass(h, bearing, dist) {
        if (!track || !track.isConnected) { find(); if (!track) return; }
        const x = (h - SPAN / 2 - FROM) / WIDTH * 100;
        track.style.transform = 'translate3d(' + (-x).toFixed(3) + '%,0,0)';
        if (boat) {
            const half = SPAN / 2, edgeLimit = 56;
            const b = Math.max(-edgeLimit, Math.min(edgeLimit, bearing));
            boat.style.left = (50 + b / SPAN * 100).toFixed(2) + '%';
            const edge = Math.abs(bearing) > half;
            if (edge !== lastEdge) { boat.classList.toggle('edge', edge); lastEdge = edge; }
            const text = (bearing < -half ? '◀ ' : '') + 'BOAT ' + Math.round(dist) + 'm' + (bearing > half ? ' ▶' : '');
            if (text !== lastText) { boat.textContent = text; lastText = text; }
        }
        if (heading) {
            const ht = (Math.round(h) % 360) + '°';
            if (ht !== lastHeading) { heading.textContent = ht; lastHeading = ht; }
        }
    }

    window.dcHud = { compass };
})();

// Terminal: keep the row picked with the keyboard or pad in view.
window.dcHud.scrollSel = function () {
    const el = document.querySelector('.terminal .row.sel');
    if (el) el.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
};
