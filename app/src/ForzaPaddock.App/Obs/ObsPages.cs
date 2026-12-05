using System.Collections.Generic;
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
        public const string Viewer = @"<!doctype html>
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
function setLive(on) { if (on === live) return; live = on; streaming = ''; layout(); }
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
  window.addEventListener('obsSourceVisibleChanged', e => { shown = !!(e.detail && e.detail.visible); streaming = ''; layout(); });
}
function box(id) {
  if (boxes[id]) return boxes[id];
  const canvas = document.createElement('canvas');
  document.body.appendChild(canvas);
  return boxes[id] = { canvas, ctx: canvas.getContext('2d'), busy: false, next: null };
}
// The newest picture of a box; one that arrives while another is being decoded waits, and a newer one replaces it.
async function draw(b, data) {
  if (b.busy) { b.next = data; return; }
  b.busy = true;
  try {
    const bin = atob(data);
    const bytes = new Uint8Array(bin.length);
    for (let i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
    const picture = await createImageBitmap(new Blob([bytes], { type: 'image/png' }));
    if (b.canvas.width !== picture.width || b.canvas.height !== picture.height) { b.canvas.width = picture.width; b.canvas.height = picture.height; }
    b.ctx.clearRect(0, 0, b.canvas.width, b.canvas.height);
    b.ctx.drawImage(picture, 0, 0);
    picture.close();
    b.canvas.style.visibility = 'visible';
  } catch (e) {}
  b.busy = false;
  if (b.next) { const n = b.next; b.next = null; draw(b, n); }
}
// One connection for every box of the page (a browser keeps at most 6 open per address).
function listen(ids) {
  const key = ids.join(',') + (live ? '' : '|idle');
  if (key === streaming) return;
  streaming = key;
  if (source) source.close();
  source = null;
  if (!ids.length) return;
  source = new EventSource('/events?ids=' + encodeURIComponent(ids.join(',')) + (live ? '' : '&idle=1'));
  source.addEventListener('frame', e => {
    const space = e.data.indexOf(' ');
    const b = boxes[e.data.slice(0, space)];
    if (b) draw(b, e.data.slice(space + 1));
  });
  source.addEventListener('hide', e => { const b = boxes[e.data]; if (b) { b.next = null; b.canvas.style.visibility = 'hidden'; } });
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
    const list = (await answer.json()).boxes;
    const seen = [];
    for (const p of list) {
      if (single && p.id !== single) continue;
      seen.push(p.id);
      place(box(p.id), p);
    }
    for (const id in boxes) if (!seen.includes(id)) { boxes[id].canvas.remove(); delete boxes[id]; }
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
