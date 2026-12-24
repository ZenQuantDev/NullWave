// On every page: the look buttons, the calendar of seasons and special days (the look and "decorations off" are remembered in this browser only), the main download button and page changes without a reload.
// It fetches only pages of this site and sends nothing about you. front.js has the rest for the front page, decor.js the decorations.
// Without scripts the site follows the device, has no season, loads every page normally and shows pictures instead of the palette and the clips.
(() => {
  const root = document.documentElement, looks = { light: '#fcf9f9', dark: '#0f1a1c', black: '#000000' };
  let look = 'auto';
  try { look = localStorage.getItem('look') ?? 'auto'; } catch { /* storage is blocked: the choice lasts for this page */ }
  let extension = false; // the Dark Reader extension wants dark pages
  const apply = () => {
    const shown = looks[look] ? look : extension ? 'dark' : '';
    if (shown) root.dataset.theme = shown; else delete root.dataset.theme;
    // The browser bar on phones takes the page colour.
    for (const m of document.querySelectorAll('meta[name=theme-color]')) m.content = looks[shown] ?? m.dataset.auto;
  };
  apply();
  // Dark Reader marks the page when it is about to repaint it. This site has its own dark looks, so it shows one and asks the extension to leave it alone
  // (its "darkreader-lock"). A look chosen in the menu stays. Its filter mode does not mark the page and cannot be asked.
  const watcher = new MutationObserver(() => {
    if (root.dataset.darkreaderScheme !== 'dark') return;
    watcher.disconnect();
    extension = true;
    document.head.append(Object.assign(document.createElement('meta'), { name: 'darkreader-lock' }));
    apply();
  });
  watcher.observe(root, { attributeFilter: ['data-darkreader-scheme'] });
  if (root.dataset.darkreaderScheme) root.dataset.darkreaderScheme += ''; // it was here first: look at once
  root.dataset.js = '';
  const ua = navigator.userAgent;
  root.dataset.os = /Windows/.test(ua) ? 'windows' : /Linux/.test(ua) && !/Android|CrOS/.test(ua) ? 'linux' : 'other';
  // The season and the special days, by the clock of the device. A season is always on: its colours and drawings are in style.css and scenes/, what moves is in decor.js.
  // To see another day: ?day=1224, ?day=easter, ?day=pascha, ?day=autumn, or the menu at the bottom of the page.
  const seasons = { winter: 'Winter', thaw: 'Late winter', spring: 'Spring', summer: 'Summer', autumn: 'Autumn' };
  const byMonth = ['winter', 'thaw', 'spring', 'spring', 'spring', 'summer', 'summer', 'summer', 'autumn', 'autumn', 'autumn', 'winter'];
  // Special days: first day, last day, part, name, and "true" for a day of Georgia. A new day is a line here; its drawings are in scenes/ and style.css.
  // The first one that fits is shown, so short ones come first; days with the same dates are shown together. A day that moves is [rule, days after it].
  // "full" and "people": the drawing takes the place beside the cabin, or that of the person there.
  const special = [
    ['0213', '0213', 'radio', 'World Radio Day'], ['0214', '0214', 'valentine', "Valentine's Day"], ['0303', '0303', 'flowers full', "Mother's Day in Georgia", true], ['0308', '0308', 'flowers full', "International Women's Day"],
    ['0401', '0401', 'april', 'April Fools'], ['0409', '0409', 'remember people', 'National Unity Day of Georgia', true], ['0414', '0414', 'letters', 'Georgian Language Day', true],
    [[western, -2], [western, 1], 'easter full', 'Easter'], [[orthodox, -2], [orthodox, 1], 'easter pascha full', 'Orthodox Easter', true],
    ['0509', '0509', 'remember people', 'Victory Day in Georgia', true], ['0512', '0512', 'church full', "St Andrew's Day in Georgia", true],
    ['0518', '0518', 'trio people', 'National Dress Day of Georgia', true], ['0526', '0526', 'birthday full', "NullWave's birthday"], ['0526', '0526', 'georgia trio people', 'Independence Day of Georgia', true], ['0621', '0621', 'music', 'World Music Day'],
    ['0812', '0812', 'perseids georgia people', 'Didgoroba, the Battle of Didgori', true], ['0813', '0813', 'perseids', 'Shooting stars'], ['0825', '0825', 'linux', 'Birthday of Linux'], ['0828', '0828', 'church full', "Mariamoba, St Mary's Day", true], [[firstSaturday, 0], [firstSaturday, 1], 'tbilisoba trio people full', 'Tbilisoba, the day of Tbilisi', true],
    ['1014', '1014', 'church full', 'Mtskhetoba, day of the cathedral', true], ['0915', '1015', 'rtveli people full', 'Rtveli, the grape harvest', true], ['1025', '1031', 'halloween', 'Halloween'], ['1123', '1123', 'church full', "Giorgoba, St George's Day", true],
    ['0107', '0107', 'alilo', 'Orthodox Christmas', true], ['0113', '0114', 'fireworks', 'Old New Year', true], ['0119', '0119', 'church full', 'Natlisgeba, Epiphany in Georgia', true], ['1224', '1226', 'sleigh', 'Christmas'], ['0102', '0102', 'fireworks', 'Bedoba, the Day of Fate', true], ['1231', '0102', 'fireworks', 'New Year'],
  ];
  const winterParts = [['1201', '0107', 'lights'], ['1231', '0119', 'chichilaki']]; // together with the days above
  // South of the tropics the seasons are the other way round. The time zone of the device says so; it stays in the browser.
  const south = /^(Australia\/(?!Darwin)|Antarctica\/|Pacific\/(Auckland|Chatham|Norfolk)|Africa\/(Johannesburg|Maseru|Mbabane|Windhoek|Gaborone)|America\/(Argentina|Buenos_Aires|Santiago|Punta_Arenas|Coyhaique|Montevideo|Asuncion|Sao_Paulo))/.test(Intl.DateTimeFormat().resolvedOptions().timeZone);
  // Easter Sunday of the western churches (the "anonymous" formula).
  function western(year) {
    const a = year % 19, b = Math.floor(year / 100), c = year % 100, d = (19 * a + b - Math.floor(b / 4) - Math.floor((b - Math.floor((b + 8) / 25) + 1) / 3) + 15) % 30;
    const e = (32 + 2 * (b % 4) + 2 * Math.floor(c / 4) - d - c % 4) % 7, m = Math.floor((a + 11 * d + 22 * e) / 451);
    return new Date(year, 2, 22 + d + e - 7 * m, 12);
  }
  // Easter Sunday of the Orthodox churches: the old calendar, which is 13 days behind until 2099.
  function orthodox(year) {
    const d = (19 * (year % 19) + 15) % 30, e = (2 * (year % 4) + 4 * (year % 7) - d + 34) % 7;
    return new Date(year, 2, 22 + d + e + 13, 12);
  }
  // Tbilisoba is usually on the first weekend of October; the city names the days each year.
  function firstSaturday(year) { return new Date(year, 9, 7 - new Date(year, 9, 1).getDay(), 12); }
  function dateOf(point, year) {
    if (typeof point === 'string') return new Date(year, point.slice(0, 2) - 1, point.slice(2), 12);
    const date = point[0](year);
    date.setDate(date.getDate() + point[1]);
    return date;
  }
  const valueOf = ([first, , part]) => (typeof first === 'string' ? first : part.split(' ').at(first[0] === orthodox ? 1 : 0)); // in the menu and in ?day=
  // What is on. "want" is empty (today), a month and day, the name of a day that moves (both: the next time it comes), or the name of a season.
  function find(want) {
    if (Object.hasOwn(seasons, want)) return { season: want, parts: [], names: [], year: 0 };
    const today = new Date();
    today.setHours(12, 0, 0, 0);
    const chosen = special.find((d) => valueOf(d) === want), point = chosen?.[0] ?? (/^\d{4}$/.test(want) ? want : null);
    let date = point ? dateOf(point, today.getFullYear()) : today;
    if (date < today) date = dateOf(point, today.getFullYear() + 1);
    const year = date.getFullYear(), on = ([first, last]) => { const a = dateOf(first, year), b = dateOf(last, year); return a <= b ? a <= date && date <= b : date >= a || date <= b; };
    const best = chosen ?? special.find(on), days = best ? special.filter((d) => on(d) && +dateOf(d[0], year) === +dateOf(best[0], year) && +dateOf(d[1], year) === +dateOf(best[1], year)) : [];
    const released = Math.round((date - new Date(`${root.dataset.release}T12:00`)) / 864e5);
    return { season: byMonth[(date.getMonth() + (south ? 6 : 0)) % 12], parts: [...winterParts.filter(on), ...days].map((d) => d[2]).concat(released >= 0 && released < 7 ? 'release' : []), names: days.map((d) => d[3]), year };
  }
  // No seasons with "more contrast", with Windows contrast themes, and in browsers from before 2024.
  const plain = matchMedia('(prefers-contrast: more), (forced-colors: active)').matches || !CSS.supports('color', 'light-dark(red, red)');
  let decorated = true, picked = new URLSearchParams(location.search).get('day') ?? '', now;
  try { decorated = localStorage.getItem('decorations') !== 'off'; } catch { /* as above */ }
  // The season stays when decorations are off; what moves and the special day go.
  function dress() {
    now = find(picked);
    if (!plain) root.dataset.season = now.season;
    root.dataset.scene = decorated && !plain ? [now.season, ...now.parts].join(' ') : '';
    root.style.setProperty('--age', now.year - 2026); // candles on the birthday cake
  }
  dress();

  // What front.js and decor.js both need.
  window.site = {
    root,
    still: matchMedia('(prefers-reduced-motion: reduce)'),
    has: (part) => root.dataset.scene.split(' ').includes(part),
    newCanvas: (kind) => Object.assign(document.createElement('canvas'), { className: kind, ariaHidden: 'true' }),
    // As sharp as the screen; returns null while it has no size.
    fitCanvas(canvas, w, h) {
      const s = Math.min(devicePixelRatio || 1, 2), context = canvas.getContext('2d');
      if (!w || !h) return null;
      canvas.width = Math.round(w * s); canvas.height = Math.round(h * s);
      context.scale(s, s);
      return context;
    },
    // Colours come from style.css, so every look keeps its own. Read twice a second and at once for a new look, not in every picture.
    watchColors(element, names) {
      let next = 0, found, seen;
      const probe = document.createElement('i');
      probe.hidden = true; element.after(probe);
      return (time, fresh) => {
        if (time >= next || fresh || seen !== root.dataset.theme) { next = time + 500; seen = root.dataset.theme; found = names.map((n) => { probe.style.setProperty('color', `var(${n})`); return getComputedStyle(probe).color; }); }
        return found;
      };
    },
  };
  // Shows a change with an animation (style.css); at once if the browser has none or the visitor wants less motion.
  const animate = async (kind, update) => {
    if (!document.startViewTransition || matchMedia('(prefers-reduced-motion: reduce)').matches) return update();
    root.dataset.change = kind;
    const change = document.startViewTransition(update);
    change.ready.catch(() => {}); // skipped because the next one started
    change.finished.finally(() => { if (root.dataset.change === kind) delete root.dataset.change; }).catch(() => {});
    await change.updateCallbackDone;
  };

  addEventListener('DOMContentLoaded', () => {
    const box = document.querySelector('.look');
    box.querySelector(`[value=${looks[look] ? look : 'auto'}]`).checked = true;
    box.hidden = false;
    box.addEventListener('change', (e) => {
      look = e.target.value;
      try { look === 'auto' ? localStorage.removeItem('look') : localStorage.setItem('look', look); } catch { /* as above */ }
      animate('look', apply);
    });
    document.addEventListener('click', (e) => {
      if (!e.target.closest('.decorations')) return;
      decorated = !decorated;
      try { decorated ? localStorage.removeItem('decorations') : localStorage.setItem('decorations', 'off'); } catch { /* as above */ }
      dress();
      decorations();
    });
    document.addEventListener('change', (e) => {
      if (!e.target.closest('.season')) return;
      picked = e.target.value;
      animate('look', () => { dress(); decorations(); });
    });
    extras();
  });

  // Page changes without a reload. The browser itself keeps the address, Back and Forward (Navigation API);
  // where that is missing, on a page opened as a file, and on the 404 page (its <base> would break links to sections), pages load normally.
  const folder = new URL('.', location.href).href, pages = new Map(), places = new Map();
  const isPage = (url) => url.startsWith(folder) && /^([\w-]+\.html)?$/.test(url.slice(folder.length).split(/[?#]/)[0]);
  const read = (url) => {
    const page = url.split('#')[0];
    if (!pages.has(page)) pages.set(page, fetch(page).then(async (r) => {
      if (!r.ok) throw new Error(r.status);
      return r.text();
    }));
    return pages.get(page);
  };
  if (window.navigation && location.protocol !== 'file:' && isPage(location.href)) {
    let shown = location.href.split('#')[0]; // the page on the screen; while the next one loads, the address is already ahead of it
    // Reading starts when the pointer reaches a link, so the page is usually there before the click.
    addEventListener('pointerover', (e) => {
      const link = e.target.closest?.('a[href]');
      if (link && isPage(link.href) && !document.querySelector('base')) read(link.href).catch(() => {});
    });
    navigation.addEventListener('navigate', (e) => {
      const url = e.destination.url;
      if (!e.canIntercept || (url.split('#')[0] === shown && (e.hashChange || url.includes('#'))) || e.downloadRequest !== null || e.formData || e.navigationType === 'reload' || !isPage(url) || document.querySelector('base')) return;
      places.set(navigation.currentEntry.key, { y: scrollY, open: [...document.querySelectorAll('main details')].map((d) => d.open) }); // Firefox 162 restores it before the page is there, and ends up elsewhere
      e.intercept({
        focusReset: 'manual',
        scroll: 'manual',
        async handler() {
          try {
            const next = new DOMParser().parseFromString(await read(url), 'text/html');
            if (e.signal.aborted) return;
            const was = places.get(e.destination.key); // only known for Back and Forward
            if (was) next.querySelectorAll('main details').forEach((d, i) => { d.open = was.open[i] ?? d.open; });
            await animate('page', () => {
              show(next); shown = url.split('#')[0];
              if (!was) e.scroll(); else scrollTo({ top: was.y, behavior: 'instant' });
            });
          } catch {
            if (!e.signal.aborted) location.reload(); // the browser shows the page, or says what is wrong
          }
        },
      });
    });
  }

  function show(next) {
    document.title = next.title;
    document.body.className = next.body.className;
    // The address and description are what a phone shares; the rest of the head is only read by search engines, which load every page.
    for (const s of ['link[rel=canonical]', 'meta[name=description]']) document.querySelector(s).replaceWith(next.querySelector(s));
    document.querySelector('header nav').replaceWith(next.querySelector('header nav'));
    document.querySelector('main').replaceWith(next.querySelector('main'));
    extras();
    // Screen readers say the new heading, as they would say the title of a new page.
    const h1 = document.querySelector('h1');
    h1.tabIndex = -1;
    h1.focus({ preventScroll: true });
  }

  function load(file, ready) {
    if (document.querySelector(`script[src="${file}"]`)) return; // still on its way: its "ready" serves the page that is open by then
    const script = document.createElement('script');
    script.src = file; script.async = false; script.onload = ready; script.onerror = () => script.remove();
    document.head.append(script);
  }
  // The front page has a waveform, clips and the palette; only it loads them.
  const extras = () => { frontPage(); decorations(); };
  function frontPage() {
    if (!document.querySelector('.home')) return;
    if (window.frontPage) return window.frontPage();
    load('front.js', () => { root.dataset.front = ''; if (document.querySelector('.home')) window.frontPage(); });
  }
  // "Season: Today" next to the decorations button. It shows any other season or day until the page is loaded again.
  function seasonMenu() {
    const label = Object.assign(document.createElement('label'), { className: 'season', textContent: 'Season ' }), menu = document.createElement('select');
    const group = (name, list) => { const g = Object.assign(document.createElement('optgroup'), { label: name }); g.append(...list.map(([value, text]) => new Option(text, value))); return g; };
    const list = (georgia) => special.filter((d) => !!d[4] === georgia).map((d) => [valueOf(d), d[3]]), names = find('').names.join(', ');
    menu.append(new Option(names ? `Today: ${names}` : 'Today', ''), group('Seasons', Object.entries(seasons)), group('Special days', list(false)), group('Days in Georgia', list(true)));
    if (picked && ![...menu.options].some((o) => o.value === picked)) menu.append(new Option(find(picked).names.join(', ') || `Day ${picked}`, picked)); // from ?day=
    label.append(menu);
    return label;
  }
  function decorations() {
    if (plain) return;
    for (const button of document.querySelectorAll('.decorations')) {
      button.hidden = false; button.textContent = decorated ? 'Turn decorations off' : 'Turn decorations on';
      if (!button.nextElementSibling?.matches('.season')) button.after(seasonMenu());
      const menu = button.nextElementSibling.lastChild;
      if (menu.value !== picked) menu.value = picked; // two days can have the same date: the chosen name stays
    }
    for (const wish of document.querySelectorAll('.wish')) { wish.hidden = !(now.names.includes("NullWave's birthday") && now.year > 2026); wish.textContent = `NullWave is ${now.year - 2026} ${now.year === 2027 ? 'year' : 'years'} old today.`; }
    if (!root.dataset.scene) return;
    if (window.decor) window.decor.page(); else load('decor.js', () => window.decor.page());
  }
})();
