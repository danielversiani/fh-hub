import type { Lap } from './lap';

/** The tabs of the 3D telemetry view, in key order (1–8). */
export type ChannelId =
  'pedals' | 'balance' | 'rpm' | 'yaw' | 'tyresF' | 'tyresR' | 'speed' | 'slip';

export const CHANNEL_IDS = [
  'pedals',
  'balance',
  'rpm',
  'yaw',
  'tyresF',
  'tyresR',
  'speed',
  'slip',
] as const;

export type Rgb = readonly [number, number, number];

/** A point of a curtain: its height (0–1 of the curtain) and fill colour. */
export interface Reading {
  h: number;
  color: Rgb;
}

export interface Scale {
  /** Highest speed of the laps shown (km/h), so both laps share the speed scale. */
  maxSpeed: number;
  /**
   * Per channel, the value below which its curtain shows nothing (see {@link LIMITS}); the channel's
   * default when not given.
   */
  limits?: Partial<Record<ChannelId, number>>;
}

/** A channel's limit: the range of its slider, and where it starts. */
export interface LimitDef {
  min: number;
  max: number;
  step: number;
  start: number;
}

/**
 * The channels with a limit the player sets, to see only from some amount on. Slip first (the owner,
 * 2026-12-03: Forza's tyres slip a little all the time); balance and tyres since 2026-12-04 ("tudo que
 * tem ali um limiar que eu quero ver só a partir de um tanto"). Slip starts at the tyre's grip limit,
 * the others at 0, so they show everything until the player moves them.
 */
export const LIMITS: Partial<Record<ChannelId, LimitDef>> = {
  balance: { min: 0, max: 1, step: 0.05, start: 0 },
  tyresF: { min: 0, max: 1.5, step: 0.05, start: 0 },
  tyresR: { min: 0, max: 1.5, step: 0.05, start: 0 },
  slip: { min: 0.5, max: 2, step: 0.05, start: 1 },
};

/** The limit in use for a channel: the player's, within its range, or where it starts. */
export function limitOf(scale: Scale | undefined, id: ChannelId): number {
  const def = LIMITS[id];
  if (!def) return 0;
  const v = scale?.limits?.[id];
  return typeof v === 'number' && Number.isFinite(v)
    ? Math.max(def.min, Math.min(def.max, v))
    : def.start;
}

export interface ChannelDef {
  id: ChannelId;
  label: { 'pt-br': string; en: string };
  /** What the colours mean, under the tabs. */
  legend: { 'pt-br': string; en: string };
  /**
   * The curtain at a row. Several readings are several curtains on the same wall, drawn over one
   * another (the pedals: throttle and brake, so trail braking shows both).
   */
  read(lap: Lap, i: number, scale: Scale): Reading | readonly Reading[];
  /** The value at a row, in the channel's units, for the readout. */
  text(lap: Lap, i: number): string;
  /** The colours the channel uses, for its button and the legend. */
  swatch: readonly Rgb[];
}

/** A colour for CSS and canvas, from 0–1 channels. */
export function css(c: Rgb, alpha = 1): string {
  const v = (x: number) => Math.round(Math.max(0, Math.min(1, x)) * 255);
  return alpha >= 1
    ? `rgb(${v(c[0])},${v(c[1])},${v(c[2])})`
    : `rgba(${v(c[0])},${v(c[1])},${v(c[2])},${alpha})`;
}

/** A channel's readings at a row, always as a list (one per curtain). */
export function layersAt(def: ChannelDef, lap: Lap, i: number, scale: Scale): readonly Reading[] {
  const r = def.read(lap, i, scale);
  return Array.isArray(r) ? r : [r as Reading];
}

const GREEN: Rgb = [0.24, 0.86, 0.52];
const RED: Rgb = [1, 0.35, 0.35];
const ORANGE: Rgb = [1, 0.6, 0.18];
const PURPLE: Rgb = [0.66, 0.42, 1];
const TEAL: Rgb = [0.2, 0.8, 0.85];
const MAGENTA: Rgb = [0.95, 0.35, 0.75];
const YELLOW: Rgb = [1, 0.85, 0.25];

const clamp01 = (v: number) => Math.max(0, Math.min(1, v));

function mix(a: Rgb, b: Rgb, t: number): Rgb {
  const k = clamp01(t);
  return [a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k, a[2] + (b[2] - a[2]) * k];
}

/** Grip use: green with grip to spare, orange near the limit, red past it (1 = the limit); nothing under `from`. */
function grip(slip: number, from: number): Reading {
  const color = slip >= 1 ? RED : slip >= 0.8 ? ORANGE : GREEN;
  return { h: slip >= from ? clamp01(slip / 1.5) : 0, color };
}

