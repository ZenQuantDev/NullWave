// Decorations for some days of the year. theme.js has the calendar and loads this file only while a decoration is on; the plain site never needs it.
// Parts: winter (snow, wind, icicles, frost, smoke, snowman), lights (under the menu, and on the tree in style.css), sleigh and fireworks (front page).
// One loop draws everything. It stops in hidden tabs, when decorations are off, and with "reduce motion", where one still picture is drawn instead.
(() => {
  const { root, still, has, fitCanvas, newCanvas, watchColors } = window.site;
  const rnd = (a, b) => a + Math.random() * (b - a), clamp = (v, a, b) => Math.min(b, Math.max(a, v));
  const opened = performance.now(), age = () => (performance.now() - opened) / 1000; // snow and ice remember how long the visit is, also on other pages
  const air = document.body.appendChild(newCanvas('air')); // everything that flies: flakes, loose snow, smoke, sleigh, fireworks
  const colors = watchColors(air, ['--flake', '--pile', '--pile-low', '--ice', '--rose', '--lit', '--local', '--muted']);
  let w = 0, h = 0, c, home = false, last = 0, ledges = [], hangers = [], rimes = [], lights = null, chimney = null, moon = null, man = null, drawn;

  // ---- Page: what is on it, and where. Measured only when something changes its size, never in the loop.
  function page() {
    for (const old of document.querySelectorAll('.pile, .icicles, .rime, .lights')) old.remove(); // header and footer stay when pages change
    home = document.body.classList.contains('home');
    const all = (list) => list.flatMap(([selector, deep]) => [...document.querySelectorAll(selector)].filter((e) => !e.parentElement.closest('.stage')).map((element) => ({ element, deep })));
    const add = (item, kind) => { item.element.classList.add('ledge'); item.canvas = item.element.appendChild(newCanvas(kind)); item.width = 0; return item; };
    ledges = !has('winter') ? [] : all([['.shot, .stage', 15], ['.button', 5], ['kbd', 2.5], ['.notices section', 9], ['.home footer.site', 12]]).map((l) => add({ ...l, heights: [], wait: age() }, 'pile'));
    hangers = !has('winter') ? [] : all([['.shot, .stage', 24], ...(has('lights') ? [] : [['header.site', 17]])]).map((l) => add(l, 'icicles'));
    rimes = !has('winter') ? [] : all([['.shot', 0]]).map((l) => add(l, 'rime'));
    lights = has('lights') ? add({ element: document.querySelector('header.site') }, 'lights') : null;
    man = document.querySelector('.snowman');
    measure();
    run();
  }

  function measure() {
    const wide = root.clientWidth;
    if (wide !== w || innerHeight !== h) {
      w = wide; h = innerHeight; c = fitCanvas(air, w, h);
      snow.fill();
      frost.clear();
    }
    for (const l of [...ledges, ...hangers, ...rimes, ...(lights ? [lights] : [])]) {
      const r = l.element.getBoundingClientRect();
      l.left = r.left; l.top = r.top + scrollY; l.bottom = r.bottom + scrollY;
      if (r.width === l.width) continue;
      l.width = r.width;
      const kind = l.heights ? shapeLedge : l === lights ? shapeLights : rimes.includes(l) ? shapeRime : shapeIcicles;
      kind(l);
    }
    const box = document.querySelector('.chimney')?.getBoundingClientRect();
    const disc = getComputedStyle(document.body, '::after'), size = parseFloat(disc.width);
    moon = home && size ? { x: parseFloat(disc.left) + size / 2, y: parseFloat(disc.top) + size / 2 } : null;
    chimney = box?.width ? { x: box.left + box.width / 2, y: box.top + scrollY } : null;
  }
  // A canvas that hangs on an element. Its place is counted from inside the border, so the border is taken off.
  function place(l, top, tall) {
    l.context = fitCanvas(l.canvas, l.width, tall);
    Object.assign(l.canvas.style, { left: `${-l.element.clientLeft}px`, top: `${top - l.element.clientTop}px`, width: `${l.width}px`, height: `${tall}px` });
    l.changed = true;
  }

  // ---- Wind: it comes by itself when enough snow has piled up in view, and carries most of it away; then the snow starts again.
  // At least 20 seconds lie between two gusts. Without much snow a light one passes every minute or two.
  const wind = {
    push: 0, now: null, rest: performance.now() + 20000, next: performance.now() + rnd(60000, 90000),
    step(now, visible) {
      if (!wind.now && now > wind.rest) {
        wind.rest = now + 1000; // look again in a second
        const piled = visible.some((l) => l.heights.reduce((a, b) => a + b, 0) > .6 * l.share.reduce((a, b) => a + b, 0) * l.deep);
        if (piled || now > wind.next) wind.now = { from: now, length: rnd(3000, 4500), way: Math.random() < .5 ? -1 : 1, force: piled ? rnd(.8, 1) : rnd(.35, .6), done: 0 };
        if (wind.now?.force > .85) for (const l of hangers) breakIcicles(l);
      }
      if (!wind.now) return;
      const g = wind.now;
      g.done = (now - g.from) / g.length;
      wind.push = g.way * g.force * Math.sin(Math.PI * clamp(g.done, 0, 1));
      if (g.done >= 1) { wind.now = null; wind.push = 0; wind.rest = now + 20000; wind.next = now + rnd(60000, 120000); }
    },
  };

  // ---- Falling snow, and grains: loose snow and splinters of ice.
  const flakes = [], grains = [];
  const newFlake = (y) => { const near = Math.random(); return { x: rnd(0, w), y, near, r: .8 + near * 1.9, speed: 22 + near * 40, swing: rnd(0, 6.3), drift: 0 }; };
  const throwGrain = (x, y, vx, vy, r = rnd(.8, 2)) => { if (grains.length < 240) grains.push({ x, y, vx, vy, r, life: rnd(.8, 1.8) }); };
  const snow = {
    full: 0, share: 1, count: 0,
    fill() {
      snow.full = clamp(w * h / 11000, 30, 170) * (matchMedia('(pointer: coarse)').matches ? .6 : 1);
      while (flakes.length < snow.full) flakes.push(newFlake(rnd(-h * .2, h)));
    },
    step(dt, y, visible) {
      // Thick at the top of the front page, light where people read.
      snow.count = Math.min(flakes.length, snow.full) * snow.share * (!home ? .35 : y < h * .7 ? 1 : .5);
      for (let i = 0; i < snow.count; i++) {
        const f = flakes[i];
        f.drift += (wind.push * 260 - f.drift) * Math.min(1, dt * 2.5);
        f.swing += dt * (.6 + f.near);
        f.x += (Math.sin(f.swing) * 9 + f.drift * (.5 + f.near * .5)) * dt; f.y += f.speed * dt;
        if (f.x < -6) f.x = w + 5; else if (f.x > w + 6) f.x = -5;
        let gone = f.y > h + 5;
        if (!gone && f.near > .35) for (const l of visible) {
          const x = f.x - l.left, i = Math.round(x / l.column), over = f.y + y - l.top - (l.edge[i] ?? 0);
          if (x > 0 && x < l.width && l.most[i] > .2 && over < 6 && over > -l.heights[i]) { land(l, x); gone = true; break; }
        }
        if (gone) Object.assign(f, newFlake(-5));
      }
    },
  };
  function stepGrains(dt) {
    for (let i = grains.length - 1; i >= 0; i--) {
      const g = grains[i];
      g.vy += 60 * dt; g.vx += (wind.push * 420 - g.vx) * dt * 1.5; g.x += g.vx * dt; g.y += g.vy * dt; g.life -= dt;
      if (g.life <= 0 || g.y > h) { grains[i] = grains.at(-1); grains.pop(); }
    }
  }

  // ---- Lying snow. It follows the real edge: "edge" is how far a rounded corner lies below the top, "most" how much snow stays there.
  // Snow holds on the flat part, gets thinner as the corner turns down, and slides off where it is steep.
  function shapeLedge(l) {
    const old = l.heights, r = parseFloat(getComputedStyle(l.element.querySelector('.demo, picture:not([hidden]) img') ?? l.element).borderTopLeftRadius) || 0;
    l.radius = Math.min(r, l.width / 2);
    l.column = l.width > 400 ? 4 : 2;
    const n = Math.ceil(l.width / l.column) + 1, from = (i) => clamp(Math.min(i * l.column, l.width - i * l.column), 0, l.width);
    l.edge = Float32Array.from({ length: n }, (_, i) => { const d = Math.max(0, l.radius - from(i)); return l.radius - Math.sqrt(l.radius ** 2 - d ** 2); });
    l.share = Float32Array.from({ length: n }, (_, i) => { const t = clamp((from(i) - l.radius * .25) / (l.deep * 2.2 + l.radius * .5), 0, 1); return t * (2 - t); });
    l.most = new Float32Array(n);
    l.heights = Float32Array.from({ length: n }, (_, i) => old[Math.floor(i * old.length / n)] ?? 0);
    l.tall = l.deep * 2 + 6;
    place(l, -l.tall, l.tall + l.radius);
    deepen(l);
  }
  // The longer the visit, the deeper it can get: twice as deep after five minutes.
  function deepen(l) { const deep = l.deep * (1 + Math.min(age() / 300, 1)); for (let i = 0; i < l.most.length; i++) l.most[i] = l.share[i] * deep; }
  function land(l, x) {
    const at = Math.round(x / l.column), wide = 12 / l.column;
    for (let d = -wide; d <= wide; d++) {
      const i = at + d;
      if (l.most[i] > .05) l.heights[i] += Math.max(0, 1.3 * (1 - d * d / (wide * wide * 1.3)) * (1 - l.heights[i] / l.most[i]));
    }
    l.changed = true;
  }
  // Snow that falls too finely to see: about two thirds of the depth after a minute, wherever the visitor is on the page.
  function settle(l, seconds) {
    deepen(l);
    const n = l.width * l.deep * (1 + Math.min(age() / 300, 1)) / 60 / 24 * seconds, whole = Math.floor(n) + (Math.random() < n % 1);
    for (let i = 0; i < Math.min(whole, 4000); i++) land(l, rnd(0, l.width));
  }
  function slump({ heights, most }) { for (let i = 1; i < heights.length - 1; i++) heights[i] = most[i] < .05 ? 0 : heights[i] + .05 * (heights[i - 1] + heights[i + 1] - 2 * heights[i]); }
  function drawPile(l, [line, white, low]) {
    const { context: g, heights, edge, tall, column, width, radius } = l, top = (i) => tall + edge[i] - heights[i];
    l.changed = false;
    if (!g) return;
    g.clearRect(0, 0, width, tall + radius);
    const surface = new Path2D(), n = heights.length;
    surface.moveTo(0, top(0));
    for (let i = 0; i < n - 1; i++) surface.quadraticCurveTo(i * column, top(i), (i + .5) * column, (top(i) + top(i + 1)) / 2);
    const body = new Path2D(surface);
    body.lineTo(width, tall + radius); body.lineTo(0, tall + radius); body.closePath();
    const shade = g.createLinearGradient(0, tall - l.deep * 1.2, 0, tall + 2);
    shade.addColorStop(0, white); shade.addColorStop(1, low);
    g.fillStyle = shade; g.fill(body);
    g.strokeStyle = line; g.globalAlpha = .55; g.lineWidth = 1; g.stroke(surface); g.globalAlpha = 1;
    // Cut the element itself out, so the snow ends exactly on its curve.
    g.globalCompositeOperation = 'destination-out';
    g.beginPath(); g.roundRect(0, tall + .5, width, radius * 2 + 4, radius); g.fill();
    g.globalCompositeOperation = 'source-over';
  }
  // The gust runs along the edge and takes the loose snow with it; how much depends on its strength.
  function blow(l, dt, y) {
    const n = l.heights.length, way = Math.sign(wind.push), force = Math.abs(wind.push);
    for (let i = 0; i < n; i++) {
      const along = (way > 0 ? i : n - i) / n;
      if (l.heights[i] < .6 || along > wind.now.done * 1.6 || Math.random() > force * dt * 7) continue;
      if (Math.random() < .5) throwGrain(l.left + i * l.column, l.top - y - l.heights[i], wind.push * rnd(120, 320), rnd(-60, -5));
      l.heights[i] *= rnd(.3, .65); l.changed = true;
    }
  }

  // ---- Icicles: grow for three minutes, a strong gust breaks some.
  function shapeIcicles(l) {
    const clip = l.element.querySelector('.clip'), from = 16, to = l.width - (clip ? clip.offsetWidth + 16 : 16);
    l.list = [];
    for (let x = from; x < to; x += Math.random() < .25 ? rnd(40, 110) : rnd(9, 24)) l.list.push({ x, size: rnd(.3, 1) ** 1.5, wide: rnd(3, 6.5), born: -rnd(0, 25) });
    place(l, 0, l.deep + 2);
    l.canvas.style.top = `calc(100% - ${l.element.clientTop ? 0 : 1}px)`;
  }
  const lengthOf = (l, i, seconds) => l.deep * i.size * (.2 + .8 * clamp((seconds - i.born) / 180, 0, 1));
  function drawIcicles(l, palette, seconds) {
    const g = l.context;
    if (!g) return;
    l.changed = false;
    g.clearRect(0, 0, l.width, l.deep + 2);
    g.fillStyle = palette[3]; g.globalAlpha = .8; g.beginPath();
    const list = l.list.map((i) => [i.x, i.wide / 2, lengthOf(l, i, seconds)]);
    for (const [x, half, long] of list) { g.moveTo(x - half - 2, 0); g.quadraticCurveTo(x - half * .7, long * .25, x, long); g.quadraticCurveTo(x + half * .7, long * .25, x + half + 2, 0); }
    g.fill();
    g.strokeStyle = palette[1]; g.globalAlpha = .9; g.lineWidth = .8; g.beginPath();
    for (const [x, half, long] of list) if (long > 5) { g.moveTo(x - half * .35, 1); g.lineTo(x - .2, long * .75); }
    g.stroke(); g.globalAlpha = 1;
  }
  function breakIcicles(l) {
    const y = scrollY;
    if (l.bottom < y || l.bottom > y + h) return;
    for (const i of l.list) if (i.size > .25 && Math.random() < .2) {
      const long = lengthOf(l, i, age());
      for (let n = 0; n < 3; n++) throwGrain(l.left + i.x, l.bottom - y + long * n / 3, rnd(-25, 25), rnd(30, 90), rnd(1, 2.2));
      i.born = age(); l.changed = true;
    }
  }

  // ---- Ice ferns: they branch at 60 degrees, as ice does. "fade" says how strong the ice is at a place (0: it ends there).
  // Lines are only added, never drawn again, so a growing pattern costs next to nothing.
  function fern(lines, x, y, angle, long, fade, at = 0, wide = 1.6, level = 0) {
    const step = 5;
    for (let d = 0; d < long; d += step) {
      const x2 = x + Math.cos(angle) * step, y2 = y + Math.sin(angle) * step, left = 1 - d / long, ice = fade(x2, y2);
      if (ice < .02) return;
      lines.push({ x, y, x2, y2, at: at + d, wide: Math.max(.5, wide * (.4 + .6 * left)), alpha: .15 + .6 * ice });
      x = x2; y = y2;
      if (level < 2 && d > 3 && (level === 0 || d / step % 2 === 0)) for (const turn of [-1, 1]) if (Math.random() < .85) fern(lines, x, y, angle + turn * Math.PI / 3, left * long * (level ? .3 : .42) * rnd(.6, 1), fade, at + d + 4, wide * .6, level + 1);
      angle += rnd(-.03, .03);
    }
  }
  function drawFern(g, l) { g.lineWidth = l.wide; g.globalAlpha = l.alpha; g.beginPath(); g.moveTo(l.x, l.y); g.lineTo(l.x2, l.y2); g.stroke(); }

  // Frost in the empty margins when nothing moves for 20 seconds. It melts at the first movement (opacity, which the graphics card does).
  const frost = {
    sides: ['left', 'right'].map((side) => ({ way: side === 'left' ? 1 : -1, canvas: document.body.appendChild(newCanvas(`frost ${side}`)) })), moved: performance.now(), from: 0,
    clear() { frost.from = 0; for (const s of frost.sides) { s.canvas.classList.remove('on'); s.lines = null; } },
    start(now) {
      const margin = Math.min(document.querySelector('.wrap').getBoundingClientRect().left - 14, 200);
      frost.from = now;
      if (margin < 40) return; // phones have no empty margin, and ice must not cover text
      for (const s of frost.sides) {
        const edge = s.way > 0 ? 0 : margin;
        s.context = fitCanvas(s.canvas, margin, h); s.canvas.style.width = `${margin}px`;
        s.lines = []; s.next = 0;
        for (let y = rnd(0, 30); y < h; y += rnd(34, 90)) fern(s.lines, edge, y, rnd(-.6, .6) + (s.way > 0 ? 0 : Math.PI), margin * rnd(.35, 1), (x) => 1 - Math.abs(x - edge) / margin, rnd(0, 40));
        s.lines.sort((a, b) => a.at - b.at);
        s.canvas.classList.add('on');
      }
    },
    step(now, color) {
      if (!frost.from) { if (now - frost.moved > 20000) frost.start(now); return; }
      for (const s of frost.sides) {
        if (!s.lines) continue;
        s.context.strokeStyle = color;
        while (s.next < s.lines.length && s.lines[s.next].at < (now - frost.from) / 70) drawFern(s.context, s.lines[s.next++]);
      }
    },
  };

  // Frosted pictures: ice in two corners. The pointer melts it, and after eight seconds it slowly comes back.
  function shapeRime(l) {
    const tall = l.bottom - l.top, size = clamp(l.width * .17, 45, 120);
    l.lines = [];
    for (const [x, y, angle] of [[l.width, 0, Math.PI * .75], [0, tall, -Math.PI / 4]]) for (let i = -2; i <= 2; i++) fern(l.lines, x + (i > 0 ? (x ? -1 : 1) * i * size * .22 : 0), y + (i < 0 ? (y ? -1 : 1) * -i * size * .22 : 0), angle + rnd(-.25, .25), size * rnd(.7, 1), (px, py) => 1 - Math.hypot(px - x, py - y) / size, rnd(0, 15));
    l.lines.sort((a, b) => a.at - b.at);
    l.from = performance.now() - age() * 1000;
    place(l, 0, tall);
  }
  function growRime(l, now, color) {
    if (!l.context) return;
    if (l.changed) { l.context.clearRect(0, 0, l.width, l.bottom - l.top); for (const i of l.lines) i.on = false; l.changed = false; }
    l.context.strokeStyle = color;
    for (const i of l.lines) { if (i.at > (now - l.from) / 350) break; if (!i.on) { i.on = true; drawFern(l.context, i); } }
  }
  function melt(e) {
    for (const l of rimes) {
      const x = e.clientX - l.left, y = e.clientY + scrollY - l.top, g = l.context;
      if (!g || x < -20 || y < -20 || x > l.width + 20 || y > l.bottom - l.top + 20) continue;
      let any = false;
      for (const i of l.lines) if (i.on && Math.hypot(i.x - x, i.y - y) < 34) { i.on = false; any = true; }
      if (!any) continue;
      g.globalCompositeOperation = 'destination-out'; g.globalAlpha = 1; g.beginPath(); g.arc(x, y, 38, 0, 7); g.fill(); g.globalCompositeOperation = 'source-over';
      l.from = performance.now() + 8000;
    }
  }
  addEventListener('pointermove', melt, { passive: true });
  for (const kind of ['pointermove', 'pointerdown', 'keydown', 'scroll', 'wheel', 'touchstart']) addEventListener(kind, () => { frost.moved = performance.now(); if (frost.from) frost.clear(); }, { passive: true });

  // ---- Smoke from the cabin; the wind bends it.
  const puffs = [];
  let nextPuff = 0;
  function smoke(dt, now, y) {
    if (chimney && now > nextPuff && chimney.y - y > 0 && chimney.y - y < h) { nextPuff = now + 480; puffs.push({ x: chimney.x + rnd(-1, 1), y: chimney.y, life: 1, sway: rnd(0, 6) }); }
    for (let i = puffs.length - 1; i >= 0; i--) { const p = puffs[i]; p.life -= dt / 4.5; p.y -= 11 * dt; p.x += (4 + Math.sin(p.sway + p.life * 5) * 3 + wind.push * 60) * dt; if (p.life <= 0) puffs.splice(i, 1); }
  }

  // ---- A string of lights. On the front page every light follows its part of the waveform, elsewhere they glow slowly (never faster than three times a second).
  function shapeLights(l) {
    const spans = Math.max(2, Math.round(l.width / 190)), sag = l.width < 700 ? 9 : 14;
    l.sag = sag; l.spans = spans; l.bulbs = Array.from({ length: spans * 4 }, (_, i) => { const at = (i + .5) / 4 % 1; return { x: (i + .5) * l.width / spans / 4, y: 2 + sag * 4 * at * (1 - at), kind: 4 + i % 3, glow: .5 }; });
    place(l, 0, sag + 24);
    l.canvas.style.top = '100%';
  }
  function drawLights(l, palette, now) {
    const g = l.context, part = l.width / l.spans;
    if (!g) return;
    g.clearRect(0, 0, l.width, l.sag + 24);
    g.strokeStyle = palette[7]; g.globalAlpha = .7; g.lineWidth = 1.2; g.beginPath(); g.moveTo(0, 2);
    for (let i = 0; i < l.spans; i++) g.quadraticCurveTo((i + .5) * part, 2 + l.sag * 2, (i + 1) * part, 2);
    g.stroke();
    l.bulbs.forEach((b, i) => {
      const wanted = window.site.sound?.(b.x) ?? .55 + .35 * Math.sin(now / 1300 + i * 1.7);
      b.glow += (wanted - b.glow) * .35;
      g.fillStyle = palette[b.kind];
      for (const [r, a] of [[12, .1], [8, .16]]) { g.globalAlpha = a * b.glow * 1.6; g.beginPath(); g.arc(b.x, b.y + 7, r, 0, 7); g.fill(); }
      g.globalAlpha = .45 + .55 * b.glow; g.beginPath(); g.ellipse(b.x, b.y + 7, 3.4, 5, 0, 0, 7); g.fill();
      g.fillStyle = palette[7]; g.globalAlpha = 1; g.fillRect(b.x - 1.8, b.y, 3.6, 3);
    });
    g.globalAlpha = 1;
  }

  // ---- Fireworks over the hills of the front page. A rocket waits up to 1.5 seconds for a loud moment of the waveform.
  const rockets = [], sparks = [];
  let nextRocket = performance.now() + 1500;
  function fireworks(dt, now, y) {
    if (home && y < h * .5 && now > nextRocket && ((window.site.sound?.(w / 2) ?? 1) > .3 || now > nextRocket + 1500)) {
      nextRocket = now + rnd(1400, 3600);
      rockets.push({ x: rnd(.06, .94) * w, y: h * .72, to: rnd(.1, .3) * h, kind: 4 + Math.floor(rnd(0, 3)) });
    }
    for (let i = rockets.length - 1; i >= 0; i--) {
      const r = rockets[i];
      r.y -= Math.max(120, (r.y - r.to) * 2.2) * dt;
      if (r.y > r.to) continue;
      rockets.splice(i, 1);
      const n = Math.round(rnd(34, 54)), size = rnd(150, 260);
      for (let s = 0; s < n && sparks.length < 260; s++) { const a = s / n * 6.283, v = size * (s % 3 ? 1 : .55) * rnd(.9, 1.1); sparks.push({ x: r.x, y: r.y, vx: Math.cos(a) * v, vy: Math.sin(a) * v, life: 1, kind: s % 3 ? r.kind : 5 }); }
    }
    for (let i = sparks.length - 1; i >= 0; i--) { const s = sparks[i], slow = 1 - 1.5 * dt; s.vx *= slow; s.vy = s.vy * slow + 45 * dt; s.x += s.vx * dt; s.y += s.vy * dt; s.life -= dt / 1.7; if (s.life <= 0) { sparks[i] = sparks.at(-1); sparks.pop(); } }
  }

  // ---- 24 to 26 December: a sleigh full of records crosses the moon, now and then.
  const sleigh = { next: performance.now() + 12000, from: 0 };
  const team = new Path2D('M0 0q2 6 9 6h15q5 0 5-7M3 9h27M7 6v3M22 6v3M29 1L92 1');
  const deer = new Path2D('M0 0q5-3 11-1l3-5 4 1-3 3-2 5 2 6M2 1l-2 6M9 2l0 6M13 3l4 4M14-6l-2-5M14-6l2-4M12-9l-3-1');
  function fly(now, y, color) {
    if (!moon || (!sleigh.from && now < sleigh.next)) return;
    sleigh.from ||= now;
    const done = (now - sleigh.from) / 11000;
    if (done >= 1) { sleigh.from = 0; sleigh.next = now + rnd(60000, 120000); return; }
    c.save();
    c.translate(moon.x - 260 + done * 420, moon.y - y + 14 - Math.sin(done * Math.PI) * 26); c.rotate(-.12 + done * .24);
    c.strokeStyle = c.fillStyle = color; c.globalAlpha = Math.min(1, done * 5, (1 - done) * 5) * .9; c.lineWidth = 1.4; c.lineCap = c.lineJoin = 'round';
    c.stroke(team);
    for (const x of [8, 14, 20]) { c.beginPath(); c.arc(x, -1, 5, 0, 7); c.stroke(); c.beginPath(); c.arc(x, -1, 1.2, 0, 7); c.fill(); }
    for (let i = 0; i < 3; i++) { c.save(); c.translate(40 + i * 21, Math.sin(now / 180 + i) * 1.2); c.stroke(deer); c.beginPath(); c.ellipse(5, 0, 5.5, 2.2, 0, 0, 7); c.fill(); c.restore(); }
    c.restore();
  }

  // ---- Painting what flies.
  function paint(palette, y) {
    if (!c) return;
    c.clearRect(0, 0, w, h);
    const dots = (list, alpha) => { c.globalAlpha = alpha; c.beginPath(); for (const f of list) { c.moveTo(f.x + f.r, f.y); c.arc(f.x, f.y, f.r, 0, 7); } c.fill(); };
    if (puffs.length) { c.fillStyle = palette[7]; for (const p of puffs) { c.globalAlpha = .22 * Math.min(p.life, (1 - p.life) * 6); c.beginPath(); c.arc(p.x, p.y - y, 2.5 + (1 - p.life) * 8, 0, 7); c.fill(); } }
    c.lineWidth = 1.8; c.lineCap = 'round';
    for (const r of rockets) { c.strokeStyle = palette[r.kind]; c.globalAlpha = .8; c.beginPath(); c.moveTo(r.x, r.y - y); c.lineTo(r.x, r.y - y + 12); c.stroke(); }
    c.lineWidth = 2.6;
    if (sparks.length) for (const kind of [4, 5, 6]) for (const [from, to] of [[0, .35], [.35, .7], [.7, 1.1]]) {
      c.strokeStyle = palette[kind]; c.globalAlpha = Math.min(1, to); c.beginPath();
      for (const s of sparks) if (s.kind === kind && s.life >= from && s.life < to) { c.moveTo(s.x, s.y - y); c.lineTo(s.x - s.vx * .1, s.y - y - s.vy * .1); }
      c.stroke();
    }
    if (has('sleigh') && !still.matches) fly(performance.now(), y, palette[7]);
    c.fillStyle = palette[0];
    if (has('winter')) {
      const near = [[], [], []];
      for (let i = 0; i < snow.count; i++) near[flakes[i].near < .35 ? 0 : flakes[i].near < .7 ? 1 : 2].push(flakes[i]);
      near.forEach((list, i) => dots(list, [.3, .45, .65][i]));
    }
    if (grains.length) dots(grains, .9);
    c.globalAlpha = 1;
  }

  // ---- The loop.
  let nextDraw = 0, nextLights = 0, nextIce = 0, nextRime = 0, spent = 0, frames = 0, since = 0, looping = false;
  function loop(now) {
    if (still.matches || !root.dataset.scene) { looping = false; last = 0; frost.clear(); return; }
    requestAnimationFrame(loop);
    if (now - last < 15) return; // about 60 pictures a second are enough, also on a 165 Hz screen
    const dt = Math.min((now - last) / 1000, .05), start = performance.now(), y = scrollY, palette = colors(now), seconds = age();
    last = now;
    if (palette.join() !== drawn) { drawn = palette.join(); nextDraw = nextLights = nextIce = 0; nextRime = 0; for (const l of [...ledges, ...hangers, ...rimes]) l.changed = true; } // a new look
    if (has('winter')) {
      const visible = [];
      for (const l of ledges) {
        if (!l.width) continue;
        l.wait += dt; // what is out of sight catches up when it comes into view
        if (l.top - y < -20 || l.top - y > h + 40) { if (wind.now) l.blown = Math.max(l.blown ?? 0, Math.abs(wind.push)); continue; }
        if (l.blown) { for (let i = 0; i < l.heights.length; i++) l.heights[i] *= 1 - l.blown * .75; l.blown = 0; l.changed = true; }
        if (l.wait > .25) { settle(l, l.wait); l.wait = 0; }
        if (wind.now) blow(l, dt, y);
        if (l.changed && (wind.now || now > nextDraw)) { slump(l); drawPile(l, palette); }
        visible.push(l);
      }
      wind.step(now, visible);
      if (now > nextDraw) nextDraw = now + 120; // snow lies still, so eight pictures a second are enough for it
      snow.step(dt, y, visible);
      if (now > nextIce) { nextIce = now + 1500; for (const l of hangers) if (l.width && (l.changed || seconds < 240) && l.bottom > y - 40 && l.bottom < y + h + 40) drawIcicles(l, palette, seconds); }
      if (now > nextRime) { nextRime = now + 200; for (const l of rimes) if (l.width && l.bottom > y && l.top < y + h) growRime(l, now, palette[3]); }
      stepGrains(dt);
      frost.step(now, palette[3]);
      smoke(dt, now, y);
      if (man) man.dataset.step = seconds > 24 ? 3 : seconds > 12 ? 2 : seconds > 4 ? 1 : 0;
    }
    if (lights && now > nextLights && y < lights.bottom + 40) { nextLights = now + 80; drawLights(lights, palette, now); }
    if (has('fireworks')) fireworks(dt, now, y);
    paint(palette, y);
    // Slow PC or phone: fewer flakes until it runs smoothly, more again when there is time.
    spent += performance.now() - start;
    if (++frames === 90) { snow.share = clamp(snow.share * (spent / frames > 5 || (now - since) / frames > 34 ? .7 : 1.15), .2, 1); frames = spent = 0; since = now; }
  }
  function run() {
    if (!root.dataset.scene) return;
    if (still.matches) return picture();
    if (looping) return;
    looping = true; since = last = performance.now(); frames = spent = 0;
    requestAnimationFrame(loop);
  }
  // "Reduce motion": snow and ice as after a minute or more, nothing moves.
  function picture() {
    const palette = colors(performance.now(), true);
    for (const l of ledges) { if (!l.settled) { settle(l, 60); slump(l); } l.settled = true; drawPile(l, palette); }
    for (const l of hangers) drawIcicles(l, palette, 100);
    for (const l of rimes) { l.changed = true; growRime(l, Infinity, palette[3]); }
    if (lights) drawLights(lights, palette, 0);
    if (man) man.dataset.step = 3;
    snow.count = flakes.length * (home ? 1 : .35);
    paint(palette, 0);
  }

  // Sizes change when fonts arrive, a question opens or the window changes.
  new ResizeObserver(() => { measure(); if (still.matches && root.dataset.scene) picture(); }).observe(document.body);
  addEventListener('resize', measure); // a new height alone does not change the body
  still.addEventListener('change', run);
  new MutationObserver(() => { if (still.matches && root.dataset.scene) picture(); }).observe(root, { attributeFilter: ['data-theme'] }); // a still picture has no loop that would notice a new look
  window.decor = { page, gust: () => wind.push, throw: throwGrain };
})();
