// The only script on this site: the look menu and the snow switch (both remembered in this browser only), the main download button, and the palette to try out.
// It sends nothing. Without it the site follows the device, has no snow, and shows a picture of the palette.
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
  // Winter on the front page: 1 December to 31 January, by the clock of the device.
  if ([11, 0].includes(new Date().getMonth())) root.dataset.winter = '';
  try { if (localStorage.getItem('snow') === 'off') root.dataset.snow = 'off'; } catch { /* as above */ }
  addEventListener('DOMContentLoaded', () => {
    const box = document.getElementById('look');
    box.value = looks[look] ? look : 'auto';
    box.parentElement.hidden = false;
    box.addEventListener('change', () => {
      look = box.value;
      try { look === 'auto' ? localStorage.removeItem('look') : localStorage.setItem('look', look); } catch { /* as above */ }
      apply();
    });
    const snow = document.getElementById('snow');
    if (!snow) return; // the rest is only on the front page
    palette();
    const label = () => { snow.textContent = root.dataset.snow ? 'Turn snow on' : 'Turn snow off'; };
    label();
    snow.addEventListener('click', () => {
      if (root.dataset.snow) delete root.dataset.snow; else root.dataset.snow = 'off';
      try { root.dataset.snow ? localStorage.setItem('snow', 'off') : localStorage.removeItem('snow'); } catch { /* as above */ }
      label();
    });
  });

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
