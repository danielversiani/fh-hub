import { mountCharts } from './charts';
import { CHANNELS, channel, css, type ChannelId } from './channels';
import {
  className,
  formatTime,
  gapAt,
  groupTracks,
  lapDuration,
  lapEnd,
  lapMetaSchema,
  nextAfter,
  sameRoute,
  sameTrack,
  spotAtTime,
  toLap,
  valueAt,
  type Lap,
  type LapMeta,
  type Track,
} from './lap';
import { LAP_A_COLOR, LAP_B_COLOR, mountTelemetry3D, nearestIndex } from './view';
import { z } from 'zod';

/**
 * The "Análise 3D" window of the Windows app (ADR-0025). The app hosts this page in WebView2 and
 * talks to it by messages: it sends the list of recorded laps and, on request, a lap's file.
 * Nothing leaves the player's PC. Opened in a normal browser, `?a=<url>&b=<url>` loads two lap files.
 *
 * The owner's asks of 2026-11-28: a car for each lap moving on the track, a long timeline with a
 * play mode that loops until paused, several channels at once, 2D charts under the 3D view, and
 * the two laps side by side with one camera. Of 2026-11-30: send a lap from here, where it is
 * easier to tell which is which. The page only asks: the app shows the questions, and does the rest.
 */

interface WebViewHost {
  postMessage(message: unknown): void;
  addEventListener(type: 'message', listener: (event: { data: unknown }) => void): void;
}

declare global {
  interface Window {
    chrome?: { webview?: WebViewHost };
  }
}

type Lang = 'pt-br' | 'en';

const TEXT = {
  'pt-br': {
    lapA: 'Volta A',
    lapB: 'Volta B',
    none: 'nenhuma',
    lap: 'Volta',
    run: 'Corrida',
    car: 'Carro',
    circuit: 'Circuito',
    sprint: 'Ponto a ponto',
    best: 'melhor',
    empty:
      'Nenhuma volta gravada ainda. Termine uma volta (ou uma corrida de ponto a ponto) com o app aberto.',
    delta: 'Diferença no ponto',
    ahead: 'B à frente',
    behind: 'B atrás',
    side: 'Lado a lado',
    charts: 'Gráficos 2D',
    play: 'Tocar',
    pause: 'Pausar',
    atPoint: 'no ponto da volta A',
    favorite: 'Marcar como favorita',
    unfavorite: 'Tirar das favoritas',
    remove: 'Apagar',
    send: 'Enviar',
    sending: 'Enviando…',
    sentLap: 'Enviada',
    sentBenchmark: 'Enviada (benchmark)',
    hint: 'Arraste para mover · botão direito para girar · roda para aproximar · 1 a 7 ligam e desligam gráficos · espaço: tocar/pausar · S: lado a lado · G: gráficos 2D',
  },
  en: {
    lapA: 'Lap A',
    lapB: 'Lap B',
    none: 'none',
    lap: 'Lap',
    run: 'Run',
    car: 'Car',
    circuit: 'Circuit',
    sprint: 'Point to point',
    best: 'best',
    empty: 'No laps recorded yet. Finish a lap (or a point-to-point race) with the app open.',
    delta: 'Gap at this point',
    ahead: 'B ahead',
    behind: 'B behind',
    side: 'Side by side',
    charts: '2D charts',
    play: 'Play',
    pause: 'Pause',
    atPoint: "at lap A's point",
    favorite: 'Mark as a favourite',
    unfavorite: 'Remove from favourites',
    remove: 'Delete',
    send: 'Send',
    sending: 'Sending…',
    sentLap: 'Sent',
    sentBenchmark: 'Sent (benchmark)',
    hint: 'Drag to move · right button to rotate · wheel to zoom · 1 to 7 turn graphs on and off · space: play/pause · S: side by side · G: 2D charts',
  },
} as const;

const inbound = z.discriminatedUnion('type', [
  z.object({
    type: z.literal('list'),
    lang: z.enum(['pt-br', 'en']),
    /** Only the collaborators' app sends laps. */
    canSend: z.boolean().default(false),
    laps: z.array(lapMetaSchema),
  }),
  z.object({ type: z.literal('lap'), file: z.string(), data: z.unknown() }),
  // The app's lap list asks for one lap as A (its "Open" button).
  z.object({ type: z.literal('select'), file: z.string() }),
]);

