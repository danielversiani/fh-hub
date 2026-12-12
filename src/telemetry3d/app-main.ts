import { CHANNELS, CHANNEL_IDS, LIMITS, channel, css, limitOf, type ChannelId } from './channels';
import { CHANNELS_2D, GROUPS_2D } from './channels2d';
import { findHits, type Hit } from './hits';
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
  type Lap,
  type LapMeta,
  type Track,
} from './lap';
import { mountStrip } from './strip';
import { HIT_COLOR, LAP_A_COLOR, LAP_B_COLOR, mountTelemetry3D, nearestIndex } from './view';
import { z } from 'zod';

/**
 * The "Análise 3D" of the Windows app (ADR-0025), inside its main window since 2026-12-03 (LABS). The
 * app hosts this page in WebView2 and talks to it by messages: it sends the list of recorded laps,
 * the app's look and the player's choices of last time, and, on request, a lap's file. Nothing leaves
 * the player's PC. Opened in a normal browser, `?a=<url>&b=<url>` loads two lap files.
 *
 * The owner's asks of 2026-11-28: a car for each lap moving on the track, a long timeline with a
 * play mode that loops until paused, several channels at once, 2D charts under the 3D view, and
 * the two laps side by side with one camera. Of 2026-11-30: send a lap from here. Of 2026-12-03:
 * the lap picker in a box that shows on top and goes away once a lap is picked, names in normal
 * case, the circuit named by its shape ("custom" for EventLab), the 2D telemetry playing live with
 * the 3D as a recent slice with many Data Out readings, a slip channel with a limit the player sets,
 * and the 3D and 2D parts resizable. Of 2026-12-04: a limit on every channel that has one (balance and
 * tyres too), and the wall hits as orange marks on the map and the timeline.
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
    custom: 'custom',
    customHelp: 'Nenhuma rota do jogo tem este formato: uma rota do EventLab.',
    rename: 'Dar nome à pista',
    best: 'melhor',
    empty:
      'Nenhuma volta gravada ainda. Termine uma volta (ou uma corrida de ponto a ponto) com o app aberto.',
    delta: 'Diferença no ponto',
    ahead: 'B à frente',
    behind: 'B atrás',
    side: 'Lado a lado',
    charts: 'Telemetria 2D',
    channels2d: 'Canais 2D',
    window: 'Recorte',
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
    exportLap: 'Exportar para outro jogador',
    importLap: 'Importar volta de outro jogador…',
    by: 'de',
    imported: 'importada',
    limitHelp: {
      slip: 'O deslize só aparece onde os pneus passam deste uso da aderência (1,00 = o limite do pneu). No Forza as rodas escorregam um pouco o tempo todo: suba para ver só os escorregões grandes.',
      balance:
        'O equilíbrio só aparece onde o carro sai de frente ou de traseira mais que isto (0 = tudo). Suba para ver só as saídas fortes.',
      tyresF:
        'Os pneus dianteiros só aparecem onde usam mais que isto da aderência (1,00 = o limite do pneu; 0 = tudo). Suba para ver só onde chegam perto do limite.',
      tyresR:
        'Os pneus traseiros só aparecem onde usam mais que isto da aderência (1,00 = o limite do pneu; 0 = tudo). Suba para ver só onde chegam perto do limite.',
    },
    hits: 'Batidas',
    hitsHelp:
      'Ícone laranja onde o carro bateu: uma perda brusca de velocidade, bem mais forte que qualquer freada. No mapa e na linha do tempo, o ícone cheio é da volta A (a das cortinas) e só o contorno é da volta B (a tracejada); lado a lado, cada volta tem o seu, cheio. Clique numa marca da linha do tempo para ir ao momento.',
    hit: 'Batida',
    hitCount: 'batidas',
    solid: 'cheio',
    outline: 'contorno',
    resize: 'Arraste para mudar o tamanho da vista 3D e da telemetria 2D',
    hint: 'Arraste para mover · botão direito para girar · roda para aproximar · 1 a 8 ligam e desligam canais · espaço: tocar/pausar · S: lado a lado · G: telemetria 2D · H: batidas',
  },
  en: {
    lapA: 'Lap A',
    lapB: 'Lap B',
    none: 'none',
    lap: 'Lap',
    run: 'Run',
    car: 'Car',
    circuit: 'Circuit',
    sprint: 'Sprint',
    custom: 'custom',
    customHelp: 'No route of the game has this shape: an EventLab route.',
    rename: 'Name the track',
    best: 'best',
    empty: 'No laps recorded yet. Finish a lap (or a sprint) with the app open.',
    delta: 'Gap at this point',
    ahead: 'B ahead',
    behind: 'B behind',
    side: 'Side by side',
    charts: '2D telemetry',
    channels2d: '2D channels',
    window: 'Time window',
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
    exportLap: 'Export for another player',
    importLap: "Import another player's lap…",
    by: 'by',
    imported: 'imported',
    limitHelp: {
      slip: "Slip only shows where the tyres pass this much of their grip (1.00 = the tyre's limit). In Forza the wheels slip a little all the time: raise it to see only the big slides.",
      balance:
        'Balance only shows where the car understeers or oversteers more than this (0 = everything). Raise it to see only the big ones.',
      tyresF:
        "The front tyres only show where they use more than this of their grip (1.00 = the tyre's limit; 0 = everything). Raise it to see only where they get near the limit.",
      tyresR:
        "The rear tyres only show where they use more than this of their grip (1.00 = the tyre's limit; 0 = everything). Raise it to see only where they get near the limit.",
    },
    hits: 'Hits',
    hitsHelp:
      "An orange icon where the car hit something: a sudden loss of speed, far harder than any braking. On the map and the timeline, the solid icon is lap A's (the curtains) and the outline is lap B's (the dashed lap); side by side, each lap has its own, solid. Click a mark on the timeline to go to that moment.",
    hit: 'Hit',
    hitCount: 'hits',
    solid: 'solid',
    outline: 'outline',
    resize: 'Drag to change the size of the 3D view and the 2D telemetry',
    hint: 'Drag to move · right button to rotate · wheel to zoom · 1 to 8 turn channels on and off · space: play/pause · S: side by side · G: 2D telemetry · H: hits',
  },
} as const;

const inbound = z.discriminatedUnion('type', [
  z.object({
    type: z.literal('list'),
    lang: z.enum(['pt-br', 'en']),
    /** Only the collaborators' app sends laps. */
    canSend: z.boolean().default(false),
    /** The app names tracks (not a page opened in a browser). */
    canRename: z.boolean().default(false),
    laps: z.array(lapMetaSchema),
  }),
  z.object({ type: z.literal('lap'), file: z.string(), data: z.unknown() }),
  // The app's lap list asks for one lap as A (its "Open" button); a lap just imported comes as B.
  z.object({ type: z.literal('select'), file: z.string(), slot: z.enum(['a', 'b']).default('a') }),
  // The app's look (Settings › Appearance).
  z.object({
    type: z.literal('look'),
    accent: z.string(),
    accent2: z.string().default(''),
    onAccent: z.string(),
    bg: z.string().default('#0d0f10'),
    glass: z.boolean(),
    glow: z.boolean(),
    soft: z.boolean(),
    shadows: z.boolean(),
  }),
  // The player's choices of last time, kept by the app (this page has no storage of its own).
  z.object({ type: z.literal('prefs'), text: z.string() }),
]);

