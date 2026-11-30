import { channel, css, layersAt, type ChannelId, type Rgb } from './channels';
import { gapAt, lapEnd, type Lap } from './lap';
import { LAP_A_COLOR, LAP_B_COLOR, nearestIndex } from './view';

/**
 * The same channels as flat 2D charts under the 3D view (owner, 2026-11-28: for those who read
 * telemetry this way, both at once): one row per channel along the lap, lap A in solid lines and
 * lap B dashed, the gap between them on top, and the compared point as a white line. A click or a
 * drag on the charts picks that point.
 */

export interface ChartData {
  a: Lap;
  b?: Lap;
  channels: readonly ChannelId[];
  lang: 'pt-br' | 'en';
}

export interface Charts {
  setData(data: ChartData | null): void;
  /** The compared point (a distance of lap A) and where car B is, on lap A's scale. */
  setCursor(dA: number, bOnA?: number): void;
  destroy(): void;
}

const GUTTER = 104;
const GAP_LABEL = { 'pt-br': 'Diferença', en: 'Gap' } as const;

export function mountCharts(canvas: HTMLCanvasElement, pick: (dA: number) => void): Charts {
  const g = canvas.getContext('2d')!;
  /** The charts without the cursor, drawn again only when the data or the size change. */
  const still = document.createElement('canvas');
  let data: ChartData | null = null;
  let cursor = { dA: 0, bOnA: undefined as number | undefined };
  let drawnFor = '';
  let dragging = false;

  function size() {
    const ratio = Math.min(2, window.devicePixelRatio || 1);
    const w = Math.max(1, Math.floor(canvas.clientWidth * ratio));
    const h = Math.max(1, Math.floor(canvas.clientHeight * ratio));
    return { w, h, ratio };
  }

  function plotLeft(ratio: number) {
    return GUTTER * ratio;
  }

  function drawStill() {
    const { w, h, ratio } = size();
    const key = `${w}x${h}|${data ? `${data.a.raw.RecordedAt}|${data.b?.raw.RecordedAt}|${data.channels.join(',')}|${data.lang}` : ''}`;
    if (key === drawnFor) return;
    drawnFor = key;
    still.width = w;
    still.height = h;
    canvas.width = w;
    canvas.height = h;
    const s = still.getContext('2d')!;
    s.clearRect(0, 0, w, h);
    s.fillStyle = '#0f1113';
    s.fillRect(0, 0, w, h);
    if (!data) return;
    const { a, b } = data;
    const rows: ({ kind: 'gap' } | { kind: 'channel'; id: ChannelId })[] = [];
    if (b) rows.push({ kind: 'gap' });
    for (const id of data.channels) rows.push({ kind: 'channel', id });
    if (rows.length === 0) return;
    const left = plotLeft(ratio);
    const right = w - 10 * ratio;
    const rowH = h / rows.length;
    const endA = lapEnd(a);
    const ds = a.col('d');
    // About two points per pixel along the lap.
    const step = Math.max(1, Math.floor(a.length / Math.max(1, (right - left) * 2)));
    const xOf = (d: number) => left + (d / endA) * (right - left);
    const maxSpeed = Math.max(
      ...[a, b].filter((l): l is Lap => !!l).map((l) => Math.max(...l.col('speed'), 1)),
    );
    const scale = { maxSpeed };

    rows.forEach((row, n) => {
      const top = n * rowH + 6 * ratio;
      const bottom = (n + 1) * rowH - 6 * ratio;
      const yOf = (v: number) => bottom - v * (bottom - top);
      // Row frame and label.
      s.strokeStyle = '#23282c';
      s.lineWidth = 1;
      s.beginPath();
      s.moveTo(left, Math.round(bottom) + 0.5);
      s.lineTo(right, Math.round(bottom) + 0.5);
      s.stroke();
      s.font = `600 ${12 * ratio}px "Bahnschrift SemiBold", "Segoe UI", sans-serif`;
      s.textBaseline = 'middle';
      s.fillStyle = '#c9ced2';
      const name = row.kind === 'gap' ? GAP_LABEL[data!.lang] : channel(row.id).label[data!.lang];
      s.fillText(name.toUpperCase(), 10 * ratio, (top + bottom) / 2);

      if (row.kind === 'gap' && b) {
        const gaps: number[] = [];
        for (let i = 0; i < a.length; i += step) gaps.push(gapAt(a, b, ds[i]!));
        const most = Math.max(0.1, ...gaps.map((v) => Math.abs(v)));
        const range = niceRange(most);
        const mid = (top + bottom) / 2;
        const yGap = (v: number) => mid - (v / range) * ((bottom - top) / 2);
        s.strokeStyle = '#3a4045';
        s.beginPath();
        s.moveTo(left, Math.round(mid) + 0.5);
        s.lineTo(right, Math.round(mid) + 0.5);
        s.stroke();
        // Above zero lap A is slower (red), below it is faster (green).
        for (const sign of [1, -1]) {
          s.beginPath();
          s.moveTo(xOf(ds[0]!), mid);
          let k = 0;
          for (let i = 0; i < a.length; i += step, k++) {
            const v = gaps[k]!;
            s.lineTo(xOf(ds[i]!), yGap(sign > 0 ? Math.max(0, v) : Math.min(0, v)));
          }
          s.lineTo(xOf(ds[Math.min(a.length - 1, (k - 1) * step)]!), mid);
          s.closePath();
          s.fillStyle = sign > 0 ? 'rgba(255,90,90,0.35)' : 'rgba(61,220,132,0.35)';
          s.fill();
        }
        s.beginPath();
        let k = 0;
        for (let i = 0; i < a.length; i += step, k++) {
          const x = xOf(ds[i]!);
          const y = yGap(gaps[k]!);
          if (k === 0) s.moveTo(x, y);
          else s.lineTo(x, y);
        }
        s.strokeStyle = '#e8eaec';
        s.lineWidth = 1.5 * ratio;
        s.stroke();
        s.font = `${10.5 * ratio}px "Segoe UI", sans-serif`;
        s.fillStyle = '#9aa1a9';
        s.fillText(`+${range.toFixed(range < 1 ? 2 : 1)} s`, 10 * ratio, top + 6 * ratio);
        s.fillText(`−${range.toFixed(range < 1 ? 2 : 1)} s`, 10 * ratio, bottom - 6 * ratio);
        return;
      }
      if (row.kind !== 'channel') return;
      const def = channel(row.id);
      const layers = layersAt(def, a, 0, scale).length;
      // Each layer: lap B dashed and lighter under lap A's solid line, in the value's colours.
      for (let k = 0; k < layers; k++) {
        if (b) {
          const endB = lapEnd(b);
          const indexB = nearestIndex(b);
          s.setLineDash([6 * ratio, 4 * ratio]);
          runs(
            s,
            a.length,
            step,
            (i) => {
              const r = layersAt(def, b, indexB((ds[i]! / endA) * endB), scale)[k];
              return { x: xOf(ds[i]!), y: yOf(r?.h ?? 0), color: lighter(r?.color ?? [1, 1, 1]) };
            },
            1.4 * ratio,
            0.85,
          );
          s.setLineDash([]);
        }
        runs(
          s,
          a.length,
          step,
          (i) => {
            const r = layersAt(def, a, i, scale)[k]!;
            return { x: xOf(ds[i]!), y: yOf(r.h), color: r.color };
          },
          1.8 * ratio,
          1,
        );
      }
    });
    // Which lap is which, at the top right: A solid, B dashed.
    s.font = `600 ${11 * ratio}px "Segoe UI", sans-serif`;
    s.textBaseline = 'top';
    s.textAlign = 'right';
    s.fillStyle = LAP_A_COLOR;
    s.fillText('A ━━', right - (b ? 52 : 0) * ratio, 3 * ratio);
    if (b) {
      s.fillStyle = LAP_B_COLOR;
      s.fillText('B ╍╍', right, 3 * ratio);
    }
    s.textAlign = 'left';
  }

  function draw() {
    drawStill();
    const { w, h, ratio } = size();
    g.clearRect(0, 0, w, h);
    g.drawImage(still, 0, 0);
    if (!data) return;
    const left = plotLeft(ratio);
    const right = w - 10 * ratio;
    const endA = lapEnd(data.a);
    const x = left + (Math.max(0, Math.min(endA, cursor.dA)) / endA) * (right - left);
    if (cursor.bOnA !== undefined && data.b) {
      const xb = left + (Math.max(0, Math.min(endA, cursor.bOnA)) / endA) * (right - left);
      g.strokeStyle = LAP_B_COLOR;
      g.setLineDash([4 * ratio, 4 * ratio]);
      g.lineWidth = 1.5 * ratio;
      g.beginPath();
      g.moveTo(xb, 0);
      g.lineTo(xb, h);
      g.stroke();
      g.setLineDash([]);
    }
    g.strokeStyle = '#ffffff';
    g.lineWidth = 1.5 * ratio;
    g.beginPath();
    g.moveTo(x, 0);
    g.lineTo(x, h);
    g.stroke();
  }

  function pickAt(e: PointerEvent) {
    if (!data) return;
    const rect = canvas.getBoundingClientRect();
    const left = GUTTER;
    const right = rect.width - 10;
    const share = Math.max(
      0,
      Math.min(1, (e.clientX - rect.left - left) / Math.max(1, right - left)),
    );
    pick(share * lapEnd(data.a));
  }

  const down = (e: PointerEvent) => {
    dragging = true;
    canvas.setPointerCapture(e.pointerId);
    pickAt(e);
  };
  const move = (e: PointerEvent) => {
    if (dragging) pickAt(e);
  };
  const up = () => {
    dragging = false;
  };
  canvas.addEventListener('pointerdown', down);
  canvas.addEventListener('pointermove', move);
  canvas.addEventListener('pointerup', up);
  const observer = new ResizeObserver(() => draw());
  observer.observe(canvas);

  return {
    setData(d) {
      data = d;
      drawnFor = '';
      draw();
    },
    setCursor(dA, bOnA) {
      cursor = { dA, bOnA };
      draw();
    },
    destroy() {
      observer.disconnect();
      canvas.removeEventListener('pointerdown', down);
      canvas.removeEventListener('pointermove', move);
      canvas.removeEventListener('pointerup', up);
    },
  };
}