/** What the player chose last time (kept in the page's own storage when it has one). */
const prefsSchema = z.object({
  channels: z.array(z.enum(['pedals', 'balance', 'rpm', 'yaw', 'tyresF', 'tyresR', 'speed'])),
  split: z.boolean(),
  charts: z.boolean(),
  speed: z.number().positive().max(8),
});
type Prefs = z.infer<typeof prefsSchema>;

const STYLE = `
  :root { color-scheme: dark; --accent: #caff02; --bg: #0d0f10; --panel: rgba(22,25,27,.94); --line: #2a2f33; --muted: #9aa1a9; }
  * { box-sizing: border-box; }
  html, body { margin: 0; height: 100%; background: var(--bg); color: #e8eaec; font: 14px "Segoe UI", system-ui, sans-serif; overflow: hidden; }
  .app { display: grid; grid-template-rows: auto minmax(0, 1fr) auto auto; height: 100%; }
  .top { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 8px 16px; padding: 8px 12px; background: #121517; border-bottom: 1px solid var(--line); }
  .laps { display: flex; flex-wrap: wrap; align-items: center; gap: 6px 10px; }
  .laps label { font: 600 13px "Bahnschrift SemiBold", "Segoe UI", sans-serif; letter-spacing: .04em; text-transform: uppercase; }
  .laps select { width: 300px; }
  .slot { display: flex; flex-wrap: wrap; align-items: center; gap: 4px; margin-right: 8px; }
  .slot label { margin-right: 4px; }
  .act { display: inline-flex; align-items: center; justify-content: center; gap: 7px; height: 31px; min-width: 31px; padding: 0 7px; border-radius: 2px; border: 1px solid transparent;
         background: transparent; color: var(--muted); font: 600 13px "Bahnschrift SemiBold", "Segoe UI", sans-serif; cursor: pointer; }
  .act svg { width: 16px; height: 16px; display: block; }
  .act:hover { background: #22272a; color: #f2f4f5; }
  .act.star.on { color: var(--accent); }
  .act.remove:hover { color: #f87171; }
  .act.send { padding: 0 12px; background: #1e2225; border-color: var(--line); color: #f2f4f5; }
  .act.send:hover { background: #272c30; border-color: var(--muted); }
  .sent { padding: 0 8px; color: var(--accent); font: 600 13px "Bahnschrift SemiBold", "Segoe UI", sans-serif; }
  .sent.wait { color: var(--muted); }
  .app.none .stage > :not(.empty), .app.none .timeline, .app.none .bottom { display: none; }
  .bar { display: flex; flex-wrap: wrap; gap: 4px; }
  .stage { position: relative; min-height: 0; overflow: hidden; }
  .stage > canvas { position: absolute; inset: 0; width: 100%; height: 100%; display: block; }
  .tab { position: relative; white-space: nowrap; padding: 6px 18px 6px 24px; border-radius: 2px; border: 1px solid transparent; background: transparent; color: #c9ced2;
         font: 600 13px "Bahnschrift SemiBold", "Segoe UI", sans-serif; letter-spacing: .02em; cursor: pointer; }
  .tab:hover { background: #22272a; }
  .tab .dots { position: absolute; left: 9px; top: 50%; transform: translateY(-50%); display: flex; flex-direction: column; gap: 2px; }
  .tab .dots i { display: block; width: 8px; height: 4px; border-radius: 1px; opacity: .3; }
  .tab.on { color: #f2f4f5; background: #232a14; border-color: #4c5d12; }
  .tab.on .dots i { opacity: 1; }
  .tab small { position: absolute; top: 1px; right: 5px; font: 9px "Segoe UI", sans-serif; color: var(--muted); }
  .tab.view { padding-left: 14px; border-color: var(--line); }
  .tab.view.on { background: var(--accent); color: #0d0f10; border-color: var(--accent); }
  .tab.view.on small { color: #3b4a00; }
  .tab[disabled] { opacity: .35; cursor: default; }
  .legend { position: absolute; left: 50%; top: 10px; transform: translateX(-50%); color: var(--muted); font-size: 12px; text-align: center; line-height: 1.6; pointer-events: none;
            text-shadow: 0 1px 2px #000; max-width: calc(100% - 24px); }
  .legend span { white-space: nowrap; margin: 0 8px; }
  .hint { position: absolute; left: 50%; bottom: 8px; transform: translateX(-50%); color: var(--muted); font-size: 11px; opacity: .7; white-space: nowrap; pointer-events: none; }
  .tag { position: absolute; top: 10px; font: 600 13px "Bahnschrift SemiBold", "Segoe UI", sans-serif; letter-spacing: .06em; text-transform: uppercase; padding: 4px 8px;
         background: var(--panel); border: 1px solid var(--line); border-radius: 2px; pointer-events: none; }
  select { background: #1e2225; color: #e8eaec; border: 1px solid var(--line); border-radius: 2px; padding: 5px 8px; font: inherit; max-width: 100%; }
  .readout { padding: 10px 14px; background: var(--panel); border: 1px solid var(--line); border-radius: 2px; font-size: 13px; }
  .readout.float { position: absolute; right: 12px; bottom: 30px; min-width: 280px; box-shadow: 5px 5px 0 rgba(0,0,0,.5); }
  .readout .grid { display: grid; grid-template-columns: auto auto auto; gap: 3px 14px; align-items: baseline; }
  .readout .head { font: 600 12px "Bahnschrift SemiBold", "Segoe UI", sans-serif; letter-spacing: .06em; }
  .readout .name { color: var(--muted); }
  .readout strong { font-variant-numeric: tabular-nums; text-align: right; white-space: nowrap; }
  .readout .foot { margin-top: 8px; padding-top: 6px; border-top: 1px solid var(--line); display: flex; justify-content: space-between; gap: 12px; }
  .readout .note { color: var(--muted); font-size: 11px; margin-top: 4px; }
  .timeline { display: flex; align-items: center; gap: 12px; padding: 8px 12px; background: #121517; border-top: 1px solid var(--line); border-bottom: 1px solid var(--line); }
  .timeline .play { min-width: 96px; padding: 7px 12px; border: 0; border-radius: 2px; background: var(--accent); color: #0d0f10; font: 600 14px "Bahnschrift SemiBold", "Segoe UI", sans-serif; cursor: pointer; box-shadow: 3px 3px 0 rgba(0,0,0,.55); }
  .timeline .time { font: 600 15px "Bahnschrift SemiBold", "Segoe UI", sans-serif; font-variant-numeric: tabular-nums; white-space: nowrap; min-width: 150px; }
  .timeline input[type=range] { flex: 1; min-width: 120px; accent-color: var(--accent); height: 26px; cursor: pointer; }
  .bottom { display: none; grid-template-columns: minmax(0, 1fr) 300px; height: clamp(150px, 28vh, 340px); }
  .bottom.on { display: grid; }
  .charts { position: relative; min-width: 0; }
  .charts canvas { position: absolute; inset: 0; width: 100%; height: 100%; display: block; cursor: crosshair; }
  .bottom .readout { border-width: 0 0 0 1px; border-radius: 0; overflow: auto; }
  .empty { position: absolute; inset: 0; display: grid; place-items: center; color: var(--muted); padding: 24px; text-align: center; }
`;

