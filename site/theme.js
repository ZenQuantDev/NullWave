// The only script on this site: remembers the look chosen in the menu, in this browser only. Without it the site follows the device.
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
  addEventListener('DOMContentLoaded', () => {
    const box = document.getElementById('look');
    box.value = looks[look] ? look : 'auto';
    box.parentElement.hidden = false;
    box.addEventListener('change', () => {
      look = box.value;
      try { look === 'auto' ? localStorage.removeItem('look') : localStorage.setItem('look', look); } catch { /* as above */ }
      apply();
    });
  });
})();
