import { channel2D, recorded, type Channel2D } from './channels2d';
import { lapEnd, type Lap } from './lap';
import { LAP_A_COLOR, LAP_B_COLOR, nearestIndex } from './view';

/**
 * The 2D telemetry that plays with the 3D view (the owner, 2026-12-03: "No mesmo estilo visual que o
 * overlay faz, ou seja, só um recorte e não a linha do tempo toda"): one strip per chosen reading,
 * showing the last seconds up to the moment shown, the newest on the right, as the inputs overlay
 * does over the game. Lap A in a solid line, lap B dashed at the same point of the track. A click
 * on a strip goes back to that moment.
 */

export interface StripData {
  a: Lap;
  b?: Lap;
  ids: readonly string[];
  lang: 'pt-br' | 'en';
  /** How many seconds the strips show. */
  window: number;
  /** Lap B's colour: the ghost's in live (LABS "Ao vivo"), orange otherwise. */
  bColor?: string;
}

export interface StripLook {
  accent: string;
  glow: boolean;
}

export interface Strip {
  setData(data: StripData | null): void;
  /** The moment shown, in seconds into lap A. */
  setTime(time: number): void;
  setLook(look: StripLook): void;
}

const TEXT = {
  'pt-br': {
    none: 'Escolha leituras em "Canais 2D" para vê-las aqui enquanto a volta toca.',
    old: 'não gravado nesta volta (o app grava desde 03/12)',
  },
  en: {
    none: 'Pick readings in "2D channels" to see them here while the lap plays.',
    old: 'not recorded in this lap (the app has recorded it since 3 Dec)',
  },
} as const;

/** The first row at or after `t` (rows are in time order). */
function rowAt(times: Float32Array, t: number): number {
  let lo = 0;
  let hi = times.length - 1;
  while (lo < hi) {
    const mid = (lo + hi) >> 1;
    if ((times[mid] ?? 0) < t) lo = mid + 1;
    else hi = mid;
  }
  return lo;
}