function el<K extends keyof HTMLElementTagNameMap>(
  tag: K,
  attrs: Record<string, string> = {},
  ...children: (Node | string)[]
): HTMLElementTagNameMap[K] {
  const node = document.createElement(tag);
  for (const [k, v] of Object.entries(attrs)) node.setAttribute(k === 'className' ? 'class' : k, v);
  node.append(...children);
  return node;
}

/** Icons of the lap's buttons, drawn here (16 × 16). */
const ICONS = {
  star: 'M8 1.6l1.95 4.1 4.45.6-3.25 3.1.8 4.45L8 11.7l-3.95 2.15.8-4.45L1.6 6.3l4.45-.6z',
  send: 'M1.8 8L14.2 2.2 10.6 13.8 7.6 9.4zM7.6 9.4L14.2 2.2',
  remove: 'M2.8 4.2h10.4M6 4.2V2.4h4v1.8M4.2 4.2l.6 9.4h6.4l.6-9.4M6.6 6.8v4.4M9.4 6.8v4.4',
} as const;

function icon(name: keyof typeof ICONS, filled = false): SVGSVGElement {
  const ns = 'http://www.w3.org/2000/svg';
  const svg = document.createElementNS(ns, 'svg');
  svg.setAttribute('viewBox', '0 0 16 16');
  svg.setAttribute('aria-hidden', 'true');
  const path = document.createElementNS(ns, 'path');
  path.setAttribute('d', ICONS[name]);
  path.setAttribute('fill', filled ? 'currentColor' : 'none');
  path.setAttribute('stroke', 'currentColor');
  path.setAttribute('stroke-width', '1.2');
  path.setAttribute('stroke-linejoin', 'round');
  path.setAttribute('stroke-linecap', 'round');
  svg.append(path);
  return svg;
}

