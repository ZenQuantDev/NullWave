// The front page only (theme.js loads it): live waveform, clips of the app, and the palette to try out. Nothing is remembered or sent.
// The waveform stops while the tab is hidden, on other pages, and with "reduce motion", where the drawn one in the page stays.
(() => {
  const { root, still, has, fitCanvas, newCanvas, watchColors } = window.site;
  const rnd = (a, b) => a + Math.random() * (b - a);

  window.frontPage = () => {
    const main = document.querySelector('main'), button = document.getElementById('play'), wave = makeWave(main.querySelector('.wave'));
    palette();
    for (const shot of main.querySelectorAll('[data-clip]')) addClip(shot, main);
    let last = 0;
    const loop = (now) => {
      if (!main.isConnected || still.matches) { last = 0; return; }
      requestAnimationFrame(loop);
      if (now - last < 15) return; // about 60 pictures a second are enough, also on a 165 Hz screen
      wave.step(Math.min((now - last) / 1000, .05), now);
      last = now;
    };
    const run = () => {
      root.toggleAttribute('data-live', !still.matches);
      if (still.matches || last) return;
      last = performance.now();
      requestAnimationFrame(loop);
    };
    run();
    still.onchange = run;
    const label = () => { button.textContent = wave.playing ? 'Stop the waveform' : 'Start the waveform'; };
    label();
    button.onclick = () => { wave.playing = !wave.playing; label(); };
  };

  // A short silent clip over a picture of the app. It loads and plays only while it can be seen, in the look of the page. With "reduce motion" or "save data" it waits for the button.
  function addClip(shot, main) {
    const video = Object.assign(document.createElement('video'), { muted: true, loop: true, playsInline: true, preload: 'none', tabIndex: -1, ariaHidden: 'true' });
    const button = Object.assign(document.createElement('button'), { type: 'button', className: 'plain clip' });
    const dark = matchMedia('(prefers-color-scheme: dark)');
    let wanted = !still.matches && !navigator.connection?.saveData, seen = false;
    const update = () => {
      button.textContent = wanted ? 'Stop the clip' : 'Play the clip';
      const file = `clips/${shot.dataset.clip}-${root.dataset.theme ?? (dark.matches ? 'dark' : 'light')}.webm`, other = video.getAttribute('src') !== file;
      if (other) video.classList.remove('on'); // the picture already has the new look; the clip fades in again when it plays
      if (!wanted || !seen) return video.pause();
      if (other) { const at = video.currentTime; video.src = file; video.currentTime = at; }
      video.play().catch(() => {}); // stopped again before it began, or not allowed: the picture stays
    };
    video.onplaying = () => { video.classList.add('on'); };
    video.onerror = () => { video.remove(); button.remove(); };
    button.onclick = () => { wanted = !wanted; update(); };
    shot.append(video, button);
    update(); // names the button; nothing loads yet
    const start = () => {
      if (!main.isConnected) return;
      // Everything that watches is taken off once the page is left, so the old page can go from memory.
      const off = new AbortController(), on = { signal: off.signal };
      const look = () => { if (main.isConnected) return update(); sight.disconnect(); looks.disconnect(); off.abort(); };
      const looks = new MutationObserver(look), sight = new IntersectionObserver((e) => { seen = e.at(-1).isIntersecting; look(); }, { threshold: .3 });
      sight.observe(shot);
      looks.observe(root, { attributeFilter: ['data-theme'] });
      looks.observe(document.body, { attributeFilter: ['class'] }); // set at every page change (theme.js)
      dark.addEventListener('change', look, on);
      still.addEventListener('change', () => { if (still.matches) wanted = false; look(); }, on);
    };
    // The page itself comes first. The second after that is for Firefox 162: its tab crashes when a page is left just as a clip begins to load.
    const later = () => setTimeout(start, 1000);
    if (document.readyState === 'complete') later(); else addEventListener('load', later, { once: true });
  }

  // Waveform: the bars of the page (site/build.ps1), but they move like a song that plays. Played bars dance, most of all near the play position; the others only breathe.
  function makeWave(box) {
    const heights = [...document.getElementById('bars').getAttribute('d').matchAll(/v([\d.]+)/g)].map((m) => m[1] / 120), caps = new Float32Array(heights.length), loud = new Float32Array(heights.length);
    const canvas = box.appendChild(newCanvas('live')), song = 60;
    let w = 0, h = 0, c, seen = true, time = song * .3, left = 0, top = 0, clock = 0;
    new ResizeObserver(() => {
      w = box.clientWidth; h = box.clientHeight; c = fitCanvas(canvas, w, h);
      const r = box.getBoundingClientRect(); left = r.left; top = r.top + scrollY;
      me.draw();
    }).observe(box);
    new IntersectionObserver((e) => { seen = e.at(-1).isIntersecting; }).observe(box);
    const colors = watchColors(canvas, ['--groove', '--rose', '--pile']);
    const dark = matchMedia('(prefers-color-scheme: dark)'), state = () => root.dataset.theme + root.dataset.scene + dark.matches;
    let look;
    // How loud the waveform is above a place, 0 to 1; the lights and fireworks follow it.
    window.site.sound = (x) => (box.isConnected && seen && me.playing ? loud[Math.round((2558 - w / 2 + x) / 8)] : undefined);
    const me = {
      playing: true,
      step(dt, now) {
        if (!seen) return;
        if (me.playing) { time = (time + dt) % song; clock += dt; } else if (look === state()) return; // stopped: drawn again only for a new look
        me.draw(me.playing ? dt : 0, now);
      },
      draw(dt = 0, now = performance.now()) {
        if (!c) return;
        // The last second runs back to the start.
        const at = w * (time < song - 1 ? time / (song - 1) : (song - time) ** 3), t = clock, snowing = has('winter') && window.decor, gust = snowing ? window.decor.gust() : 0;
        look = state();
        const first = Math.max(0, Math.ceil((2560 - w / 2) / 8)), [groove, rose, white] = colors(now, !me.playing);
        c.clearRect(0, 0, w, h);
        c.fillStyle = rose; c.beginPath();
        let resting = false;
        for (let i = first; i < heights.length; i++) {
          const x = w / 2 - 2558 + i * 8;
          if (x > w) break;
          const live = x < at, near = Math.exp(-Math.abs(at - x) / 110);
          const beat = .5 + .5 * Math.sin(t * 5.3 + i * .55) * Math.sin(t * 3.1 - i * .23), size = (live ? .55 : .12) + .3 * near;
          const bar = Math.max(3, h * .94 * heights[i] * (1 - size + size * 1.25 * beat)), y = (h - bar) / 2;
          loud[i] = Math.min(1, bar / h);
          if (!live && !resting) { resting = true; c.fillStyle = groove; }
          c.fillRect(x, y, 4, bar);
          if (!snowing) { caps[i] = 0; continue; }
          // Snow settles on quiet bars; dancing and wind throw it off.
          if (live || Math.random() < Math.abs(gust) * dt * 3) {
            if (caps[i] > 1.5) for (let n = caps[i] / 2; n > 0; n--) window.decor.throw(left + x + 2, top - scrollY + y - caps[i], gust * 90 + rnd(-30, 30), rnd(-70, -20));
            caps[i] = 0;
          } else caps[i] = Math.min(caps[i] + dt * .16 * (1 - caps[i] / 7), 6);
          if (caps[i] > .4) { c.moveTo(x - 1, y + 1); c.quadraticCurveTo(x + 2, y - caps[i] * 1.7, x + 5, y + 1); }
        }
        c.fillStyle = white; c.fill();
      },
    };
    return me;
  }

  // The rows are in the page itself; this only hides, marks and "runs" them.
  function palette() {
    const query = document.getElementById('query'), ran = document.getElementById('ran'), online = document.getElementById('online');
    const rows = [...document.querySelectorAll('#rows [role=option]')];
    const plain = (s) => s.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase();
    let at;
    const shown = () => rows.filter((r) => !r.hidden);
    const mark = (row) => {
      at = row;
      for (const r of rows) r.setAttribute('aria-selected', r === row);
      query.setAttribute('aria-activedescendant', row.id);
      const box = row.closest('#rows'), y = row.offsetTop - box.offsetTop; // not scrollIntoView: that would move the page too
      if (y < box.scrollTop + 30) box.scrollTop = y - 40; else if (y + row.offsetHeight > box.scrollTop + box.clientHeight) box.scrollTop = y + row.offsetHeight - box.clientHeight + 8;
    };
    const filter = () => {
      const text = query.value.trim(), words = plain(text).split(/\s+/);
      for (const r of rows) r.hidden = r === online ? !text : !words.every((w) => plain(r.textContent).includes(w));
      online.textContent = `Search online for \u201C${text}\u201D`;
      for (const g of document.querySelectorAll('#rows [role=group]')) g.hidden = !g.querySelector('[role=option]:not([hidden])');
      mark(shown()[0]);
    };
    const run = (row) => { mark(row); ran.textContent = `${row.textContent}: NullWave ${row.dataset.run}.`; };
    query.addEventListener('input', filter);
    query.addEventListener('keydown', (e) => {
      const list = shown(), i = list.indexOf(at);
      if (e.key === 'ArrowDown') mark(list[(i + 1) % list.length]);
      else if (e.key === 'ArrowUp') mark(list[(i - 1 + list.length) % list.length]);
      else if (e.key === 'Enter') run(at);
      else if (e.key === 'Escape') { query.value = ''; filter(); }
      else return;
      e.preventDefault();
    });
    for (const r of rows) r.addEventListener('click', () => run(r));
    filter();
  }
})();