export function mountStrip(canvas: HTMLCanvasElement, pick: (time: number) => void): Strip {
  const g = canvas.getContext('2d')!;
  let data: StripData | null = null;
  let time = 0;
  let look: StripLook = { accent: '#caff02', glow: true };
  let ranges = new Map<string, readonly [number, number]>();
  let rangesFor = '';

  function size() {
    const ratio = Math.min(2, window.devicePixelRatio || 1);
    return {
      w: Math.max(1, Math.floor(canvas.clientWidth * ratio)),
      h: Math.max(1, Math.floor(canvas.clientHeight * ratio)),
      ratio,
    };
  }

  /** Each reading's bottom and top: its own, or the lowest and highest of the laps shown. */
  function rangeOf(def: Channel2D): readonly [number, number] {
    if (!data) return [0, 1];
    // A lap being driven (live) grows: its own range is looked at again every 100 rows.
    const growing = data.a.live ? `|${Math.floor(data.a.length / 100)}` : '';
    const key = `${data.a.raw.RecordedAt}|${data.b?.raw.RecordedAt ?? ''}${growing}`;
    if (key !== rangesFor) {
      ranges = new Map();
      rangesFor = key;
    }
    const known = def.range ?? ranges.get(def.id);
    if (known) return known;
    let lo = Infinity;
    let hi = -Infinity;
    for (const lap of [data.a, data.b]) {
      if (!lap || !recorded(def, lap)) continue;
      for (let i = 0; i < lap.length; i++) {
        const v = def.value(lap, i);
        if (v < lo) lo = v;
        if (v > hi) hi = v;
      }
    }
    if (!isFinite(lo)) [lo, hi] = [0, 1];
    if (hi - lo < 1e-6) [lo, hi] = [lo - 1, hi + 1];
    const pad = (hi - lo) * 0.06;
    const range = [lo - pad, hi + pad] as const;
    ranges.set(def.id, range);
    return range;
  }

  function layout(ratio: number, w: number) {
    const left = Math.min(170 * ratio, w * 0.28);
    const right = w - Math.min(150 * ratio, w * 0.25);
    return { left, right };
  }

  function draw() {
    const { w, h, ratio } = size();
    if (canvas.width !== w) canvas.width = w;
    if (canvas.height !== h) canvas.height = h;
    g.clearRect(0, 0, w, h);
    g.fillStyle = '#0f1113';
    g.fillRect(0, 0, w, h);
    const font = (px: number, weight = 400) =>
      `${weight} ${px * ratio}px "Segoe UI", system-ui, sans-serif`;
    if (!data) return;
    const defs = data.ids.map(channel2D).filter((d): d is Channel2D => !!d);
    if (defs.length === 0) {
      g.fillStyle = '#9aa1a9';
      g.font = font(13);
      g.textAlign = 'center';
      g.textBaseline = 'middle';
      g.fillText(TEXT[data.lang].none, w / 2, h / 2);
      return;
    }
    const { a, b, window: span } = data;
    const { left, right } = layout(ratio, w);
    const plotW = right - left;
    const rowH = h / defs.length;
    const timesA = a.col('t');
    const ds = a.col('d');
    const from = rowAt(timesA, time - span);
    const to = Math.min(a.length - 1, rowAt(timesA, time));
    const xOf = (t: number) => right - ((time - t) / span) * plotW;
    const endA = lapEnd(a);
    const nearB = b ? nearestIndex(b) : undefined;
    const endB = b ? lapEnd(b) : 1;

    defs.forEach((def, r) => {
      const top = r * rowH;
      const pad = Math.min(8 * ratio, rowH * 0.15);
      const y0 = top + pad;
      const y1 = top + rowH - pad;
      // The row's frame and name.
      g.fillStyle = r % 2 ? '#121517' : '#0f1113';
      g.fillRect(0, top, w, rowH);
      g.strokeStyle = '#22272a';
      g.lineWidth = 1;
      g.beginPath();
      g.moveTo(0, Math.round(top + rowH) - 0.5);
      g.lineTo(w, Math.round(top + rowH) - 0.5);
      g.stroke();
      g.fillStyle = '#c9ced2';
      g.font = font(12, 600);
      g.textAlign = 'left';
      g.textBaseline = 'middle';
      g.fillText(def.label[data!.lang], 12 * ratio, top + rowH / 2, left - 18 * ratio);

      if (!recorded(def, a)) {
        g.fillStyle = '#6b7279';
        g.font = font(11);
        g.fillText(TEXT[data!.lang].old, left + 8 * ratio, top + rowH / 2);
        return;
      }
      const [lo, hi] = rangeOf(def);
      const yOf = (v: number) =>
        y1 - ((Math.max(lo, Math.min(hi, v)) - lo) / (hi - lo)) * (y1 - y0);
      // Zero, when the range crosses it (steering, the g forces, the angles).
      if (lo < 0 && hi > 0) {
        g.strokeStyle = '#2a2f33';
        g.setLineDash([3 * ratio, 4 * ratio]);
        g.beginPath();
        g.moveTo(left, yOf(0));
        g.lineTo(right, yOf(0));
        g.stroke();
        g.setLineDash([]);
      }
      g.save();
      g.beginPath();
      g.rect(left, top, plotW, rowH);
      g.clip();
      // Lap B first, so A is on top.
      if (b && nearB && recorded(def, b)) {
        g.strokeStyle = data!.bColor ?? LAP_B_COLOR;
        g.lineWidth = 1.5 * ratio;
        g.setLineDash([5 * ratio, 4 * ratio]);
        g.beginPath();
        for (let i = from; i <= to; i++) {
          const j = nearB(((ds[i] ?? 0) / endA) * endB);
          const x = xOf(timesA[i] ?? 0);
          const y = yOf(def.value(b, j));
          if (i === from) g.moveTo(x, y);
          else g.lineTo(x, y);
        }
        g.stroke();
        g.setLineDash([]);
      }
      g.strokeStyle = LAP_A_COLOR;
      g.lineWidth = 2 * ratio;
      g.beginPath();
      for (let i = from; i <= to; i++) {
        const x = xOf(timesA[i] ?? 0);
        const y = yOf(def.value(a, i));
        if (i === from) g.moveTo(x, y);
        else g.lineTo(x, y);
      }
      g.stroke();
      g.restore();

      // The values now, on the right: A over B, or side by side when the row is short.
      g.textAlign = 'right';
      g.font = font(Math.min(13, Math.max(10, rowH / ratio / 2.6)), 600);
      g.fillStyle = LAP_A_COLOR;
      const textA = def.format(def.value(a, to));
      const textB =
        b && nearB && recorded(def, b)
          ? def.format(def.value(b, nearB(((ds[to] ?? 0) / endA) * endB)))
          : '';
      const mid = top + rowH / 2;
      const x = w - 10 * ratio;
      const stacked = textB !== '' && rowH >= 34 * ratio;
      // Side by side, A reads first: B at the edge, A before it.
      const xA = textB && !stacked ? x - g.measureText(textB).width - 8 * ratio : x;
      g.fillText(textA, xA, stacked ? mid - 8 * ratio : mid);
      if (textB) {
        g.fillStyle = data!.bColor ?? LAP_B_COLOR;
        g.fillText(textB, x, stacked ? mid + 9 * ratio : mid);
      }
    });

    // Now: the right edge of every strip, lit.
    g.save();
    if (look.glow) {
      g.shadowColor = look.accent;
      g.shadowBlur = 8 * ratio;
    }
    g.strokeStyle = look.accent;
    g.lineWidth = 2 * ratio;
    g.beginPath();
    g.moveTo(right, 0);
    g.lineTo(right, h);
    g.stroke();
    g.restore();
  }

  function pickAt(clientX: number) {
    if (!data) return;
    const rect = canvas.getBoundingClientRect();
    const { w, ratio } = size();
    const { left, right } = layout(ratio, w);
    const x = (clientX - rect.left) * ratio;
    if (x < left) return;
    pick(Math.max(0, time - ((right - Math.min(x, right)) / (right - left)) * data.window));
  }

  canvas.addEventListener('pointerdown', (e) => pickAt(e.clientX));
  new ResizeObserver(draw).observe(canvas);

  return {
    setData(d) {
      data = d;
      draw();
    },
    setTime(t) {
      time = t;
      draw();
    },
    setLook(l) {
      look = l;
      draw();
    },
  };
}