function loadPrefs(): Prefs {
  const fallback: Prefs = { channels: ['pedals'], split: false, charts: true, speed: 1 };
  try {
    const parsed = prefsSchema.safeParse(JSON.parse(localStorage.getItem('fp-3d') ?? 'null'));
    return parsed.success ? parsed.data : fallback;
  } catch {
    return fallback;
  }
}

function savePrefs(p: Prefs) {
  try {
    localStorage.setItem('fp-3d', JSON.stringify(p));
  } catch {
    // No storage here (the app's page has none): the choices last while the window is open.
  }
}

function start() {
  const style = el('style');
  style.textContent = STYLE;
  document.head.append(style);

  const prefs = loadPrefs();
  const top = el('div', { className: 'top' });
  const stage = el('div', { className: 'stage' });
  const canvas = el('canvas');
  const chartsBox = el('div', { className: 'charts' });
  const chartsCanvas = el('canvas');
  chartsBox.append(chartsCanvas);
  const bottom = el('div', { className: 'bottom' }, chartsBox);
  const timeline = el('div', { className: 'timeline' });
  const app = el('div', { className: 'app' }, top, stage, timeline, bottom);
  stage.append(canvas);
  document.body.append(app);
  const view = mountTelemetry3D(canvas);

  const host = window.chrome?.webview;
  let lang: Lang = navigator.language.toLowerCase().startsWith('pt') ? 'pt-br' : 'en';
  let metas: LapMeta[] = [];
  let canSend = false;
  const cache = new Map<string, Lap>();
  let on: ChannelId[] = [...prefs.channels];
  let split = prefs.split;
  let chartsOn = prefs.charts;
  let speed = prefs.speed;
  let fileA = '';
  let fileB = '';
  let announced = false;
  let lapA: Lap | undefined;
  let lapB: Lap | undefined;
  /** Seconds into lap A: where both cars are shown. */
  let time = 0;
  let playing = false;
  let last = 0;
  /** The player is dragging the timeline: it does not jump back under the pointer. */
  let sliding = false;

  const bar = el('div', { className: 'bar' });
  const legend = el('div', { className: 'legend' });
  const hint = el('div', { className: 'hint' });
  const tagA = el('div', { className: 'tag' });
  const tagB = el('div', { className: 'tag' });
  const selectA = el('select', { id: 'lapA' });
  const selectB = el('select', { id: 'lapB' });
  const laps = el('div', { className: 'laps' });
  const values = el('div');
  const readout = el('div', { className: 'readout' }, values);
  const empty = el('div', { className: 'empty' });
  top.append(laps, bar);
  stage.append(legend, hint, tagA, tagB);
  const side = el('button', { className: 'tab view', type: 'button' });
  const flat = el('button', { className: 'tab view', type: 'button' });
  side.addEventListener('click', () => toggleSplit());
  flat.addEventListener('click', () => toggleCharts());

  const playButton = el('button', { type: 'button', className: 'play' });
  const speedSelect = el(
    'select',
    { id: 'speed' },
    ...[0.25, 0.5, 1, 2, 4].map((v) => el('option', { value: String(v) }, `${v}×`)),
  );
  speedSelect.value = String(speed);
  const timeText = el('div', { className: 'time' });
  const slider = el('input', { type: 'range', min: '0', max: '1000', step: '1', value: '0' });
  timeline.append(playButton, speedSelect, timeText, slider, side, flat);

  const charts = mountCharts(chartsCanvas, (dA) => {
    // A point picked on the charts: lap A's moment there.
    if (!lapA) return;
    playing = false;
    time = valueAt(lapA, 't', dA);
    update();
  });

  function keep() {
    savePrefs({ channels: on, split, charts: chartsOn, speed });
  }

  function renderBar() {
    const tabs = CHANNELS.map((c, i) => {
      const b = el(
        'button',
        { className: 'tab' + (on.includes(c.id) ? ' on' : ''), type: 'button' },
        el(
          'span',
          { className: 'dots' },
          ...c.swatch.map((s) => el('i', { style: `background:${css(s)}` })),
        ),
        c.label[lang],
        el('small', {}, String(i + 1)),
      );
      b.addEventListener('click', () => toggle(c.id));
      return b;
    });
    side.className = 'tab view' + (split && lapB ? ' on' : '');
    side.replaceChildren(TEXT[lang].side, el('small', {}, 'S'));
    if (lapB) side.removeAttribute('disabled');
    else side.setAttribute('disabled', '');
    flat.className = 'tab view' + (chartsOn ? ' on' : '');
    flat.replaceChildren(TEXT[lang].charts, el('small', {}, 'G'));
    bar.replaceChildren(...tabs);
    // The readout sits beside the 2D charts, or over the 3D view when they are off.
    bottom.className = 'bottom' + (chartsOn ? ' on' : '');
    readout.className = 'readout' + (chartsOn ? '' : ' float');
    if (chartsOn) bottom.append(readout);
    else stage.append(readout);
    legend.replaceChildren(
      ...on.map((id) => {
        const c = channel(id);
        return el('span', {}, `${c.label[lang]}: ${c.legend[lang]}`);
      }),
    );
    hint.textContent = TEXT[lang].hint;
    const sideBySide = split && !!lapB;
    tagA.style.display = tagB.style.display = sideBySide ? '' : 'none';
    tagA.textContent = TEXT[lang].lapA;
    tagB.textContent = TEXT[lang].lapB;
    tagA.style.color = LAP_A_COLOR;
    tagB.style.color = LAP_B_COLOR;
    tagA.style.left = '14px';
    tagB.style.left = 'calc(50% + 14px)';
    legend.style.top = sideBySide ? '44px' : '10px';
  }

  function toggle(id: ChannelId) {
    on = on.includes(id)
      ? on.filter((x) => x !== id)
      : CHANNELS.map((c) => c.id).filter((x) => x === id || on.includes(x));
    view.setChannels(on);
    keep();
    renderBar();
    refreshCharts();
    update();
  }

  function toggleSplit() {
    if (!lapB) return;
    split = !split;
    view.setSplit(split);
    keep();
    renderBar();
  }

  function toggleCharts() {
    chartsOn = !chartsOn;
    keep();
    renderBar();
    refreshCharts();
  }

  function refreshCharts() {
    charts.setData(chartsOn && lapA ? { a: lapA, b: lapB, channels: on, lang } : null);
    update();
  }

  function describe(m: LapMeta, best: boolean): string {
    const date = new Date(m.recordedAt);
    const when = isNaN(date.getTime())
      ? ''
      : date.toLocaleString(lang === 'pt-br' ? 'pt-BR' : 'en-GB', {
          day: '2-digit',
          month: '2-digit',
          hour: '2-digit',
          minute: '2-digit',
        });
    const kind = m.isLap ? TEXT[lang].lap : TEXT[lang].run;
    // The star is the player's mark, as in the app's list; the best lap is said in words.
    const star = m.favorite ? '★ ' : '';
    const marks = (best ? ` · ${TEXT[lang].best}` : '') + (m.sent ? ` · ${sentText(m)}` : '');
    return `${star}${when} · ${kind} ${formatTime(m.time)}${marks}`;
  }

  function sentText(m: LapMeta): string {
    const text = TEXT[lang];
    return m.sent === 'sending'
      ? text.sending
      : m.sent === 'benchmark'
        ? text.sentBenchmark
        : text.sentLap;
  }

  function carName(m: LapMeta): string {
    return `${m.carName || `${TEXT[lang].car} ${m.carOrdinal}`} ${className(m.carClass)}`;
  }

  /** A lap's choice with its buttons: star, send (or how it was sent) and delete. */
  function slot(
    id: string,
    label: string,
    colour: string,
    select: HTMLElement,
    file: string,
  ): HTMLElement {
    const box = el(
      'div',
      { className: 'slot' },
      el('label', { style: `color:${colour}`, for: id }, label),
      select,
    );
    const m = metas.find((x) => x.file === file);
    if (!m || !host) return box;
    const text = TEXT[lang];
    const act = (type: 'favorite' | 'send' | 'delete', name: string, ...content: Node[]) => {
      const b = el('button', { type: 'button', title: name, 'aria-label': name }, ...content);
      b.addEventListener('click', () => host.postMessage({ type, file }));
      return b;
    };
    const star = act(
      'favorite',
      m.favorite ? text.unfavorite : text.favorite,
      icon('star', m.favorite),
    );
    star.className = 'act star' + (m.favorite ? ' on' : '');
    star.setAttribute('aria-pressed', String(m.favorite));
    box.append(star);
    if (m.sent) {
      const wait = m.sent === 'sending' ? ' wait' : '';
      box.append(el('span', { className: 'sent' + wait }, sentText(m)));
    } else if (canSend) {
      const send = act('send', text.send, icon('send'));
      send.className = 'act send';
      send.append(text.send);
      box.append(send);
    }
    const remove = act('delete', text.remove, icon('remove'));
    remove.className = 'act remove';
    box.append(remove);
    return box;
  }

  function trackName(t: Track): string {
    const kind = t.isLap ? TEXT[lang].circuit : TEXT[lang].sprint;
    const km =
      t.metres > 0
        ? ` · ${(t.metres / 1000).toLocaleString(lang === 'pt-br' ? 'pt-BR' : 'en-GB', { maximumFractionDigits: 1 })} km`
        : '';
    return `${kind} ${t.number}${km}`;
  }

  /** Options in groups, one per label, in the order of the list. */
  function grouped(list: LapMeta[], label: (m: LapMeta) => string): HTMLElement[] {
    const groups = new Map<string, LapMeta[]>();
    for (const m of list) groups.set(label(m), [...(groups.get(label(m)) ?? []), m]);
    return [...groups].map(([name, items]) =>
      el(
        'optgroup',
        { label: name },
        ...items.map((m) => el('option', { value: m.file }, describe(m, isBest(m)))),
      ),
    );
  }

  /** B: the one chosen if it is on A's track, or else the best of A's car there, or of any car. */
  function chooseB(): string {
    const a = metas.find((m) => m.file === fileA);
    if (!a) return '';
    const others = metas.filter((m) => m.file !== fileA && sameTrack(m, a));
    if (fileB && others.some((m) => m.file === fileB)) return fileB;
    const fastest = (list: LapMeta[]) => [...list].sort((x, y) => x.time - y.time)[0]?.file;
    return fastest(others.filter((m) => sameRoute(m, a))) ?? fastest(others) ?? '';
  }

  function isBest(m: LapMeta): boolean {
    return !metas.some((o) => o !== m && sameRoute(o, m) && o.time < m.time);
  }

  function renderLaps() {
    app.classList.toggle('none', metas.length === 0);
    if (metas.length === 0) {
      empty.textContent = TEXT[lang].empty;
      stage.append(empty);
      laps.style.display = readout.style.display = 'none';
      lapA = lapB = undefined;
      playing = false;
      return;
    }
    empty.remove();
    laps.style.display = readout.style.display = '';
    // A: by track and car, the newest lap first. B: only laps of A's track, by car.
    const tracks = groupTracks(metas);
    selectA.replaceChildren(
      ...tracks.flatMap((t) => grouped(t.laps, (m) => `${trackName(t)} · ${carName(m)}`)),
    );
    if (!metas.some((m) => m.file === fileA)) fileA = metas[0]!.file;
    fileB = chooseB();
    const trackA = tracks.find((t) => t.laps.some((m) => m.file === fileA))!;
    selectB.replaceChildren(
      el('option', { value: '' }, TEXT[lang].none),
      ...grouped(
        trackA.laps.filter((m) => m.file !== fileA),
        carName,
      ),
    );
    selectA.value = fileA;
    selectB.value = fileB;
    renderSlots();
    request();
  }

  function renderSlots() {
    laps.replaceChildren(
      slot('lapA', TEXT[lang].lapA, LAP_A_COLOR, selectA, fileA),
      slot('lapB', TEXT[lang].lapB, LAP_B_COLOR, selectB, fileB),
    );
  }

  selectA.addEventListener('change', () => {
    fileA = selectA.value;
    // Another track: B comes from that track.
    renderLaps();
  });
  selectB.addEventListener('change', () => {
    fileB = selectB.value;
    renderSlots();
    request();
  });

  function request() {
    for (const file of [fileA, fileB]) {
      if (file && !cache.has(file)) host?.postMessage({ type: 'load', file });
    }
    show();
  }

  function show() {
    const a = cache.get(fileA);
    if (!a) return;
    const b = fileB ? cache.get(fileB) : undefined;
    if (fileB && !b) return;
    const changed = a !== lapA || b !== lapB;
    lapA = a;
    lapB = b;
    // The same two laps (one was only starred or sent): the 3D view stays as it is.
    if (changed) {
      view.setChannels(on);
      view.setSplit(split && !!b);
      view.setLaps(a, b);
      time = Math.min(time, lapDuration(a));
      renderBar();
      refreshCharts();
    }
    if (!announced) {
      announced = true;
      requestAnimationFrame(() => host?.postMessage({ type: 'shown' }));
    }
  }

  /** Both cars at `time`, the compared point where car A is, and every reading of that moment. */
  function update() {
    const a = lapA;
    if (!a) return;
    const duration = lapDuration(a);
    time = Math.max(0, Math.min(duration, time));
    const spotA = spotAtTime(a, time);
    const b = lapB;
    const spotB = b ? spotAtTime(b, Math.min(time, lapDuration(b))) : undefined;
    view.setCursor({ a: spotA, b: spotB, dA: spotA.d });
    const endA = lapEnd(a);
    charts.setCursor(spotA.d, b && spotB ? (spotB.d / lapEnd(b)) * endA : undefined);
    if (!sliding) slider.value = String(Math.round((time / duration) * 1000));
    timeText.textContent = `${formatTime(time)} / ${formatTime(duration)}`;
    playButton.textContent = playing ? `❚❚  ${TEXT[lang].pause}` : `▶  ${TEXT[lang].play}`;

    // The readings at lap A's point, for both laps.
    const i = nearestIndex(a)(spotA.d);
    const j = b ? nearestIndex(b)((spotA.d / endA) * lapEnd(b)) : 0;
    const cells: (Node | string)[] = [
      el('span', { className: 'head name' }, ''),
      el('span', { className: 'head', style: `color:${LAP_A_COLOR};text-align:right` }, 'A'),
      el(
        'span',
        { className: 'head', style: `color:${LAP_B_COLOR};text-align:right` },
        b ? 'B' : '',
      ),
    ];
    for (const id of on) {
      const c = channel(id);
      cells.push(
        el('span', { className: 'name' }, c.label[lang]),
        el('strong', {}, c.text(a, i)),
        el('strong', {}, b ? c.text(b, j) : ''),
      );
    }
    const rows: Node[] = [el('div', { className: 'grid' }, ...cells)];
    if (b && spotB) {
      const gap = gapAt(a, b, spotA.d);
      // How far apart the cars are along the track, in metres when the laps know their length.
      const metres = a.raw.Metres ?? 0;
      const apart =
        metres > 0
          ? (spotB.d / lapEnd(b) - spotA.d / endA) * metres
          : Math.hypot(spotB.x - spotA.x, spotB.z - spotA.z) *
            Math.sign(spotB.d / lapEnd(b) - spotA.d / endA);
      rows.push(
        el(
          'div',
          { className: 'foot' },
          el('span', {}, TEXT[lang].delta),
          el(
            'strong',
            { style: `color:${gap > 0 ? '#ff5a5a' : '#3ddc84'}` },
            `${gap >= 0 ? '+' : '−'}${Math.abs(gap).toFixed(2)} s`,
          ),
        ),
        el(
          'div',
          { className: 'foot', style: 'border-top:0;margin-top:0;padding-top:0' },
          el('span', {}, apart >= 0 ? TEXT[lang].ahead : TEXT[lang].behind),
          el('strong', {}, `${Math.abs(apart).toFixed(0)} m`),
        ),
      );
    }
    rows.push(el('div', { className: 'note' }, TEXT[lang].atPoint));
    values.replaceChildren(...rows);
  }

  function frame(now: number) {
    const dt = last ? Math.min(0.1, (now - last) / 1000) : 0;
    last = now;
    if (playing && lapA) {
      time += dt * speed;
      // In a loop until the player pauses.
      if (time > lapDuration(lapA)) time = 0;
      update();
    }
    requestAnimationFrame(frame);
  }
  requestAnimationFrame(frame);

  function setPlaying(value: boolean) {
    playing = value;
    update();
  }

  playButton.addEventListener('click', () => setPlaying(!playing));
  speedSelect.addEventListener('change', () => {
    speed = Number(speedSelect.value) || 1;
    keep();
  });
  slider.addEventListener('pointerdown', () => (sliding = true));
  window.addEventListener('pointerup', () => (sliding = false));
  slider.addEventListener('input', () => {
    if (!lapA) return;
    playing = false;
    time = (Number(slider.value) / 1000) * lapDuration(lapA);
    update();
  });
  window.addEventListener('resize', renderBar);

  window.addEventListener('keydown', (e) => {
    if (e.target instanceof HTMLSelectElement) return;
    const n = Number(e.key);
    const c = CHANNELS[n - 1];
    if (c) toggle(c.id);
    else if (e.key === ' ') {
      e.preventDefault();
      setPlaying(!playing);
    } else if (e.key === 's' || e.key === 'S') toggleSplit();
    else if (e.key === 'g' || e.key === 'G') toggleCharts();
    else if ((e.key === 'ArrowLeft' || e.key === 'ArrowRight') && e.target !== slider && lapA) {
      playing = false;
      time += e.key === 'ArrowLeft' ? -0.5 : 0.5;
      update();
    }
  });

  function receive(data: unknown) {
    const parsed = inbound.safeParse(data);
    if (!parsed.success) return;
    const message = parsed.data;
    if (message.type === 'list') {
      lang = message.lang;
      canSend = message.canSend;
      const shown = metas.find((m) => m.file === fileA);
      metas = [...message.laps].sort((x, y) => y.recordedAt.localeCompare(x.recordedAt));
      // Lap A was deleted: the next one on its track (not when the app named a lap to open).
      if (shown && !metas.some((m) => m.file === fileA)) fileA = nextAfter(shown, metas);
      renderBar();
      renderLaps();
    } else if (message.type === 'select') {
      // Kept even before the list arrives: renderLaps keeps A when the list has it.
      fileA = message.file;
      fileB = '';
      if (metas.length > 0) renderLaps();
    } else {
      try {
        cache.set(message.file, toLap(message.data));
      } catch {
        // A broken file is simply not shown.
        return;
      }
      show();
    }
  }

  renderBar();
  update();
  if (host) {
    host.addEventListener('message', (e) => receive(e.data));
    host.postMessage({ type: 'ready' });
  } else {
    void loadFromUrl(receive);
  }
}

