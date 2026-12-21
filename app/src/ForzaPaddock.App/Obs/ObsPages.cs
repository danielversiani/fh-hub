using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;

namespace ForzaPaddock.App.Obs
{
    /// <summary>The pages OBS opens: one viewer for the whole layout or a single box, and a list of the links.</summary>
    internal static class ObsPages
    {
        /// <summary>
        /// The viewer: a transparent page. On <c>/layout</c> it places every box of the preset where it sits
        /// on the screen (as fractions of the page, so any canvas size works); on <c>/box/&lt;name&gt;</c> it
        /// shows that box filling the page. Each box listens to its own stream of pictures.
        /// </summary>
        /// <summary>
        /// The viewer's version. The page sends it when it asks for pictures, and the app tells it in
        /// <c>/layout.json</c>: a page of another version (OBS kept it open while the app was updated) loads
        /// itself again (2026-12-16). Raise it whenever the page and the app start talking differently.
        /// </summary>
        public const int Version = 3;

        public static readonly string Viewer = ViewerPage.Replace("{{PAGE}}", Version.ToString(CultureInfo.InvariantCulture));

        private const string ViewerPage = @"<!doctype html>
<html><head><meta charset=""utf-8""><title>Forza Paddock</title>
<style>html,body{margin:0;width:100%;height:100%;overflow:hidden;background:transparent}canvas{position:absolute;visibility:hidden}</style>
</head><body><script>
const single = location.pathname.startsWith('/box/') ? decodeURIComponent(location.pathname.slice(5)).toLowerCase() : null;
const boxes = {};
let source = null, streaming = '';
// In OBS, full speed only while it records, streams, or runs the replay buffer or the virtual camera;
// otherwise a picture every half second, enough to place the boxes, and the app draws nothing more for
// OBS (2026-11-29: the game lost frames while OBS sat open with this page). Nothing at all while the
// source is not shown in OBS. A browser, or an OBS that does not answer, gets full speed.
let live = !window.obsstudio, shown = true;
function setLive(on) { if (on === live) return; live = on; streaming = null; layout(); }
if (window.obsstudio) {
  let answered = false;
  const check = () => {
    try {
      window.obsstudio.getStatus(s => { answered = true; setLive(!!s && !!(s.streaming || s.recording || s.replaybuffer || s.virtualcam)); });
    } catch (e) { setLive(true); }
  };
  check();
  setInterval(check, 1000);
  setTimeout(() => { if (!answered) setLive(true); }, 3000);
  ['obsStreamingStarted', 'obsRecordingStarted', 'obsReplaybufferStarted', 'obsVirtualcamStarted'].forEach(n => window.addEventListener(n, () => setLive(true)));
  // streaming = null, a key listen() never makes: a hidden source closes its connection even while OBS records
  // (2026-12-16: with '' the empty list matched and the pictures kept coming).
  window.addEventListener('obsSourceVisibleChanged', e => { shown = !!(e.detail && e.detail.visible); streaming = null; layout(); });
}
// This page's version. When the app answers with another, the app was updated while OBS kept this page
// open: the page loads itself again (owner, 2026-12-16: an OBS open since the day before kept the old page,
// which could not read the new pictures, and showed nothing). At most once in 10 s, should it go wrong.
const PAGE = {{PAGE}};
function reload() {
  try {
    if (Date.now() - +(sessionStorage.getItem('fpReload') || 0) < 10000) return;
    sessionStorage.setItem('fpReload', String(Date.now()));
  } catch (e) {}
  location.reload();
}
// Smoothness (owner, 2026-12-16: the overlays in OBS were less smooth than on the screen). Before, a box
// decoded one picture at a time, dropped the ones that came meanwhile, and showed each the moment it was
// ready, out of step with OBS. Now every picture says when the app drew it; the page decodes a few at once
// and shows each one the same short time after it was drawn, at the browser's own frame rate (OBS's): pictures
// that arrive unevenly still show evenly, and the boxes keep step with each other. The wait is the time most
// pictures need to arrive and be decoded, measured all along.
let offset = null;                       // page clock minus app clock: the quickest trip seen lately
let lows = [Infinity, Infinity], lowsAt = 0;
let delay = 40;                          // ms from the app drawing a picture to the page showing it
let target = 40, targetAt = 0;
const lates = [];                        // how long after being drawn the last pictures were ready (ms)
let gen = 0;                             // counts the connections: a picture from an older one is dropped
function trip(stamp) {
  const now = performance.now();
  if (now - lowsAt > 2000) { lows = [lows[1], Infinity]; lowsAt = now; }
  lows[1] = Math.min(lows[1], now - stamp);
  offset = Math.min(lows[0], lows[1]);
}
// A new connection: the app may have been closed and opened again, so everything is measured anew.
function restart() {
  gen++;
  offset = null; lows = [Infinity, Infinity]; lowsAt = 0;
  lates.length = 0; delay = 40; target = 40; targetAt = 0;
  for (const id in boxes) { drop(boxes[id]); boxes[id].shown = -Infinity; }
}
function box(id) {
  if (boxes[id]) return boxes[id];
  const canvas = document.createElement('canvas');
  document.body.appendChild(canvas);
  return boxes[id] = { id, canvas, ctx: canvas.getContext('2d'), queue: [], shown: -Infinity, decoding: 0, waiting: null };
}
function drop(b) {
  for (const f of b.queue) if (f.picture) f.picture.close();
  b.queue = [];
  b.waiting = null;
}
// Waiting to show, oldest first: a picture, or null to hide the box.
function enqueue(b, stamp, picture) {
  if (stamp <= b.shown) { if (picture) picture.close(); return; }
  let i = b.queue.length;
  while (i > 0 && b.queue[i - 1].stamp > stamp) i--;
  b.queue.splice(i, 0, { stamp, picture });
  // Nothing shows them (the page out of sight): only the newest few are kept. While the page shows pictures,
  // the queue holds the ones still waiting their turn, up to 250 ms of them: a tighter cap would drop the next
  // one due, again and again, and freeze a 64-a-second box (found in review, 2026-12-16).
  const cap = performance.now() - ticked > 250 ? 12 : 64;
  while (b.queue.length > cap) { const old = b.queue.shift(); if (old.picture) old.picture.close(); }
}
// The PNG's bytes (atob measured 3.5 times faster than fetching a data: address, 2026-12-16).
function bytesOf(data) {
  if (Uint8Array.fromBase64) return new Blob([Uint8Array.fromBase64(data)], { type: 'image/png' });
  const bin = atob(data);
  const bytes = new Uint8Array(bin.length);
  for (let i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
  return new Blob([bytes], { type: 'image/png' });
}
// Two pictures of a box decode at once; one that comes while both are busy waits, and a newer one takes its
// place (the browser is behind: the oldest are skipped, never the newest).
function decode(b, stamp, data) {
  if (b.decoding >= 2) { b.waiting = { stamp, data, g: gen }; return; }
  run(b, stamp, data, gen);
}
async function run(b, stamp, data, g) {
  b.decoding++;
  try {
    const picture = await createImageBitmap(bytesOf(data));
    if (g !== gen || boxes[b.id] !== b) picture.close();
    else {
      // A picture drawn long ago (a box that has not changed since) says nothing about the trip.
      const late = offset === null ? Infinity : performance.now() - (stamp + offset);
      if (late < 1000) { lates.push(late); if (lates.length > 600) lates.shift(); }
      enqueue(b, stamp, picture);
    }
  } catch (e) {}
  b.decoding--;
  if (b.waiting && boxes[b.id] === b) { const w = b.waiting; b.waiting = null; if (w.g === gen) run(b, w.stamp, w.data, w.g); }
}
function show(b, f) {
  b.shown = f.stamp;
  if (!f.picture) { b.canvas.style.visibility = 'hidden'; return; }
  const p = f.picture;
  if (b.canvas.width !== p.width || b.canvas.height !== p.height) { b.canvas.width = p.width; b.canvas.height = p.height; }
  b.ctx.clearRect(0, 0, b.canvas.width, b.canvas.height);
  b.ctx.drawImage(p, 0, 0);
  p.close();
  b.canvas.style.visibility = 'visible';
}
let ticked = 0;
function step() {
  const now = performance.now();
  ticked = now;
  if (offset === null) return;
  if (lates.length && now - targetAt > 250) {
    targetAt = now;
    const sorted = lates.slice().sort((x, y) => x - y);
    target = Math.min(250, Math.max(8, sorted[Math.floor(sorted.length * 0.95)] + 6));
  }
  // Up at once (a late picture would skip), down slowly (no jump forward).
  delay = target > delay ? target : delay + (target - delay) * 0.02;
  const due = now - offset - delay;
  for (const id in boxes) {
    const b = boxes[id];
    let pick = -1;
    while (pick + 1 < b.queue.length && b.queue[pick + 1].stamp <= due) pick++;
    if (pick < 0) continue;
    for (let i = 0; i < pick; i++) if (b.queue[i].picture) b.queue[i].picture.close();
    const f = b.queue[pick];
    b.queue.splice(0, pick + 1);
    show(b, f);
  }
}
function tick() { requestAnimationFrame(tick); step(); }
requestAnimationFrame(tick);
// Should the browser stop calling back with its frames, the pictures still show, ten a second.
setInterval(() => { if (performance.now() - ticked > 250) step(); }, 100);
// One connection for every box of the page (a browser keeps at most 6 open per address).
function listen(ids) {
  const key = ids.join(',') + (live ? '' : '|idle');
  if (key === streaming) return;
  streaming = key;
  if (source) source.close();
  source = null;
  if (!ids.length) return;
  source = new EventSource('/events?ids=' + encodeURIComponent(ids.join(',')) + '&v=' + PAGE + (live ? '' : '&idle=1'));
  source.addEventListener('open', restart);
  // ""name drawn-at picture"" and ""name drawn-at"".
  source.addEventListener('frame', e => {
    const d = e.data, a = d.indexOf(' '), z = d.indexOf(' ', a + 1);
    if (a < 0 || z < 0) return;
    const stamp = +d.slice(a + 1, z);
    if (!isFinite(stamp)) return;
    trip(stamp);
    const b = boxes[d.slice(0, a)];
    if (b) decode(b, stamp, d.slice(z + 1));
  });
  source.addEventListener('hide', e => {
    const parts = e.data.split(' '), stamp = +parts[1];
    if (!isFinite(stamp)) return;
    trip(stamp);
    const b = boxes[parts[0]];
    if (b) enqueue(b, stamp, null);
  });
}
// A picture is never stretched: when the source in OBS has another shape than the scene size picked in
// the app, the box keeps its own shape inside its area (2026-11-30: a 21:9 scene with a 16:9 size), and
// stays on its side of the screen (a box at the right edge stays at the right edge).
function place(b, p) {
  const s = b.canvas.style;
  s.objectFit = 'contain';
  s.opacity = String(typeof p.o === 'number' ? p.o : 1);
  if (single) { s.left = '0'; s.top = '0'; s.width = '100%'; s.height = '100%'; return; }
  s.left = (p.x * 100) + '%'; s.top = (p.y * 100) + '%'; s.width = (p.w * 100) + '%'; s.height = (p.h * 100) + '%';
  const side = (at, size) => (size < 1 ? Math.min(1, Math.max(0, at / (1 - size))) : 0.5) * 100 + '%';
  s.objectPosition = side(p.x, p.w) + ' ' + side(p.y, p.h);
}
async function layout() {
  try {
    const answer = await fetch('/layout.json', { cache: 'no-store' });
    const json = await answer.json();
    if (json.page !== PAGE) { reload(); return; }
    const list = json.boxes;
    const seen = [];
    for (const p of list) {
      if (single && p.id !== single) continue;
      seen.push(p.id);
      place(box(p.id), p);
    }
    for (const id in boxes) if (!seen.includes(id)) { drop(boxes[id]); boxes[id].canvas.remove(); delete boxes[id]; }
    listen(shown ? seen.sort() : []);
  } catch (e) {}
}
layout();
setInterval(layout, 1000);
</script></body></html>";

        /// <summary>A plain page with the links, for someone who opens the address in a browser.</summary>
        public static string Index(ObsServer server, IEnumerable<ObsServer.Place> layout)
        {
            var html = new StringBuilder();
            html.Append("<!doctype html><html><head><meta charset=\"utf-8\"><title>Forza Paddock · OBS</title>");
            html.Append("<style>body{font:15px 'Segoe UI',sans-serif;background:#0d0f10;color:#eef1ea;margin:32px}a{color:#caff02}h1{font-size:22px}li{margin:6px 0}</style></head><body>");
            html.Append("<h1>Forza Paddock · OBS</h1><p>").Append(WebUtility.HtmlEncode(T.Get("obs.page.help"))).Append("</p><ul>");
            var all = server.Url("/layout");
            html.Append("<li><a href=\"").Append(all).Append("\">").Append(all).Append("</a> — ").Append(WebUtility.HtmlEncode(T.Get("obs.layout"))).Append("</li>");
            foreach (var place in layout.OrderBy(p => p.Id))
            {
                var url = server.Url("/box/" + place.Id);
                html.Append("<li><a href=\"").Append(url).Append("\">").Append(url).Append("</a></li>");
            }
            html.Append("</ul></body></html>");
            return html.ToString();
        }
    }
}
