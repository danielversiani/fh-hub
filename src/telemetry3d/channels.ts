import type { Lap } from './lap';

/** The tabs of the 3D telemetry view, in key order (1–7). */
export type ChannelId = 'pedals' | 'balance' | 'rpm' | 'yaw' | 'tyresF' | 'tyresR' | 'speed';

export type Rgb = readonly [number, number, number];

/** A point of a curtain: its height (0–1 of the curtain) and fill colour. */
export interface Reading {
  h: number;
  color: Rgb;
}

export interface Scale {
  /** Highest speed of the laps shown (km/h), so both laps share the speed scale. */
  maxSpeed: number;
}

export interface ChannelDef {
  id: ChannelId;
  label: { 'pt-br': string; en: string };
  /** What the colours mean, under the tabs. */
  legend: { 'pt-br': string; en: string };
  read(lap: Lap, i: number, scale: Scale): Reading;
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

/** Grip use: green with grip to spare, orange near the limit, red past it (1 = the limit). */
function grip(slip: number): Reading {
  const color = slip >= 1 ? RED : slip >= 0.8 ? ORANGE : GREEN;
  return { h: clamp01(slip / 1.5), color };
}

export const CHANNELS: readonly ChannelDef[] = [
  {
    id: 'pedals',
    label: { 'pt-br': 'Pedais', en: 'Pedals' },
    legend: { 'pt-br': 'verde: acelerador · vermelho: freio', en: 'green: throttle · red: brake' },
    read(lap, i) {
      const throttle = lap.col('throttle')[i] ?? 0;
      const brake = lap.col('brake')[i] ?? 0;
      return brake > throttle ? { h: brake, color: RED } : { h: throttle, color: GREEN };
    },
  },
  {
    id: 'balance',
    label: { 'pt-br': 'Equilíbrio', en: 'Balance' },
    legend: {
      'pt-br': 'roxo: saindo de frente · laranja: saindo de traseira',
      en: 'purple: understeer · orange: oversteer',
    },
    read(lap, i) {
      const v = lap.col('balance')[i] ?? 0;
      return { h: clamp01(Math.abs(v) / 1.2), color: v >= 0 ? ORANGE : PURPLE };
    },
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
  },
  {
    id: 'tyresF',
    label: { 'pt-br': 'Pneus diant.', en: 'Tyres F' },
    legend: {
      'pt-br': 'altura: uso da aderência dos pneus dianteiros · vermelho: passou do limite',
      en: 'height: front tyre grip used · red: past the limit',
    },
    read: (lap, i) => grip(lap.col('slipF')[i] ?? 0),
  },
  {
    id: 'tyresR',
    label: { 'pt-br': 'Pneus tras.', en: 'Tyres R' },
    legend: {
      'pt-br': 'altura: uso da aderência dos pneus traseiros · vermelho: passou do limite',
      en: 'height: rear tyre grip used · red: past the limit',
    },
    read: (lap, i) => grip(lap.col('slipR')[i] ?? 0),
  },
  {
    id: 'speed',
    label: { 'pt-br': 'Velocidade', en: 'Speed' },
    legend: { 'pt-br': 'altura: velocidade', en: 'height: speed' },
    read(lap, i, scale) {
      const share = clamp01((lap.col('speed')[i] ?? 0) / scale.maxSpeed);
      return { h: share, color: mix(TEAL, YELLOW, share) };
    },
  },
];

export function channel(id: ChannelId): ChannelDef {
  return CHANNELS.find((c) => c.id === id) ?? CHANNELS[0]!;
}
