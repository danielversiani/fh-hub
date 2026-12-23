/**
 * The menu tab and the page's panel are one piece of glass (trial of 2026-12-22). The outline lives
 * in window coordinates: the panel fills the window under the menu and the page scrolls over it,
 * so its size never depends on how long the page is. Springs move the tab; the edge in front is
 * stiffer than the one behind, which is what makes it stretch. This module stays alive between
 * pages (Astro's client router), so the tab leaves from where it was on the page before.
 */
interface Spring {
  x: number;
  t: number;
  v: number;
}
const make = (): Spring => ({ x: 0, t: 0, v: 0 });
const [left, right, up] = [make(), make(), make()];
const pull = (s: Spring, k: number, c: number, dt: number) => {
  s.v += (k * (s.t - s.x) - c * s.v) * dt;
  s.x += s.v * dt;
};
const still = matchMedia('(prefers-reduced-motion: reduce)');
const R = 28;
let placed = false;
let frame = 0;
let last = 0;
let started = 0;

const $ = <T extends Element = HTMLElement>(q: string) => document.querySelector<T>(q);

/** The panel's box: as wide as the page's column, from the bottom of the menu down past the window. */
function box() {
  const vw = document.documentElement.clientWidth;
  const gap = vw < 768 ? 6 : 16;
  const wide = Math.min(1216, vw - 2 * gap);
  const x0 = (vw - wide) / 2;
  const row = $('[data-tabs]')?.getBoundingClientRect();
  return {
    vw,
    vh: innerHeight,
    x0,
    x1: x0 + wide,
    top: Math.round((row?.bottom ?? 60) + 8),
    tip: Math.round((row?.top ?? 8) - 4),
  };
}

/** The outline of panel + tab; the tab shrinks into the panel's edge as `lift` goes to 0. */
function outline(b: ReturnType<typeof box>) {
  const s = 26;
  const { x0, x1, top } = b;
  const lift = Math.max(0, Math.min(1.1, up.x));
  const tip = top - (top - b.tip) * lift;
  const end = b.vh + 60;
  const l = Math.max(x0, left.x);
  const r = Math.min(x1, right.x);
  if (lift < 0.02)
    return `M${x0} ${end}V${top + R}A${R} ${R} 0 0 1 ${x0 + R} ${top}H${x1 - R}A${R} ${R} 0 0 1 ${x1} ${top + R}V${end}Z`;
  const side = (d: number) => {
    const k = Math.min(1, Math.max(0, d) / s);
    const o = d - s * k;
    const i = d + s;
    const cy = top + (tip - top) * 0.35 * (1 - k);
    return {
      o,
      i,
      r: Math.min(R, Math.max(0, o)),
      c1: o + (i - o) * 0.5 * k,
      cy,
      c2: i - (i - o) * (0.5 * k + 1 - k),
    };
  };
  const p = side(l - x0);
  const z = side(x1 - r);
  return (
    `M${x0} ${end}V${top + p.r}A${p.r} ${p.r} 0 0 1 ${x0 + p.r} ${top}H${x0 + p.o}` +
    `C${x0 + p.c1} ${p.cy} ${x0 + p.c2} ${tip} ${x0 + p.i} ${tip}H${x1 - z.i}` +
    `C${x1 - z.c2} ${tip} ${x1 - z.c1} ${z.cy} ${x1 - z.o} ${top}H${x1 - z.r}` +
    `A${z.r} ${z.r} 0 0 1 ${x1} ${top + z.r}V${end}Z`
  );
}

function paint() {
  const plate = $('.plate');
  const hide = $('.site-header .hide');
  const cap = $('.site-header .cap');
  const edge = $<SVGPathElement>('.site-header .edge path');
  const beam = $('.site-header .beam');
  if (!plate || !hide || !cap || !edge || !beam) return;
  const b = box();
  const d = outline(b);
  plate.style.clipPath = `path("${d}")`;
  edge.setAttribute('d', d);
  // The ground again, over the page's text that has scrolled past the panel's top edge.
  const deep = b.top + R;
  hide.style.clipPath = `path(evenodd, "M0 0H${b.vw}V${deep}H0ZM${b.x0} ${deep}V${b.top + R}A${R} ${R} 0 0 1 ${b.x0 + R} ${b.top}H${b.x1 - R}A${R} ${R} 0 0 1 ${b.x1} ${b.top + R}V${deep}Z")`;
  cap.style.clipPath = `path("${d}")`;
  cap.style.height = `${b.top}px`;
  const mid = (left.x + right.x) / 2;
  const wide = Math.max(24, right.x - left.x - 60);
  beam.style.transform = `translate(${mid - wide / 2}px, ${b.top - 9}px)`;
  beam.style.width = `${wide}px`;
  beam.style.opacity = String(Math.max(0, Math.min(1, up.x)));
  for (const pool of document.querySelectorAll<HTMLElement>('.pool')) {
    pool.style.transform = `translate(${mid - 210}px, ${b.top - 120}px)`;
    pool.style.opacity = String(0.22 * Math.max(0, Math.min(1, up.x)));
  }
  document.documentElement.style.setProperty('--header-h', `${b.top}px`);
}

function aim() {
  const tab = $('[data-tabs] [aria-current="page"]');
  up.t = tab ? 1 : 0;
  if (!tab) return;
  const r = tab.getBoundingClientRect();
  const before = up.x < 0.05;
  left.t = r.left - 14;
  right.t = r.right + 14;
  // Coming from a page without a tab (home): it rises in place instead of crossing the window.
  if (before)
    for (const s of [left, right]) {
      s.x = s.t;
      s.v = 0;
    }
}

const all = [left, right, up];
function settle() {
  aim();
  for (const s of all) {
    s.x = s.t;
    s.v = 0;
  }
  paint();
}
function step(now: number) {
  const dt = Math.min(0.032, (now - last) / 1000 || 0.016);
  last = now;
  aim();
  const back = left.t < left.x;
  for (let i = 0; i < 4; i++) {
    pull(left, back ? 430 : 210, back ? 36 : 27, dt / 4);
    pull(right, back ? 210 : 430, back ? 27 : 36, dt / 4);
    pull(up, 260, 26, dt / 4);
  }
  const done =
    now - started > 600 && all.every((s) => Math.abs(s.t - s.x) < 0.3 && Math.abs(s.v) < 3);
  if (done) {
    frame = 0;
    settle();
    return;
  }
  paint();
  frame = requestAnimationFrame(step);
}
function run() {
  if (still.matches || !placed) {
    placed = true;
    settle();
    return;
  }
  started = performance.now();
  if (frame) return;
  last = started;
  frame = requestAnimationFrame(step);
}

const order = () =>
  [...document.querySelectorAll('[data-tabs] a')].findIndex(
    (a) => a.getAttribute('aria-current') === 'page',
  );
let was = -1;
// The way the content slides is the way the tab goes, not the browser's back or forward.
document.addEventListener('astro:before-preparation', (event) => {
  was = order();
  const to = (event as Event & { to?: URL }).to;
  if (!to) return;
  const links = [...document.querySelectorAll<HTMLAnchorElement>('[data-tabs] a')];
  const next = links.findIndex((a) => to.pathname.startsWith(a.pathname));
  if (next >= 0 && was >= 0 && next !== was)
    (event as Event & { direction: string }).direction = next < was ? 'back' : 'forward';
});
document.addEventListener('astro:after-swap', () => {
  paint();
  run();
});
document.addEventListener('astro:page-load', () => {
  if (!placed) run();
});
window.addEventListener('resize', settle, { passive: true });
document.fonts?.ready.then(() => !frame && settle());
