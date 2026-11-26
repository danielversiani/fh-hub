import { CHANNELS, channel, type ChannelId } from './channels';
import {
  className,
  formatTime,
  lapMetaSchema,
  sameRoute,
  toLap,
  valueAt,
  type Lap,
  type LapMeta,
} from './lap';
import { LAP_A_COLOR, LAP_B_COLOR, mountTelemetry3D } from './view';
import { z } from 'zod';

/**
 * The "Análise 3D" window of the Windows app (ADR-0025). The app hosts this page in WebView2 and
 * talks to it by messages: it sends the list of recorded laps and, on request, a lap's file.
 * Nothing leaves the player's PC. Opened in a normal browser, `?a=<url>&b=<url>` loads two lap files.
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
    best: 'melhor',
    empty:
      'Nenhuma volta gravada ainda. Termine uma volta (ou uma corrida de ponto a ponto) com o app aberto.',
    delta: 'Diferença no ponto',
    hint: 'Arraste para mover · botão direito para girar · roda para aproximar · teclas 1 a 7 trocam o gráfico',
  },
  en: {
    lapA: 'Lap A',
    lapB: 'Lap B',
    none: 'none',
    lap: 'Lap',
    run: 'Run',
    car: 'Car',
    best: 'best',
    empty: 'No laps recorded yet. Finish a lap (or a point-to-point race) with the app open.',
    delta: 'Gap at this point',
    hint: 'Drag to move · right button to rotate · wheel to zoom · keys 1 to 7 switch the graph',
  },
} as const;

const inbound = z.discriminatedUnion('type', [
  z.object({
    type: z.literal('list'),
    lang: z.enum(['pt-br', 'en']),
    laps: z.array(lapMetaSchema),
  }),
  z.object({ type: z.literal('lap'), file: z.string(), data: z.unknown() }),
]);

const STYLE = `
  :root { color-scheme: dark; --accent: #caff02; --bg: #121417; --panel: rgba(20,22,25,.92); --line: #2c3035; --muted: #9aa1a9; }
  * { box-sizing: border-box; }
  html, body { margin: 0; height: 100%; background: var(--bg); color: #e8eaec; font: 14px "Segoe UI", system-ui, sans-serif; overflow: hidden; }
  canvas { position: fixed; inset: 0; width: 100%; height: 100%; display: block; }
  .bar { position: fixed; left: 50%; top: 12px; transform: translateX(-50%); display: grid; grid-template-columns: repeat(7, auto); gap: 8px;
         padding: 10px; background: var(--panel); border: 1px solid var(--line); border-radius: 10px; }
  .tab { position: relative; white-space: nowrap; padding: 9px 18px; border-radius: 8px; border: 1px solid var(--line); background: #1b1e22; color: #e8eaec;
         font: 600 14px "Segoe UI", sans-serif; cursor: pointer; }
  .tab small { position: absolute; top: 3px; right: 6px; font-size: 10px; color: var(--muted); }
  .tab.on { border-color: var(--accent); box-shadow: 0 0 0 1px var(--accent) inset; }
  .legend { position: fixed; left: 50%; top: 74px; transform: translateX(-50%); color: var(--muted); font-size: 12px; }
  .laps { position: fixed; left: 12px; bottom: 12px; padding: 10px 12px; background: var(--panel); border: 1px solid var(--line); border-radius: 10px;
          display: grid; grid-template-columns: auto 1fr; gap: 6px 10px; align-items: center; max-width: min(560px, calc(100vw - 24px)); }
  .laps label { font-weight: 600; }
  .laps select { background: #1b1e22; color: #e8eaec; border: 1px solid var(--line); border-radius: 6px; padding: 4px 6px; font: inherit; max-width: 100%; }
  .readout { position: fixed; right: 12px; bottom: 12px; padding: 10px 12px; background: var(--panel); border: 1px solid var(--line); border-radius: 10px;
             min-width: 240px; }
  .readout input { width: 100%; accent-color: var(--accent); }
  .readout .row { display: flex; justify-content: space-between; gap: 12px; }
  .hint { position: fixed; left: 50%; top: 96px; transform: translateX(-50%); color: var(--muted); font-size: 11px; opacity: .8; white-space: nowrap; }
  .empty { position: fixed; inset: 0; display: grid; place-items: center; color: var(--muted); padding: 24px; text-align: center; }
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

function start() {
  const style = el('style');
  style.textContent = STYLE;
  document.head.append(style);
  const canvas = el('canvas');
  document.body.append(canvas);
  const view = mountTelemetry3D(canvas);

  const host = window.chrome?.webview;
  let lang: Lang = navigator.language.toLowerCase().startsWith('pt') ? 'pt-br' : 'en';
  let metas: LapMeta[] = [];
  const cache = new Map<string, Lap>();
  let current: ChannelId = 'pedals';
  let fileA = '';
  let fileB = '';
  let announced = false;

  const bar = el('div', { className: 'bar' });
  const legend = el('div', { className: 'legend' });
  const hint = el('div', { className: 'hint' });
  const selectA = el('select');
  const selectB = el('select');
  const laps = el('div', { className: 'laps' });
  const slider = el('input', { type: 'range', min: '0', max: '1000', value: '0' });
  const values = el('div');
  const readout = el('div', { className: 'readout' }, slider, values);
  const empty = el('div', { className: 'empty' });
  document.body.append(bar, legend, hint, laps, readout);

  function renderTabs() {
    bar.replaceChildren(
      ...CHANNELS.map((c, i) => {
        const b = el(
          'button',
          { className: 'tab' + (c.id === current ? ' on' : ''), type: 'button' },
          c.label[lang],
          el('small', {}, String(i + 1)),
        );
        b.addEventListener('click', () => choose(c.id));
        return b;
      }),
    );
    legend.textContent = channel(current).legend[lang];
    hint.textContent = TEXT[lang].hint;
  }

  function choose(id: ChannelId) {
    current = id;
    view.setChannel(id);
    renderTabs();
    updateReadout();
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
    const star = best ? ` ★ ${TEXT[lang].best}` : '';
    return `${when} · ${TEXT[lang].car} ${m.carOrdinal} ${className(m.carClass)} · ${kind} ${formatTime(m.time)}${star}`;
  }

  function isBest(m: LapMeta): boolean {
    return !metas.some((o) => o !== m && sameRoute(o, m) && o.time < m.time);
  }

  function renderLaps() {
    if (metas.length === 0) {
      empty.textContent = TEXT[lang].empty;
      document.body.append(empty);
      laps.style.display = readout.style.display = 'none';
      return;
    }
    empty.remove();
    laps.style.display = readout.style.display = '';
    const option = (m: LapMeta) => el('option', { value: m.file }, describe(m, isBest(m)));
    selectA.replaceChildren(...metas.map(option));
    selectB.replaceChildren(el('option', { value: '' }, TEXT[lang].none), ...metas.map(option));
    // A: the newest lap. B: the best other lap of the same car and route.
    fileA ||= metas[0]!.file;
    if (!fileB) {
      const a = metas.find((m) => m.file === fileA)!;
      const rivals = metas
        .filter((m) => m.file !== fileA && sameRoute(m, a))
        .sort((x, y) => x.time - y.time);
      fileB = rivals[0]?.file ?? '';
    }
    selectA.value = fileA;
    selectB.value = fileB;
    laps.replaceChildren(
      el('label', { style: `color:${LAP_A_COLOR}` }, TEXT[lang].lapA),
      selectA,
      el('label', { style: `color:${LAP_B_COLOR}` }, TEXT[lang].lapB),
      selectB,
    );
    request();
  }

  selectA.addEventListener('change', () => {
    fileA = selectA.value;
    request();
  });
  selectB.addEventListener('change', () => {
    fileB = selectB.value;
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
    view.setLaps(a, b);
    view.setChannel(current);
    updateReadout();
    if (!announced) {
      announced = true;
      requestAnimationFrame(() => host?.postMessage({ type: 'shown' }));
    }
  }

  function updateReadout() {
    const a = cache.get(fileA);
    if (!a) return;
    const b = fileB ? cache.get(fileB) : undefined;
    const share = Number(slider.value) / 1000;
    view.setCursor(share);
    const totalA = a.col('d')[a.length - 1] ?? 0;
    const d = share * totalA;
    const def = channel(current);
    const i = nearestRow(a, d);
    const scale = { maxSpeed: 400 };
    const rows: (Node | string)[] = [
      row(TEXT[lang].lapA, readingText(def.id, a, i, scale), LAP_A_COLOR),
    ];
    if (b) {
      const totalB = b.col('d')[b.length - 1] ?? 0;
      const j = nearestRow(b, share * totalB);
      rows.push(row(TEXT[lang].lapB, readingText(def.id, b, j, scale), LAP_B_COLOR));
      const gap = valueAt(a, 't', d) - valueAt(b, 't', share * totalB);
      rows.push(
        row(
          TEXT[lang].delta,
          `${gap >= 0 ? '+' : '−'}${Math.abs(gap).toFixed(2)} s`,
          gap > 0 ? '#ff5a5a' : '#3ddc84',
        ),
      );
    }
    values.replaceChildren(...rows);
  }

  slider.addEventListener('input', updateReadout);

  window.addEventListener('keydown', (e) => {
    const n = Number(e.key);
    const c = CHANNELS[n - 1];
    if (c) choose(c.id);
  });

  function receive(data: unknown) {
    const parsed = inbound.safeParse(data);
    if (!parsed.success) return;
    const message = parsed.data;
    if (message.type === 'list') {
      lang = message.lang;
      metas = [...message.laps].sort((x, y) => y.recordedAt.localeCompare(x.recordedAt));
      renderTabs();
      renderLaps();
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

  renderTabs();
  if (host) {
    host.addEventListener('message', (e) => receive(e.data));
    host.postMessage({ type: 'ready' });
  } else {
    void loadFromUrl(receive);
  }
}

function row(name: string, value: string, color: string): HTMLElement {
  return el(
    'div',
    { className: 'row' },
    el('span', { style: `color:${color}` }, name),
    el('strong', {}, value),
  );
}

function nearestRow(lap: Lap, d: number): number {
  const ds = lap.col('d');
  let best = 0;
  for (let i = 1; i < lap.length; i++) if (Math.abs(ds[i]! - d) < Math.abs(ds[best]! - d)) best = i;
  return best;
}

/** The value under the cursor, in the units of the channel. */
function readingText(id: ChannelId, lap: Lap, i: number, scale: { maxSpeed: number }): string {
  const c = (name: string) => lap.col(name)[i] ?? 0;
  switch (id) {
    case 'pedals':
      return `${Math.round(c('throttle') * 100)}% / ${Math.round(c('brake') * 100)}%`;
    case 'balance':
      return c('balance').toFixed(2);
    case 'rpm':
      return `${Math.round(c('rpm'))} rpm · ${c('gear') === 0 ? 'R' : c('gear')}`;
    case 'yaw':
      return `${((c('yawRate') * 180) / Math.PI).toFixed(0)}°/s`;
    case 'tyresF':
      return c('slipF').toFixed(2);
    case 'tyresR':
      return c('slipR').toFixed(2);
    default:
      return `${Math.round(Math.min(c('speed'), scale.maxSpeed))} km/h`;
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
      carClass: lap.CarClass,
      isLap: lap.IsLap,
      time: lap.Time,
      distance: lap.Distance,
      startX: xs[lap.Channels.indexOf('x')] ?? 0,
      startZ: xs[lap.Channels.indexOf('z')] ?? 0,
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
