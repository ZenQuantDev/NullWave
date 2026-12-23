// The only script on this site: remembers the look chosen in the menu and the snow switch, in this browser only. Without it the site follows the device and has no snow.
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
    if (!snow) return; // only the front page has snow
    const label = () => { snow.textContent = root.dataset.snow ? 'Turn snow on' : 'Turn snow off'; };
    label();
    snow.addEventListener('click', () => {
      if (root.dataset.snow) delete root.dataset.snow; else root.dataset.snow = 'off';
      try { root.dataset.snow ? localStorage.setItem('snow', 'off') : localStorage.removeItem('snow'); } catch { /* as above */ }
      label();
    });
  });
})();
