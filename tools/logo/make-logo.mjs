// Builds every NullWave icon from one description: node tools/logo/make-logo.mjs
// Needs ImageMagick (magick) on PATH for the PNG step. Output: Assets/Logo/ and packaging/.
import { writeFileSync, mkdirSync, readFileSync, unlinkSync } from 'node:fs';
import { execFileSync } from 'node:child_process';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const f = (v) => v.toFixed(2);

// Squircle (superellipse n=5), the same shape as LogoMark.cs.
export function squircle() {
  const pts = [];
  for (let i = 0; i < 120; i++) {
    const t = (i / 120) * Math.PI * 2, c = Math.cos(t), s = Math.sin(t);
    pts.push(f(32 + 32 * Math.sign(c) * Math.abs(c) ** 0.4) + ' ' + f(32 + 32 * Math.sign(s) * Math.abs(s) ** 0.4));
  }
  return 'M' + pts.join('L') + 'Z';
}
const line = (y, amp, wl, ph) => {
  const p = [];
  for (let x = -4; x <= 68; x += 2) p.push((p.length ? 'L' : 'M') + x + ' ' + f(y + amp * Math.sin(((x + ph) / wl) * Math.PI * 2)));
  return p.join('');
};
const swell1 = [38, 44].map((y, i) => line(y, 1.2 + i * 0.5, 18, i * 7)).join('');
const swell2 = [50, 56, 62].map((y, i) => line(y, 2 + i * 0.5, 16, i * 5 + 3)).join('');
const H = [3, 6, 10, 8, 14, 11, 18, 12, 9, 6, 3];
const bars = H.map((h, i) => `M${f(32 - 4.3 * 5 + i * 4.3)} ${32 - h}L${f(32 - 4.3 * 5 + i * 4.3)} ${32 + h}`).join('');

// Small master for 16-36 px: five fat capsules, no water lines, so the wave keeps its shape on a taskbar.
const SH = [9, 15, 22, 13, 7];
const smallBars = SH.map((h, i) => `M${f(32 + (i - 2) * 9.2)} ${32 - h}L${f(32 + (i - 2) * 9.2)} ${32 + h}`).join("");

export const looks = {
  graphite: { t1: '#4A4F58', t2: '#1A1D22', fg: '#FFFFFF' },
  white: { t1: '#FFFFFF', t2: '#D5DAE1', fg: '#262A31' },
  gold: { t1: '#EAB308', t2: '#65A30D', fg: '#FFFFFF' },
};

export function svg({ t1, t2, fg }, detail = true, small = false) {
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64" width="64" height="64">
<defs><linearGradient id="g" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="${t1}"/><stop offset="1" stop-color="${t2}"/></linearGradient>
<clipPath id="c"><path d="${squircle()}"/></clipPath></defs>
<path d="${squircle()}" fill="url(#g)"/>
${detail && !small ? `<g clip-path="url(#c)" fill="none" stroke="${fg}" stroke-linecap="round"><path d="${swell1}" stroke-width="0.9" stroke-opacity="0.2"/><path d="${swell2}" stroke-width="1.1" stroke-opacity="0.36"/></g>` : ''}
<path d="${small ? smallBars : bars}" fill="none" stroke="${fg}" stroke-width="${small ? 7 : 3.8}" stroke-linecap="round"/>
</svg>
`;
}

const out = join(root, 'Assets', 'Logo');
mkdirSync(out, { recursive: true });
const png = (name, look, size, small = false) => {
  const s = join(out, `_${name}.svg`);
  writeFileSync(s, svg(looks[look], true, small));
  const p = join(out, `${name}.png`);
  execFileSync('magick', ['-background', 'none', '-density', String(Math.round(96 * size / 64 * 2)), s, '-resize', `${size}x${size}`, p]);
  unlinkSync(s); return p;
};

writeFileSync(join(out, 'nullwave.svg'), svg(looks.graphite));
writeFileSync(join(out, 'nullwave-white.svg'), svg(looks.white));
png('nullwave-512', 'graphite', 512);
png('nullwave-256', 'graphite', 256);
png('nullwave-white-256', 'white', 256);
// Linux hicolor sizes
for (const s of [16, 24, 32, 48, 64, 128]) png(`nullwave-${s}`, 'graphite', s, s < 36);

// Windows .ico: PNG-compressed entries, small ones without the water lines.
const icoSizes = [16, 24, 32, 48, 64, 128, 256];
const imgs = icoSizes.map((s) => readFileSync(join(out, s === 256 ? 'nullwave-256.png' : `nullwave-${s}.png`)));
const head = Buffer.alloc(6 + 16 * imgs.length);
head.writeUInt16LE(1, 2); head.writeUInt16LE(imgs.length, 4);
let off = head.length;
imgs.forEach((b, i) => {
  const o = 6 + i * 16, s = icoSizes[i];
  head[o] = s === 256 ? 0 : s; head[o + 1] = s === 256 ? 0 : s;
  head.writeUInt16LE(1, o + 4); head.writeUInt16LE(32, o + 6);
  head.writeUInt32LE(b.length, o + 8); head.writeUInt32LE(off, o + 12);
  off += b.length;
});
writeFileSync(join(out, 'nullwave.ico'), Buffer.concat([head, ...imgs]));

// macOS .icns: PNG payloads (ic07 128, ic08 256, ic09 512, ic10 1024), tile inset like Apple's template.
png('nullwave-1024', 'graphite', 1024);
const icns = [['ic07', 'nullwave-128.png'], ['ic08', 'nullwave-256.png'], ['ic09', 'nullwave-512.png'], ['ic10', 'nullwave-1024.png']].map(([t, n]) => {
  const d = readFileSync(join(out, n)), h = Buffer.alloc(8);
  h.write(t, 0, 'ascii'); h.writeUInt32BE(d.length + 8, 4);
  return Buffer.concat([h, d]);
});
const total = 8 + icns.reduce((a, b) => a + b.length, 0), ih = Buffer.alloc(8);
ih.write('icns', 0, 'ascii'); ih.writeUInt32BE(total, 4);
writeFileSync(join(out, 'nullwave.icns'), Buffer.concat([ih, ...icns]));

// Linux packaging keeps its own copy
writeFileSync(join(root, 'packaging', 'linux', 'nullwave.svg'), svg(looks.graphite));
writeFileSync(join(root, 'packaging', 'linux', 'nullwave.png'), readFileSync(join(out, 'nullwave-512.png')));
console.log('done');