/** What the player chose last time. Every field has a default, so older choices still read. */
const prefsSchema = z.object({
  channels: z.array(z.enum(CHANNEL_IDS)).catch(['pedals']),
  split: z.boolean().catch(false),
  charts: z.boolean().catch(true),
  speed: z.number().positive().max(8).catch(1),
  channels2d: z.array(z.string()).catch(['throttle', 'brake', 'steer', 'speed']),
  window: z.number().min(2).max(60).catch(10),
  /** Height of the 2D part, in CSS pixels. */
  bottom: z.number().min(80).max(2000).catch(240),
  /** Per channel with a limit (see LIMITS), the player's; channels.ts keeps each inside its range. */
  limits: z.record(z.string(), z.number()).catch({}),
  /** The wall hits on the map and the timeline. */
  hits: z.boolean().catch(true),
  /** Before 2026-12-04 only slip had a limit: read into `limits.slip`. */
  slipLimit: z.number().optional().catch(undefined),
});
type Prefs = z.infer<typeof prefsSchema>;

const WINDOWS = [5, 10, 20] as const;
/** The smallest the 3D view and the 2D part get, in CSS pixels. */
const MIN_3D = 160;
const MIN_2D = 100;

const STYLE = `
  :root { color-scheme: dark; --accent: #caff02; --accent2: #caff02; --on-accent: #0d0f10; --bg: #0d0f10; --panel: rgba(22,25,27,.97);
          --line: #2a2f33; --muted: #9aa1a9; --radius: 2px; --shadow: 4px 4px 0 rgba(0,0,0,.55); --bottom: 240px; }
  * { box-sizing: border-box; }
  html, body { margin: 0; height: 100%; background: var(--bg); color: #e8eaec; font: 14px "Segoe UI", system-ui, sans-serif; overflow: hidden; }
  button, select, input { font: inherit; }
  .app { position: relative; display: grid; grid-template-rows: auto minmax(0, 1fr) auto 0 var(--bottom); height: 100%; }
  .app.flat { grid-template-rows: auto minmax(0, 1fr) auto; }
  .app.flat .handle, .app.flat .bottom { display: none; }
  .top { display: flex; flex-direction: column; gap: 6px; padding: 8px 12px; background: #121517; border-bottom: 1px solid var(--line); }
  .row { display: flex; flex-wrap: wrap; align-items: center; gap: 6px 12px; min-width: 0; }
  .row .spacer { flex: 1; }
  .row .views { display: flex; gap: 4px; }
  .ico { width: 16px; height: 16px; flex: none; display: block; }
  .slot { display: flex; align-items: center; gap: 2px; min-width: 0; }
  .pick { display: inline-flex; align-items: center; gap: 8px; height: 34px; max-width: 420px; padding: 0 10px; border: 1px solid var(--line); border-radius: var(--radius);
          background: #1a1e21; color: #e8eaec; cursor: pointer; min-width: 0; }
  .pick:hover { border-color: var(--muted); }
  .pick b { font: 600 13px "Bahnschrift SemiBold", "Segoe UI", sans-serif; letter-spacing: .02em; white-space: nowrap; }
  .pick span { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; color: #c9ced2; font-size: 13px; }
  .pick i { font-style: normal; color: var(--muted); font-size: 11px; }
  .act { display: inline-flex; align-items: center; justify-content: center; gap: 7px; height: 31px; min-width: 31px; padding: 0 7px; border-radius: var(--radius); border: 1px solid transparent;
         background: transparent; color: var(--muted); font: 600 13px "Bahnschrift SemiBold", "Segoe UI", sans-serif; cursor: pointer; }
  .act svg { width: 16px; height: 16px; display: block; }
  .act:hover { background: #22272a; color: #f2f4f5; }
  .act.star.on { color: var(--accent); }
  .act.remove:hover { color: #f87171; }
  .act.send { padding: 0 12px; background: #1e2225; border-color: var(--line); color: #f2f4f5; }
  .act.send:hover { background: #272c30; border-color: var(--muted); }
  .sent { padding: 0 8px; color: var(--accent); font: 600 13px "Bahnschrift SemiBold", "Segoe UI", sans-serif; }
  .sent.wait { color: var(--muted); }
  .app.none .stage > :not(.empty), .app.none .timeline, .app.none .bottom, .app.none .handle { display: none; }
  .bar { display: flex; flex-wrap: wrap; gap: 4px; align-items: center; }
  .stage { position: relative; min-height: 0; overflow: hidden; }
  .stage > canvas { position: absolute; inset: 0; width: 100%; height: 100%; display: block; }
  .tab { position: relative; white-space: nowrap; padding: 6px 18px 6px 24px; border-radius: var(--radius); border: 1px solid transparent; background: transparent; color: #c9ced2;
         font: 600 13px "Bahnschrift SemiBold", "Segoe UI", sans-serif; letter-spacing: .02em; cursor: pointer; }
  .tab:hover { background: #22272a; }
  .tab .dots { position: absolute; left: 9px; top: 50%; transform: translateY(-50%); display: flex; flex-direction: column; gap: 2px; }
  .tab .dots i { display: block; width: 8px; height: 4px; border-radius: 1px; opacity: .3; }
  .tab.on { color: #f2f4f5; background: color-mix(in srgb, var(--accent) 14%, #16191b); border-color: color-mix(in srgb, var(--accent) 45%, #16191b); }
  .tab.on .dots i { opacity: 1; }
  .tab small { position: absolute; top: 1px; right: 5px; font: 9px "Segoe UI", sans-serif; color: var(--muted); }
  .tab.view { display: inline-flex; align-items: center; gap: 6px; padding-left: 14px; border-color: var(--line); }
  .tab.view.on { background: var(--accent); background: linear-gradient(90deg, var(--accent), var(--accent2)); color: var(--on-accent); border-color: var(--accent); }
  .tab.view.on small { color: inherit; opacity: .6; }
  .tab[disabled] { opacity: .35; cursor: default; }
  .limit { display: inline-flex; align-items: center; gap: 6px; padding: 0 8px; height: 31px; border: 1px solid var(--line); border-radius: var(--radius); color: var(--muted); font-size: 12px; }
  .limit input { width: 110px; accent-color: var(--accent); }
  .limit b { color: #e8eaec; font-variant-numeric: tabular-nums; min-width: 32px; }
  .info { display: inline-grid; place-items: center; width: 16px; height: 16px; border: 1px solid #3a4045; border-radius: 50%; font: 600 10px "Segoe UI", sans-serif; color: var(--muted); cursor: help; }
  .info:hover { border-color: var(--accent); color: var(--accent); }
  .legend { position: absolute; left: 50%; top: 10px; transform: translateX(-50%); color: var(--muted); font-size: 12px; text-align: center; line-height: 1.6; pointer-events: none;
            text-shadow: 0 1px 2px #000; max-width: calc(100% - 24px); }
  .legend span { white-space: nowrap; margin: 0 8px; }
  .hint { position: absolute; left: 50%; bottom: 8px; transform: translateX(-50%); color: var(--muted); font-size: 11px; opacity: .7; white-space: nowrap; pointer-events: none; }
  .tag { position: absolute; top: 10px; font: 600 13px "Bahnschrift SemiBold", "Segoe UI", sans-serif; letter-spacing: .03em; padding: 4px 8px;
         background: var(--panel); border: 1px solid var(--line); border-radius: var(--radius); pointer-events: none; }
  select { background: #1e2225; color: #e8eaec; border: 1px solid var(--line); border-radius: var(--radius); padding: 5px 8px; max-width: 100%; }
  .readout { padding: 10px 14px; background: var(--panel); border: 1px solid var(--line); border-radius: var(--radius); font-size: 13px; }
  .readout.float { position: absolute; right: 12px; bottom: 30px; min-width: 280px; box-shadow: var(--shadow); }
  .readout .grid { display: grid; grid-template-columns: auto auto auto; gap: 3px 14px; align-items: baseline; }
  .readout .head { font: 600 12px "Bahnschrift SemiBold", "Segoe UI", sans-serif; letter-spacing: .06em; }
  .readout .name { color: var(--muted); }
  .readout strong { font-variant-numeric: tabular-nums; text-align: right; white-space: nowrap; }
  .readout .foot { margin-top: 8px; padding-top: 6px; border-top: 1px solid var(--line); display: flex; justify-content: space-between; gap: 12px; }
  .readout .note { color: var(--muted); font-size: 11px; margin-top: 4px; }
  .timeline { display: flex; align-items: center; gap: 12px; padding: 8px 12px; background: #121517; border-top: 1px solid var(--line); }
  .timeline .play { min-width: 96px; padding: 7px 12px; border: 0; border-radius: var(--radius); background: var(--accent); background: linear-gradient(90deg, var(--accent), var(--accent2));
                    color: var(--on-accent); font: 600 14px "Bahnschrift SemiBold", "Segoe UI", sans-serif; cursor: pointer; box-shadow: var(--shadow); }
  .app.glow .timeline .play.on { box-shadow: var(--shadow), 0 0 14px color-mix(in srgb, var(--accent) 55%, transparent); }
  .timeline .time { font: 600 15px "Bahnschrift SemiBold", "Segoe UI", sans-serif; font-variant-numeric: tabular-nums; white-space: nowrap; min-width: 150px; }
  .timeline input[type=range] { flex: 1; min-width: 120px; accent-color: var(--accent); height: 26px; cursor: pointer; }
  .timeline .rail { position: relative; flex: 1; min-width: 120px; display: flex; align-items: center; }
  .timeline .rail input[type=range] { width: 100%; }
  .marks { position: absolute; left: 8px; right: 8px; top: -7px; height: 0; pointer-events: none; }
  .mark { position: absolute; top: 0; width: 14px; height: 14px; margin-left: -7px; padding: 0; border: 0; background: none; cursor: pointer; pointer-events: auto; }
  .mark svg { display: block; width: 100%; height: 100%; }
  .mark:hover svg { transform: scale(1.3); }
  .readout .hit { margin-top: 6px; color: ${HIT_COLOR}; font-weight: 600; }
  .tab.hits .dots i { height: 8px; border-radius: 50%; }
  .legend svg.key { display: inline-block; width: 12px; height: 12px; vertical-align: -1px; margin: 0 4px 0 2px; }
  .handle { position: relative; z-index: 2; height: 0; }
  .handle::before { content: ""; position: absolute; left: 0; right: 0; top: -4px; height: 9px; cursor: row-resize; }
  .handle::after { content: ""; position: absolute; left: 50%; top: -2px; width: 44px; height: 4px; margin-left: -22px; border-radius: 2px; background: #3a4045; pointer-events: none; }
  .handle:hover::after, .handle.drag::after { background: var(--accent); }
  .bottom { display: grid; grid-template-columns: minmax(0, 1fr) minmax(230px, 26%); min-height: 0; border-top: 1px solid var(--line); }
  .strip { position: relative; min-width: 0; }
  .strip canvas { position: absolute; inset: 0; width: 100%; height: 100%; display: block; cursor: crosshair; }
  .bottom .readout { border-width: 0 0 0 1px; border-radius: 0; overflow: auto; }
  .empty { position: absolute; inset: 0; display: grid; place-items: center; color: var(--muted); padding: 24px; text-align: center; }
  .pop { position: absolute; z-index: 10; max-height: min(70vh, 560px); overflow: auto; padding: 8px; background: var(--panel); border: 1px solid #3a4045;
         border-radius: calc(var(--radius) + 4px); box-shadow: var(--shadow); min-width: 320px; }
  .app.glass .pop, .app.glass .readout.float, .app.glass .tag { background: rgba(22,25,27,.72); backdrop-filter: blur(14px) saturate(1.2); }
  .pop h4 { margin: 10px 8px 4px; font: 600 12px "Bahnschrift SemiBold", "Segoe UI", sans-serif; letter-spacing: .04em; color: var(--muted); }
  .pop .track { margin-bottom: 4px; }
  .pop .head { display: flex; align-items: center; gap: 8px; padding: 6px 8px; }
  .pop .head strong { font: 600 14px "Bahnschrift SemiBold", "Segoe UI", sans-serif; }
  .pop .head .km { color: var(--muted); font-size: 12px; }
  .pop .head .spacer { flex: 1; }
  .pill { padding: 1px 6px; border: 1px solid #5b4a8a; border-radius: 9px; color: #c4b5fd; font-size: 11px; cursor: help; }
  .pop .lap { display: flex; width: 100%; align-items: baseline; gap: 10px; padding: 6px 8px 6px 20px; border: 0; border-radius: var(--radius); background: transparent; color: #d7dbde;
              text-align: left; cursor: pointer; font-size: 13px; }
  .pop .lap:hover { background: #22272a; }
  .pop .lap.on { background: color-mix(in srgb, var(--accent) 16%, #16191b); color: #f2f4f5; }
  .pop .lap.import { align-items: center; padding-left: 8px; margin-bottom: 6px; color: #f2f4f5; border: 1px dashed var(--line); }
  .pop .lap .car { color: var(--muted); margin-left: auto; white-space: nowrap; }
  .pop .chips { display: flex; flex-wrap: wrap; gap: 4px; padding: 0 6px 4px; }
  .pop .chip { padding: 5px 10px; border: 1px solid var(--line); border-radius: var(--radius); background: transparent; color: #c9ced2; cursor: pointer; font-size: 13px; }
  .pop .chip:hover { border-color: var(--muted); }
  .pop .chip.on { background: color-mix(in srgb, var(--accent) 16%, #16191b); border-color: color-mix(in srgb, var(--accent) 50%, #16191b); color: #f2f4f5; }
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
  rename: 'M10.8 2.6l2.6 2.6-7.8 7.8H3v-2.6zM9.2 4.2l2.6 2.6',
  exportLap: 'M8 10V2.4M5.2 5.2L8 2.4l2.8 2.8M3 9.4v4.2h10V9.4',
  importLap: 'M8 2.4V10M5.2 7.2L8 10l2.8-2.8M3 9.4v4.2h10V9.4',
  down: 'M4 6l4 4 4-4',
} as const;

function icon(name: keyof typeof ICONS, filled = false): SVGSVGElement {
  const ns = 'http://www.w3.org/2000/svg';
  const svg = document.createElementNS(ns, 'svg');
  svg.setAttribute('viewBox', '0 0 16 16');
  svg.setAttribute('aria-hidden', 'true');
  svg.setAttribute('class', 'ico');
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

const host = window.chrome?.webview;

function readPrefs(text: string | null): Prefs {
  let p: Prefs;
  try {
    p = prefsSchema.parse(JSON.parse(text ?? '{}') ?? {});
  } catch {
    p = prefsSchema.parse({});
  }
  if (p.slipLimit !== undefined && p.limits['slip'] === undefined) p.limits['slip'] = p.slipLimit;
  delete p.slipLimit;
  return p;
}

/** A small burst, as on the map: solid for one lap, an outline for the other. */
function burst(solid: boolean): SVGSVGElement {
  const ns = 'http://www.w3.org/2000/svg';
  const svg = document.createElementNS(ns, 'svg');
  svg.setAttribute('viewBox', '0 0 24 24');
  svg.setAttribute('aria-hidden', 'true');
  const points: string[] = [];
  for (let k = 0; k < 18; k++) {
    const r = k % 2 === 0 ? 11 : 5.5;
    const a = (k / 18) * Math.PI * 2 - Math.PI / 2;
    points.push(`${(12 + Math.cos(a) * r).toFixed(2)},${(12 + Math.sin(a) * r).toFixed(2)}`);
  }
  const shape = document.createElementNS(ns, 'polygon');
  shape.setAttribute('points', points.join(' '));
  shape.setAttribute('fill', solid ? HIT_COLOR : '#121517');
  shape.setAttribute('stroke', solid ? '#0d0f10' : HIT_COLOR);
  shape.setAttribute('stroke-width', solid ? '1.2' : '1.8');
  shape.setAttribute('stroke-linejoin', 'round');
  svg.append(shape);
  return svg;
}

function loadPrefs(): Prefs {
  try {
    return readPrefs(localStorage.getItem('fp-3d'));
  } catch {
    return readPrefs(null);
  }
}

function savePrefs(p: Prefs) {
  // The app keeps them (its page has no storage); a browser keeps them itself.
  if (host) host.postMessage({ type: 'prefs', text: JSON.stringify(p) });
  else
    try {
      localStorage.setItem('fp-3d', JSON.stringify(p));
    } catch {
      // No storage: the choices last while the page is open.
    }
}

function start() {
  const style = el('style');
  style.textContent = STYLE;
  document.head.append(style);
  let prefs = loadPrefs();
  const top = el('div', { className: 'top' });
  const stage = el('div', { className: 'stage' });
  const canvas = el('canvas');
  const stripBox = el('div', { className: 'strip' });
  const stripCanvas = el('canvas');
  stripBox.append(stripCanvas);
  const bottom = el('div', { className: 'bottom' }, stripBox);
  const handle = el('div', {
    className: 'handle',
    role: 'separator',
    'aria-orientation': 'horizontal',
  });
  const timeline = el('div', { className: 'timeline' });
  const app = el('div', { className: 'app' }, top, stage, timeline, handle, bottom);
  stage.append(canvas);
  document.body.append(app);
  const view = mountTelemetry3D(canvas);

  // The app writes its own language in <html lang> (Windows, and so WebView2, may be in another);
  // the 'list' message confirms it.
  const pageLang = document.documentElement.lang || navigator.language;
  let lang: Lang = pageLang.toLowerCase().startsWith('pt') ? 'pt-br' : 'en';
  let metas: LapMeta[] = [];
  let canSend = false;
  let canRename = false;
  const cache = new Map<string, Lap>();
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
  let accent = '#caff02';
  let glow = true;
  /** The box open on top (a lap picker or the 2D channels), and what opened it. */
  let pop: { box: HTMLElement; owner: HTMLElement } | undefined;

  const pickA = el('button', { className: 'pick a', type: 'button', 'aria-haspopup': 'dialog' });
  const pickB = el('button', { className: 'pick b', type: 'button', 'aria-haspopup': 'dialog' });
  const slotA = el('div', { className: 'slot' });
  const slotB = el('div', { className: 'slot' });
  const bar = el('div', { className: 'row bar' });
  const legend = el('div', { className: 'legend' });
  const hint = el('div', { className: 'hint' });
  const tagA = el('div', { className: 'tag' });
  const tagB = el('div', { className: 'tag' });
  const values = el('div');
  const readout = el('div', { className: 'readout' }, values);
  const empty = el('div', { className: 'empty' });
  /** A limit slider per channel that has one, made the first time the channel is on. */
  const limitControls = new Map<
    ChannelId,
    { box: HTMLLabelElement; input: HTMLInputElement; value: HTMLElement; info: HTMLElement }
  >();
  const hitsTab = el('button', { className: 'tab hits', type: 'button' });
  /** The wall hits of the laps shown (see hits.ts). */
  let hitsA: Hit[] = [];
  let hitsB: Hit[] = [];
  const side = el('button', { className: 'tab view', type: 'button' });
  const flat = el('button', { className: 'tab view', type: 'button' });
  const more2d = el('button', { className: 'tab view', type: 'button', 'aria-haspopup': 'dialog' });
  // Above: the laps, and how the page is laid out. Below them: the channels of the 3D view.
  top.append(
    el(
      'div',
      { className: 'row' },
      slotA,
      slotB,
      el('div', { className: 'spacer' }),
      el('div', { className: 'views' }, side, flat, more2d),
    ),
    bar,
  );
  stage.append(legend, hint, tagA, tagB);
  side.addEventListener('click', () => toggleSplit());
  flat.addEventListener('click', () => toggleCharts());
  more2d.addEventListener('click', () => (pop?.owner === more2d ? closePop() : open2D()));
  pickA.addEventListener('click', () => (pop?.owner === pickA ? closePop() : openPicker('a')));
  pickB.addEventListener('click', () => (pop?.owner === pickB ? closePop() : openPicker('b')));
  hitsTab.addEventListener('click', () => toggleHits());

  function limitControl(id: ChannelId) {
    const made = limitControls.get(id);
    if (made) return made;
    const def = LIMITS[id]!;
    const input = el('input', {
      type: 'range',
      min: String(def.min),
      max: String(def.max),
      step: String(def.step),
      'aria-label': `${id} limit`,
    });
    const value = el('b');
    const info = el('span', { className: 'info' }, 'i');
    const box = el('label', { className: 'limit' });
    input.addEventListener('input', () => {
      prefs.limits[id] = Number(input.value);
      value.textContent = Number(input.value).toFixed(2);
      view.setLimits(prefs.limits);
    });
    input.addEventListener('change', keep);
    const control = { box, input, value, info };
    limitControls.set(id, control);
    return control;
  }

  const playButton = el('button', { type: 'button', className: 'play' });
  const speedSelect = el(
    'select',
    { id: 'speed' },
    ...[0.25, 0.5, 1, 2, 4].map((v) => el('option', { value: String(v) }, `${v}×`)),
  );
  const timeText = el('div', { className: 'time' });
  const slider = el('input', { type: 'range', min: '0', max: '1000', step: '1', value: '0' });
  // The wall hits over the timeline: a click goes to the moment.
  const marks = el('div', { className: 'marks' });
  const rail = el('div', { className: 'rail' }, slider, marks);
  timeline.append(playButton, speedSelect, timeText, rail);

  const strip = mountStrip(stripCanvas, (t) => {
    // A moment picked on the strips: lap A there.
    playing = false;
    time = t;
    update();
  });

  function keep() {
    savePrefs(prefs);
  }

  /** The choices of last time, on every part of the page. */
  function applyPrefs() {
    speedSelect.value = String(prefs.speed);
    fitBottom();
    view.setLimits(prefs.limits);
    view.setHits(prefs.hits);
    view.setChannels(prefs.channels);
    view.setSplit(prefs.split && !!lapB);
    renderBar();
    refreshStrip();
  }

  function renderBar() {
    const text = TEXT[lang];
    const tabs = CHANNELS.map((c, i) => {
      const b = el(
        'button',
        {
          className: 'tab' + (prefs.channels.includes(c.id) ? ' on' : ''),
          type: 'button',
          'aria-pressed': String(prefs.channels.includes(c.id)),
        },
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
    hitsTab.className = 'tab hits' + (prefs.hits ? ' on' : '');
    hitsTab.setAttribute('aria-pressed', String(prefs.hits));
    hitsTab.title = text.hitsHelp;
    hitsTab.replaceChildren(
      el('span', { className: 'dots' }, el('i', { style: `background:${HIT_COLOR}` })),
      text.hits,
      el('small', {}, 'H'),
    );
    // A limit beside the chips for each channel on that has one (slip, balance, tyres).
    const limits = prefs.channels
      .filter((id) => LIMITS[id])
      .map((id) => {
        const c = limitControl(id);
        const v = limitOf({ maxSpeed: 1, limits: prefs.limits }, id);
        c.input.value = String(v);
        c.value.textContent = v.toFixed(2);
        c.info.title = (text.limitHelp as Partial<Record<ChannelId, string>>)[id] ?? '';
        c.box.replaceChildren(`${channel(id).label[lang]} ≥`, c.input, c.value, c.info);
        return c.box;
      });
    bar.replaceChildren(...tabs, hitsTab, ...limits);
    renderMarks();
    side.className = 'tab view' + (prefs.split && lapB ? ' on' : '');
    side.replaceChildren(text.side, el('small', {}, 'S'));
    if (lapB) side.removeAttribute('disabled');
    else side.setAttribute('disabled', '');
    flat.className = 'tab view' + (prefs.charts ? ' on' : '');
    flat.replaceChildren(text.charts, el('small', {}, 'G'));
    more2d.replaceChildren(text.channels2d, ' ', icon('down'));
    more2d.style.display = prefs.charts ? '' : 'none';
    app.classList.toggle('flat', !prefs.charts);
    // The readout sits beside the 2D telemetry, or over the 3D view when it is off.
    readout.className = 'readout' + (prefs.charts ? '' : ' float');
    if (prefs.charts) bottom.append(readout);
    else stage.append(readout);
    // The hits and their key: which icon is which lap (owner, 2026-12-04: it must be in the page).
    const key = (solid: boolean) => {
      const svg = burst(solid);
      svg.setAttribute('class', 'key');
      return svg;
    };
    const overlaid = !!lapB && !prefs.split;
    const hitCount =
      prefs.hits && hitsA.length + hitsB.length > 0
        ? [
            el(
              'span',
              { style: `color:${HIT_COLOR}` },
              ...(!lapB
                ? [key(true), `${text.hitCount}: ${hitsA.length}`]
                : overlaid
                  ? [
                      key(true),
                      `${text.hitCount} A (${text.solid}): ${hitsA.length}  `,
                      key(false),
                      `B (${text.outline}): ${hitsB.length}`,
                    ]
                  : [key(true), `${text.hitCount}: A ${hitsA.length} · B ${hitsB.length}`]),
            ),
          ]
        : [];
    legend.replaceChildren(
      ...prefs.channels.map((id) => {
        const c = channel(id);
        return el('span', {}, `${c.label[lang]}: ${c.legend[lang]}`);
      }),
      ...hitCount,
    );
    hint.textContent = text.hint;
    handle.title = text.resize;
    const sideBySide = prefs.split && !!lapB;
    tagA.style.display = tagB.style.display = sideBySide ? '' : 'none';
    tagA.textContent = text.lapA;
    tagB.textContent = text.lapB;
    tagA.style.color = LAP_A_COLOR;
    tagB.style.color = LAP_B_COLOR;
    tagA.style.left = '14px';
    tagB.style.left = 'calc(50% + 14px)';
    legend.style.top = sideBySide ? '44px' : '10px';
    fitBottom();
  }

  function toggle(id: ChannelId) {
    const on = prefs.channels;
    prefs.channels = on.includes(id)
      ? on.filter((x) => x !== id)
      : CHANNEL_IDS.filter((x) => x === id || on.includes(x));
    view.setChannels(prefs.channels);
    keep();
    renderBar();
    update();
  }

  function toggleHits() {
    prefs.hits = !prefs.hits;
    view.setHits(prefs.hits);
    keep();
    renderBar();
    update();
  }

  /** A mark over the timeline for each hit of the laps shown, at its time (lap B's on its own clock). */
  function renderMarks() {
    const a = lapA;
    if (!a || !prefs.hits) {
      marks.replaceChildren();
      return;
    }
    const duration = lapDuration(a);
    const made = (hit: Hit, letter: 'A' | 'B') => {
      const b = el('button', {
        className: 'mark',
        type: 'button',
        title: `${TEXT[lang].hit} ${letter} · ${formatTime(hit.t)} · −${hit.lost} km/h`,
        style: `left:${((hit.t / duration) * 100).toFixed(3)}%`,
      });
      b.append(burst(letter === 'A'));
      b.addEventListener('click', () => {
        playing = false;
        time = hit.t;
        update();
      });
      return b;
    };
    marks.replaceChildren(
      ...hitsB.filter((h) => h.t <= duration).map((h) => made(h, 'B')),
      ...hitsA.map((h) => made(h, 'A')),
    );
  }

  function toggleSplit() {
    if (!lapB) return;
    prefs.split = !prefs.split;
    view.setSplit(prefs.split);
    keep();
    renderBar();
  }

  function toggleCharts() {
    prefs.charts = !prefs.charts;
    if (!prefs.charts && pop?.owner === more2d) closePop();
    keep();
    renderBar();
    refreshStrip();
  }

  function refreshStrip() {
    strip.setData(
      prefs.charts && lapA
        ? { a: lapA, b: lapB, ids: prefs.channels2d, lang, window: prefs.window }
        : null,
    );
    strip.setTime(time);
  }

  // ---- The 3D and 2D parts, resized by dragging the line between them ----
  /** The most the 2D part can take: the 3D view keeps at least MIN_3D. */
  function room2D(): number {
    return app.clientHeight - top.offsetHeight - timeline.offsetHeight - MIN_3D;
  }

  /** The 2D part at the player's height, or smaller when the window is too short for it. */
  function fitBottom() {
    app.style.setProperty('--bottom', `${Math.max(MIN_2D, Math.min(prefs.bottom, room2D()))}px`);
  }
  new ResizeObserver(fitBottom).observe(app);

  handle.addEventListener('pointerdown', (e) => {
    e.preventDefault();
    handle.setPointerCapture(e.pointerId);
    handle.classList.add('drag');
    const startY = e.clientY;
    const startH = bottom.offsetHeight;
    const move = (m: PointerEvent) => {
      prefs.bottom = Math.round(
        Math.max(MIN_2D, Math.min(room2D(), startH - (m.clientY - startY))),
      );
      fitBottom();
    };
    const up = () => {
      handle.classList.remove('drag');
      handle.removeEventListener('pointermove', move);
      handle.removeEventListener('pointerup', up);
      keep();
    };
    handle.addEventListener('pointermove', move);
    handle.addEventListener('pointerup', up);
  });

  // ---- Boxes on top: the lap pickers and the 2D channels ----
  function closePop() {
    pop?.box.remove();
    pop?.owner.setAttribute('aria-expanded', 'false');
    pop = undefined;
  }

  function openPop(owner: HTMLElement, box: HTMLElement) {
    closePop();
    box.classList.add('pop');
    box.setAttribute('role', 'dialog');
    app.append(box);
    const o = owner.getBoundingClientRect();
    const a = app.getBoundingClientRect();
    const left = Math.max(8, Math.min(o.left - a.left, a.width - box.offsetWidth - 8));
    box.style.left = `${left}px`;
    box.style.top = `${o.bottom - a.top + 6}px`;
    owner.setAttribute('aria-expanded', 'true');
    pop = { box, owner };
  }

  window.addEventListener('pointerdown', (e) => {
    if (!pop) return;
    const t = e.target as Node;
    if (!pop.box.contains(t) && !pop.owner.contains(t)) closePop();
  });

  function trackLabel(t: Track): { name: string; km: string; custom: boolean } {
    const named = t.laps.find((m) => m.trackName)?.trackName;
    const route = t.laps.find((m) => m.route)?.route;
    const kind = t.isLap ? TEXT[lang].circuit : TEXT[lang].sprint;
    const km =
      t.metres > 0
        ? `${(t.metres / 1000).toLocaleString(lang === 'pt-br' ? 'pt-BR' : 'en-GB', { maximumFractionDigits: 1 })} km`
        : '';
    return {
      name: named || route || `${kind} ${t.number}`,
      km,
      custom: !route && t.laps.some((m) => m.custom),
    };
  }

  function customPill(): HTMLElement {
    return el('span', { className: 'pill', title: TEXT[lang].customHelp }, TEXT[lang].custom);
  }

  /** A lap picker: A from every track, B from A's track; picking closes it. */
  function openPicker(which: 'a' | 'b') {
    const text = TEXT[lang];
    const owner = which === 'a' ? pickA : pickB;
    const box = el('div', { 'aria-label': which === 'a' ? text.lapA : text.lapB });
    const tracks = groupTracks(metas);
    const lapRow = (m: LapMeta, on: boolean) => {
      const b = el(
        'button',
        { className: 'lap' + (on ? ' on' : '') + (m.imported ? ' theirs' : ''), type: 'button' },
        el('span', {}, describe(m, isBest(m))),
        el('span', { className: 'car' }, carName(m)),
      );
      b.addEventListener('click', () => {
        if (which === 'a') {
          fileA = m.file;
          renderLaps();
        } else {
          fileB = m.file;
          renderSlots();
          request();
        }
        closePop();
      });
      return b;
    };
    const head = (t: Track) => {
      const label = trackLabel(t);
      const row = el('div', { className: 'head' }, el('strong', {}, label.name));
      if (label.km) row.append(el('span', { className: 'km' }, label.km));
      if (label.custom) row.append(customPill());
      row.append(el('span', { className: 'spacer' }));
      if (canRename && host) {
        const rename = el(
          'button',
          { className: 'act', type: 'button', title: text.rename, 'aria-label': text.rename },
          icon('rename'),
        );
        rename.addEventListener('click', () => {
          closePop();
          host.postMessage({ type: 'rename', file: t.laps[0]!.file });
        });
        row.append(rename);
      }
      return row;
    };
    if (which === 'a') {
      if (canRename && host) {
        const add = el(
          'button',
          { className: 'lap import', type: 'button' },
          icon('importLap'),
          el('span', {}, text.importLap),
        );
        add.addEventListener('click', () => {
          closePop();
          host.postMessage({ type: 'import' });
        });
        box.append(add);
      }
      for (const t of tracks) {
        box.append(
          el(
            'div',
            { className: 'track' },
            head(t),
            ...t.laps.map((m) => lapRow(m, m.file === fileA)),
          ),
        );
      }
    } else {
      const trackA = tracks.find((t) => t.laps.some((m) => m.file === fileA));
      if (trackA) {
        const none = el(
          'button',
          { className: 'lap' + (fileB ? '' : ' on'), type: 'button' },
          text.none,
        );
        none.addEventListener('click', () => {
          fileB = '';
          renderSlots();
          request();
          closePop();
        });
        box.append(
          el(
            'div',
            { className: 'track' },
            head(trackA),
            none,
            ...trackA.laps.filter((m) => m.file !== fileA).map((m) => lapRow(m, m.file === fileB)),
          ),
        );
      }
    }
    openPop(owner, box);
    box.querySelector<HTMLElement>('.lap.on')?.scrollIntoView({ block: 'nearest' });
  }

  /** The 2D readings, by group, and how many seconds the strips show. */
  function open2D() {
    const text = TEXT[lang];
    const box = el('div', { 'aria-label': text.channels2d });
    const render = () => {
      box.replaceChildren();
      const windows = el('div', { className: 'chips' });
      for (const w of WINDOWS) {
        const b = el(
          'button',
          { className: 'chip' + (prefs.window === w ? ' on' : ''), type: 'button' },
          `${w} s`,
        );
        b.addEventListener('click', () => {
          prefs.window = w;
          keep();
          refreshStrip();
          render();
        });
        windows.append(b);
      }
      box.append(el('h4', {}, text.window), windows);
      for (const g of GROUPS_2D) {
        const chips = el('div', { className: 'chips' });
        for (const c of CHANNELS_2D.filter((x) => x.group === g.id)) {
          const on = prefs.channels2d.includes(c.id);
          const b = el(
            'button',
            { className: 'chip' + (on ? ' on' : ''), type: 'button', 'aria-pressed': String(on) },
            c.label[lang],
          );
          b.addEventListener('click', () => {
            prefs.channels2d = on
              ? prefs.channels2d.filter((x) => x !== c.id)
              : CHANNELS_2D.map((x) => x.id).filter(
                  (x) => x === c.id || prefs.channels2d.includes(x),
                );
            keep();
            refreshStrip();
            render();
          });
          chips.append(b);
        }
        box.append(el('h4', {}, g.label[lang]), chips);
      }
    };
    render();
    box.style.maxWidth = '560px';
    openPop(more2d, box);
    // Kept inside the window on its right side.
    const a = app.getBoundingClientRect();
    const o = more2d.getBoundingClientRect();
    box.style.left = `${Math.max(8, Math.min(o.right - a.left - box.offsetWidth, a.width - box.offsetWidth - 8))}px`;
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
    const marks =
      (best ? ` · ${TEXT[lang].best}` : '') +
      (m.sent ? ` · ${sentText(m)}` : '') +
      (m.imported ? ` · ${m.by ? `${TEXT[lang].by} ${m.by}` : TEXT[lang].imported}` : '');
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

  /** A lap's picker with its buttons: star, send (or how it was sent) and delete. */
  function slot(
    box: HTMLElement,
    pick: HTMLButtonElement,
    label: string,
    colour: string,
    file: string,
  ) {
    const m = metas.find((x) => x.file === file);
    const tracks = groupTracks(metas);
    const t = m ? tracks.find((x) => x.laps.some((y) => y.file === m.file)) : undefined;
    const name = t ? trackLabel(t) : undefined;
    pick.replaceChildren(
      el('b', { style: `color:${colour}` }, label),
      el(
        'span',
        {},
        m
          ? `${name && pick === pickA ? `${name.name} · ` : ''}${formatTime(m.time)} · ${carName(m)}`
          : TEXT[lang].none,
      ),
      icon('down'),
    );
    pick.title = m
      ? `${name ? `${name.name}${name.km ? ` · ${name.km}` : ''} · ` : ''}${describe(m, isBest(m))} · ${carName(m)}`
      : '';
    box.replaceChildren(pick);
    if (name?.custom && pick === pickA) box.append(customPill());
    if (!m || !host) return;
    const text = TEXT[lang];
    const act = (
      type: 'favorite' | 'send' | 'delete' | 'export',
      title: string,
      ...content: Node[]
    ) => {
      const b = el('button', { type: 'button', title, 'aria-label': title }, ...content);
      b.addEventListener('click', () => host.postMessage({ type, file }));
      return b;
    };
    if (m.imported) {
      // Another player's lap: who drove it, and only deleting it.
      box.append(el('span', { className: 'sent' }, m.by ? `${text.by} ${m.by}` : text.imported));
      const remove = act('delete', text.remove, icon('remove'));
      remove.className = 'act remove';
      box.append(remove);
      return;
    }
    const star = act(
      'favorite',
      m.favorite ? text.unfavorite : text.favorite,
      icon('star', m.favorite),
    );
    star.className = 'act star' + (m.favorite ? ' on' : '');
    star.setAttribute('aria-pressed', String(m.favorite));
    box.append(star);
    if (m.sent) {
      box.append(
        el('span', { className: 'sent' + (m.sent === 'sending' ? ' wait' : '') }, sentText(m)),
      );
    } else if (canSend) {
      const send = act('send', text.send, icon('send'));
      send.className = 'act send';
      send.append(text.send);
      box.append(send);
    }
    if (canRename) {
      const share = act('export', text.exportLap, icon('exportLap'));
      share.className = 'act';
      box.append(share);
    }
    const remove = act('delete', text.remove, icon('remove'));
    remove.className = 'act remove';
    box.append(remove);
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

  /** The player's best on this route with this car (other players' laps do not count). */
  function isBest(m: LapMeta): boolean {
    if (m.imported) return false;
    return !metas.some((o) => o !== m && !o.imported && sameRoute(o, m) && o.time < m.time);
  }

  function renderLaps() {
    app.classList.toggle('none', metas.length === 0);
    if (metas.length === 0) {
      empty.textContent = TEXT[lang].empty;
      stage.append(empty);
      slotA.style.display = slotB.style.display = readout.style.display = 'none';
      lapA = lapB = undefined;
      playing = false;
      closePop();
      return;
    }
    empty.remove();
    slotA.style.display = slotB.style.display = readout.style.display = '';
    if (!metas.some((m) => m.file === fileA)) fileA = metas[0]!.file;
    fileB = chooseB();
    renderSlots();
    request();
  }

  function renderSlots() {
    slot(slotA, pickA, TEXT[lang].lapA, LAP_A_COLOR, fileA);
    slot(slotB, pickB, TEXT[lang].lapB, LAP_B_COLOR, fileB);
  }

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
      hitsA = findHits(a);
      hitsB = b ? findHits(b) : [];
      view.setChannels(prefs.channels);
      view.setSplit(prefs.split && !!b);
      view.setLaps(a, b);
      time = Math.min(time, lapDuration(a));
      renderBar();
      refreshStrip();
      // The cars, the clock and the readings of the new laps (playing or not).
      update();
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
    strip.setTime(time);
    const endA = lapEnd(a);
    if (!sliding) slider.value = String(Math.round((time / duration) * 1000));
    timeText.textContent = `${formatTime(time)} / ${formatTime(duration)}`;
    playButton.textContent = playing ? `❚❚  ${TEXT[lang].pause}` : `▶  ${TEXT[lang].play}`;
    playButton.classList.toggle('on', playing);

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
    for (const id of prefs.channels) {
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
    // A hit at this moment (within about half a second), with the speed it cost.
    if (prefs.hits) {
      const near = (hits: Hit[], t: number) => hits.find((h) => Math.abs(h.t - t) < 0.6);
      const hitA = near(hitsA, time);
      const hitB = b ? near(hitsB, Math.min(time, lapDuration(b))) : undefined;
      for (const [hit, letter] of [
        [hitA, 'A'],
        [hitB, 'B'],
      ] as const) {
        if (hit)
          rows.push(
            el('div', { className: 'hit' }, `✸ ${TEXT[lang].hit} ${letter} · −${hit.lost} km/h`),
          );
      }
    }
    rows.push(el('div', { className: 'note' }, TEXT[lang].atPoint));
    values.replaceChildren(...rows);
  }

  function frame(now: number) {
    const dt = last ? Math.min(0.1, (now - last) / 1000) : 0;
    last = now;
    if (playing && lapA) {
      time += dt * prefs.speed;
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
    prefs.speed = Number(speedSelect.value) || 1;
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
  window.addEventListener('resize', () => {
    renderBar();
    closePop();
  });

  window.addEventListener('keydown', (e) => {
    if (
      e.target instanceof HTMLSelectElement ||
      (e.target instanceof HTMLInputElement && e.target.closest('.limit'))
    )
      return;
    if (e.key === 'Escape') {
      closePop();
      return;
    }
    const n = Number(e.key);
    const c = CHANNELS[n - 1];
    if (c) toggle(c.id);
    else if (e.key === ' ') {
      e.preventDefault();
      setPlaying(!playing);
    } else if (e.key === 's' || e.key === 'S') toggleSplit();
    else if (e.key === 'g' || e.key === 'G') toggleCharts();
    else if (e.key === 'h' || e.key === 'H') toggleHits();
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
      canRename = message.canRename;
      const shown = metas.find((m) => m.file === fileA);
      metas = [...message.laps].sort((x, y) => y.recordedAt.localeCompare(x.recordedAt));
      // Lap A was deleted: the next one on its track (not when the app named a lap to open).
      if (shown && !metas.some((m) => m.file === fileA)) fileA = nextAfter(shown, metas);
      renderBar();
      renderLaps();
      refreshStrip();
    } else if (message.type === 'select') {
      const a = metas.find((m) => m.file === fileA);
      const picked = metas.find((m) => m.file === message.file);
      if (message.slot === 'b' && a && picked && sameTrack(a, picked)) {
        // A lap just imported, on A's track: beside it, as B.
        fileB = message.file;
        renderSlots();
        request();
      } else {
        // Kept even before the list arrives: renderLaps keeps A when the list has it.
        fileA = message.file;
        fileB = '';
        if (metas.length > 0) renderLaps();
      }
    } else if (message.type === 'look') {
      const root = document.documentElement.style;
      accent = message.accent;
      glow = message.glow;
      root.setProperty('--accent', message.accent);
      root.setProperty('--accent2', message.accent2 || message.accent);
      root.setProperty('--on-accent', message.onAccent);
      root.setProperty('--bg', message.bg);
      root.setProperty('--radius', message.soft ? '6px' : '2px');
      root.setProperty('--shadow', message.shadows ? '4px 4px 0 rgba(0,0,0,.55)' : 'none');
      app.classList.toggle('glass', message.glass);
      app.classList.toggle('glow', message.glow);
      strip.setLook({ accent, glow });
    } else if (message.type === 'prefs') {
      prefs = readPrefs(message.text);
      applyPrefs();
      update();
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

  applyPrefs();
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
      route: '',
      custom: false,
      trackName: '',
      imported: false,
      by: '',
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
