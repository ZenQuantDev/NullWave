// On every page: the look buttons, the calendar of decorations (both remembered in this browser only), the main download button and page changes without a reload.
// It fetches only pages of this site and sends nothing about you. front.js has the rest for the front page, decor.js the decorations.
// Without scripts the site follows the device, is plain on every day, loads every page normally and shows pictures instead of the palette and the clips.
(() => {
  const root = document.documentElement, looks = { light: '#fcf9f9', dark: '#0f1a1c', black: '#000000' };
  let look = 'auto';
  try { look = localStorage.getItem('look') ?? 'auto'; } catch { /* storage is blocked: the choice lasts for this page */ }
  const apply = () => {
    if (looks[look]) root.dataset.theme = look; else delete root.dataset.theme;
    // The browser bar on phones takes the page colour.
    for (const m of document.querySelectorAll('meta[name=theme-color]')) m.content = looks[look] ?? m.dataset.auto;
  };
  apply();
  root.dataset.js = '';
  const ua = navigator.userAgent;
  root.dataset.os = /Windows/.test(ua) ? 'windows' : /Linux/.test(ua) && !/Android|CrOS/.test(ua) ? 'linux' : 'other';
  // Decorations by the clock of the device: first day, last day (month and day), part. A new holiday is a line here, its part in decor.js and style.css.
  // On all other days the site is plain. To see a day: add ?day=1224 to the address.
  const calendar = [['1201', '0131', 'winter'], ['1201', '0107', 'lights'], ['1224', '1226', 'sleigh'], ['1231', '0102', 'fireworks']];
  const now = new Date(), day = new URLSearchParams(location.search).get('day') ?? String((now.getMonth() + 1) * 100 + now.getDate()).padStart(4, '0');
  const today = matchMedia('(prefers-contrast: more), (forced-colors: active)').matches ? '' : calendar.filter(([from, to]) => (from <= to ? from <= day && day <= to : from <= day || day <= to)).map((c) => c[2]).join(' ');
  let decorated = true;
  try { decorated = localStorage.getItem('decorations') !== 'off'; } catch { /* as above */ }
  root.dataset.scene = decorated ? today : '';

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
      root.dataset.scene = decorated ? today : '';
      decorations();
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
  if (window.navigation && location.protocol !== 'file:') {
    // Reading starts when the pointer reaches a link, so the page is usually there before the click.
    addEventListener('pointerover', (e) => {
      const link = e.target.closest?.('a[href]');
      if (link && isPage(link.href) && !document.querySelector('base')) read(link.href).catch(() => {});
    });
    navigation.addEventListener('navigate', (e) => {
      const url = e.destination.url;
      if (!e.canIntercept || e.hashChange || e.downloadRequest !== null || e.formData || e.navigationType === 'reload' || !isPage(url) || document.querySelector('base')) return;
      places.set(navigation.currentEntry.key, scrollY); // Firefox 162 restores it before the page is there, and ends up elsewhere
      e.intercept({
        focusReset: 'manual',
        scroll: 'manual',
        async handler() {
          try {
            const next = new DOMParser().parseFromString(await read(url), 'text/html');
            if (e.signal.aborted) return;
            await animate('page', () => {
              show(next);
              const y = places.get(e.destination.key); // only known for Back and Forward
              if (y === undefined) e.scroll(); else scrollTo({ top: y, behavior: 'instant' });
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
    const script = document.createElement('script');
    script.src = file; script.onload = ready;
    document.head.append(script);
  }
  // The front page has a waveform, clips and the palette; only it loads them. Decorations load only in their season.
  const extras = () => { frontPage(); decorations(); };
  function frontPage() {
    if (!document.querySelector('.home')) return;
    if (window.frontPage) return window.frontPage();
    load('front.js', () => { root.dataset.front = ''; if (document.querySelector('.home')) window.frontPage(); });
  }
  function decorations() {
    for (const button of document.querySelectorAll('.decorations')) { button.hidden = !today; button.textContent = decorated ? 'Turn decorations off' : 'Turn decorations on'; }
    if (!root.dataset.scene) return;
    if (window.decor) window.decor.page(); else load('decor.js', () => window.decor.page());
  }
})();