export const CHANNELS: readonly ChannelDef[] = [
  {
    id: 'pedals',
    label: { 'pt-br': 'Pedais', en: 'Pedals' },
    legend: {
      'pt-br': 'verde: acelerador · vermelho: freio (os dois juntos se sobrepõem)',
      en: 'green: throttle · red: brake (both at once overlap)',
    },
    // Two curtains, not the larger of the two: the owner modulates throttle and brake together
    // (2026-11-27), and one curtain changing colour hid that.
    read(lap, i) {
      return [
        { h: lap.col('throttle')[i] ?? 0, color: GREEN },
        { h: lap.col('brake')[i] ?? 0, color: RED },
      ];
    },
    text: (lap, i) =>
      `${Math.round((lap.col('throttle')[i] ?? 0) * 100)}% / ${Math.round((lap.col('brake')[i] ?? 0) * 100)}%`,
    swatch: [GREEN, RED],
  },
  {
    id: 'balance',
    label: { 'pt-br': 'Equilíbrio', en: 'Balance' },
    legend: {
      'pt-br': 'roxo: saindo de frente · laranja: saindo de traseira',
      en: 'purple: understeer · orange: oversteer',
    },
    read(lap, i, scale) {
      const v = lap.col('balance')[i] ?? 0;
      const h = Math.abs(v) >= limitOf(scale, 'balance') ? clamp01(Math.abs(v) / 1.2) : 0;
      return { h, color: v >= 0 ? ORANGE : PURPLE };
    },
    text: (lap, i) => (lap.col('balance')[i] ?? 0).toFixed(2),
    swatch: [PURPLE, ORANGE],
  },
  {
    id: 'rpm',
    label: { 'pt-br': 'Giro', en: 'RPM' },
    legend: {
      'pt-br': 'altura: giro do motor · vermelho: perto do corte',
      en: 'height: engine rpm · red: near the limiter',
    },
    read(lap, i) {
      const max = lap.col('rpmMax')[i] || 8000;
      const share = clamp01((lap.col('rpm')[i] ?? 0) / max);
      const color =
        share > 0.92
          ? RED
          : share > 0.75
            ? mix(YELLOW, RED, (share - 0.75) / 0.17)
            : mix(GREEN, YELLOW, share / 0.75);
      return { h: share, color };
    },
    text(lap, i) {
      const gear = lap.col('gear')[i] ?? 0;
      return `${Math.round(lap.col('rpm')[i] ?? 0)} rpm · ${gear === 0 ? 'R' : gear}`;
    },
    swatch: [GREEN, YELLOW, RED],
  },
  {
    id: 'yaw',
    label: { 'pt-br': 'Guinada', en: 'Yaw rate' },
    legend: {
      'pt-br': 'altura: quanto o carro gira · cor: para que lado',
      en: 'height: how fast the car rotates · colour: which way',
    },
    read(lap, i) {
      const v = lap.col('yawRate')[i] ?? 0;
      return { h: clamp01(Math.abs(v) / 1.2), color: v >= 0 ? TEAL : MAGENTA };
    },
    text: (lap, i) => `${(((lap.col('yawRate')[i] ?? 0) * 180) / Math.PI).toFixed(0)}°/s`,
    swatch: [TEAL, MAGENTA],
  },
  {
    id: 'tyresF',
    label: { 'pt-br': 'Pneus diant.', en: 'Tyres F' },
    legend: {
      'pt-br': 'altura: uso da aderência dos pneus dianteiros · vermelho: passou do limite',
      en: 'height: front tyre grip used · red: past the limit',
    },
    read: (lap, i, scale) => grip(lap.col('slipF')[i] ?? 0, limitOf(scale, 'tyresF')),
    text: (lap, i) => (lap.col('slipF')[i] ?? 0).toFixed(2),
    swatch: [GREEN, ORANGE, RED],
  },
  {
    id: 'tyresR',
    label: { 'pt-br': 'Pneus tras.', en: 'Tyres R' },
    legend: {
      'pt-br': 'altura: uso da aderência dos pneus traseiros · vermelho: passou do limite',
      en: 'height: rear tyre grip used · red: past the limit',
    },
    read: (lap, i, scale) => grip(lap.col('slipR')[i] ?? 0, limitOf(scale, 'tyresR')),
    text: (lap, i) => (lap.col('slipR')[i] ?? 0).toFixed(2),
    swatch: [GREEN, ORANGE, RED],
  },
  {
    id: 'speed',
    label: { 'pt-br': 'Velocidade', en: 'Speed' },
    legend: { 'pt-br': 'altura: velocidade', en: 'height: speed' },
    read(lap, i, scale) {
      const share = clamp01((lap.col('speed')[i] ?? 0) / scale.maxSpeed);
      return { h: share, color: mix(TEAL, YELLOW, share) };
    },
    text: (lap, i) => `${Math.round(lap.col('speed')[i] ?? 0)} km/h`,
    swatch: [TEAL, YELLOW],
  },
  {
    id: 'slip',
    label: { 'pt-br': 'Deslize', en: 'Slip' },
    legend: {
      'pt-br': 'só onde os pneus passam do limite escolhido · roxo: frente · laranja: traseira',
      en: 'only where the tyres pass the chosen limit · purple: front · orange: rear',
    },
    read(lap, i, scale) {
      const front = lap.col('slipF')[i] ?? 0;
      const rear = lap.col('slipR')[i] ?? 0;
      const over = Math.max(front, rear) - limitOf(scale, 'slip');
      // A slide just past the limit still shows (a quarter of the wall); a big one fills it.
      return {
        h: over > 0 ? clamp01(0.25 + over / 1.2) : 0,
        color: rear >= front ? ORANGE : PURPLE,
      };
    },
    text: (lap, i) =>
      `${(lap.col('slipF')[i] ?? 0).toFixed(2)} / ${(lap.col('slipR')[i] ?? 0).toFixed(2)}`,
    swatch: [PURPLE, ORANGE],
  },
];

export function channel(id: ChannelId): ChannelDef {
  return CHANNELS.find((c) => c.id === id) ?? CHANNELS[0]!;
}