/** Outside the app: `?a=<url>&b=<url>` loads lap files (development and, later, the site). */
async function loadFromUrl(receive: (data: unknown) => void) {
  const params = new URLSearchParams(location.search);
  const urls = [params.get('a'), params.get('b')].filter((u): u is string => !!u);
  const laps: LapMeta[] = [];
  const files: { file: string; data: unknown }[] = [];
  for (const url of urls) {
    const data: unknown = await (await fetch(url)).json();
    const lap = toLap(data).raw;
    const xs = lap.Samples[0] ?? [];
    laps.push({
      file: url,
      recordedAt: lap.RecordedAt,
      carOrdinal: lap.CarOrdinal,
      carName: '',
      carClass: lap.CarClass,
      isLap: lap.IsLap,
      time: lap.Time,
      distance: lap.Distance,
      startX: xs[lap.Channels.indexOf('x')] ?? 0,
      startZ: xs[lap.Channels.indexOf('z')] ?? 0,
      metres: lap.Metres ?? 0,
      favorite: false,
      sent: '',
    });
    files.push({ file: url, data });
  }
  receive({
    type: 'list',
    lang: navigator.language.toLowerCase().startsWith('pt') ? 'pt-br' : 'en',
    laps,
  });
  for (const f of files) receive({ type: 'lap', ...f });
}

start();