/** A line along the lap, one stroke per run of the same colour (a colour per value, few strokes). */
function runs(
  s: CanvasRenderingContext2D,
  length: number,
  step: number,
  at: (i: number) => { x: number; y: number; color: Rgb },
  width: number,
  alpha: number,
) {
  s.lineWidth = width;
  s.lineJoin = 'round';
  let previous: { x: number; y: number; color: string } | null = null;
  for (let i = 0; i < length; i += step) {
    const p = at(i);
    const color = css(p.color, alpha);
    if (previous) {
      if (previous.color !== color) {
        s.stroke();
        s.beginPath();
        s.moveTo(previous.x, previous.y);
      }
      s.strokeStyle = color;
      s.lineTo(p.x, p.y);
    } else {
      s.beginPath();
      s.moveTo(p.x, p.y);
      s.strokeStyle = color;
    }
    previous = { x: p.x, y: p.y, color };
  }
  if (previous) s.stroke();
}

function lighter(c: Rgb): Rgb {
  return [c[0] + (1 - c[0]) * 0.35, c[1] + (1 - c[1]) * 0.35, c[2] + (1 - c[2]) * 0.35];
}

/** A round top for the gap scale: 0.1, 0.2, 0.5, 1, 2, 5 s… */
export function niceRange(v: number): number {
  for (const step of [0.1, 0.2, 0.5, 1, 2, 5, 10, 20, 50]) if (v <= step) return step;
  return Math.ceil(v / 50) * 50;
}
