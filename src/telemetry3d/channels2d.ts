import type { Lap } from './lap';

/**
 * The 2D telemetry under the 3D view (the owner, 2026-12-03: "várias opções de telemetria 2d que o
 * jogo manda no data-out e que podem ser úteis pra quem é realmente nerd da telemetria"): 30 of the
 * game's Data Out readings, in four groups, each drawn as a strip of the last seconds while the lap
 * plays. They are the columns the app records with each lap (RecordedLap.cs; the ones after
 * "balance" since 2026-12-03, so older laps do not have them).
 */

export type Group2D = 'driver' | 'engine' | 'chassis' | 'tyres';

export const GROUPS_2D: readonly { id: Group2D; label: { 'pt-br': string; en: string } }[] = [
  { id: 'driver', label: { 'pt-br': 'Piloto', en: 'Driver' } },
  { id: 'engine', label: { 'pt-br': 'Motor', en: 'Engine' } },
  { id: 'chassis', label: { 'pt-br': 'Chassi', en: 'Chassis' } },
  { id: 'tyres', label: { 'pt-br': 'Pneus e suspensão', en: 'Tyres and suspension' } },
];

export interface Channel2D {
  id: string;
  group: Group2D;
  label: { 'pt-br': string; en: string };
  /** The lap's columns this reading needs: a lap without them says so instead of a flat line. */
  needs: readonly string[];
  value(lap: Lap, i: number): number;
  /** The strip's bottom and top; null = the lowest and highest of the laps shown. */
  range: readonly [number, number] | null;
  format(v: number): string;
}

const DEG = 180 / Math.PI;
const at = (lap: Lap, name: string, i: number) => lap.col(name)[i] ?? 0;
const pct = (v: number) => `${Math.round(v * 100)}%`;
const fixed = (digits: number, unit: string) => (v: number) => `${v.toFixed(digits)}${unit}`;

function one(
  id: string,
  group: Group2D,
  pt: string,
  en: string,
  column: string,
  range: readonly [number, number] | null,
  format: (v: number) => string,
  factor = 1,
): Channel2D {
  return {
    id,
    group,
    label: { 'pt-br': pt, en },
    needs: [column],
    value: (lap, i) => at(lap, column, i) * factor,
    range,
    format,
  };
}

export const CHANNELS_2D: readonly Channel2D[] = [
  // The driver's hands and feet.
  one('throttle', 'driver', 'Acelerador', 'Throttle', 'throttle', [0, 1], pct),
  one('brake', 'driver', 'Freio', 'Brake', 'brake', [0, 1], pct),
  one('clutch', 'driver', 'Embreagem', 'Clutch', 'clutch', [0, 1], pct),
  one('handbrake', 'driver', 'Freio de mão', 'Handbrake', 'handbrake', [0, 1], pct),
  one('steer', 'driver', 'Volante', 'Steering', 'steer', [-1, 1], pct),
  one('gear', 'driver', 'Marcha', 'Gear', 'gear', null, (v) =>
    v === 0 ? 'R' : String(Math.round(v)),
  ),
  // The engine.
  one('speed', 'engine', 'Velocidade', 'Speed', 'speed', null, fixed(0, ' km/h')),
  one('rpm', 'engine', 'Giro', 'RPM', 'rpm', null, fixed(0, ' rpm')),
  one('power', 'engine', 'Potência', 'Power', 'power', null, fixed(0, ' kW')),
  one('torque', 'engine', 'Torque', 'Torque', 'torque', null, fixed(0, ' N·m')),
  one('boost', 'engine', 'Pressão do turbo', 'Boost', 'boost', null, fixed(1, ' psi')),
  one('fuel', 'engine', 'Combustível', 'Fuel', 'fuel', [0, 1], pct),
  // How the car moves.
  one('accLat', 'chassis', 'Aceleração lateral', 'Lateral g', 'accLat', null, fixed(2, ' g')),
  one(
    'accLong',
    'chassis',
    'Aceleração longitudinal',
    'Longitudinal g',
    'accLong',
    null,
    fixed(2, ' g'),
  ),
  one('yawRate', 'chassis', 'Guinada', 'Yaw rate', 'yawRate', null, fixed(0, '°/s'), DEG),
  one('pitch', 'chassis', 'Arfagem (nariz)', 'Pitch', 'pitch', null, fixed(1, '°'), DEG),
  one('roll', 'chassis', 'Rolagem', 'Roll', 'roll', null, fixed(1, '°'), DEG),
  one('balance', 'chassis', 'Equilíbrio', 'Balance', 'balance', null, fixed(2, '')),
  // The tyres and the suspension.
  one(
    'slipF',
    'tyres',
    'Aderência usada, frente',
    'Grip used, front',
    'slipF',
    [0, 2],
    fixed(2, ''),
  ),
  one(
    'slipR',
    'tyres',
    'Aderência usada, traseira',
    'Grip used, rear',
    'slipR',
    [0, 2],
    fixed(2, ''),
  ),
  one('tempFL', 'tyres', 'Temperatura DE', 'Temperature FL', 'tempFL', null, fixed(0, ' °C')),
  one('tempFR', 'tyres', 'Temperatura DD', 'Temperature FR', 'tempFR', null, fixed(0, ' °C')),
  one('tempRL', 'tyres', 'Temperatura TE', 'Temperature RL', 'tempRL', null, fixed(0, ' °C')),
  one('tempRR', 'tyres', 'Temperatura TD', 'Temperature RR', 'tempRR', null, fixed(0, ' °C')),
  one('suspFL', 'tyres', 'Suspensão DE', 'Suspension FL', 'suspFL', [0, 1], pct),
  one('suspFR', 'tyres', 'Suspensão DD', 'Suspension FR', 'suspFR', [0, 1], pct),
  one('suspRL', 'tyres', 'Suspensão TE', 'Suspension RL', 'suspRL', [0, 1], pct),
  one('suspRR', 'tyres', 'Suspensão TD', 'Suspension RR', 'suspRR', [0, 1], pct),
  one(
    'angleF',
    'tyres',
    'Ângulo de deriva, frente',
    'Slip angle, front',
    'angleF',
    null,
    fixed(1, '°'),
    DEG,
  ),
  one(
    'angleR',
    'tyres',
    'Ângulo de deriva, traseira',
    'Slip angle, rear',
    'angleR',
    null,
    fixed(1, '°'),
    DEG,
  ),
];

export function channel2D(id: string): Channel2D | undefined {
  return CHANNELS_2D.find((c) => c.id === id);
}

/** The lap has every column the reading needs (laps recorded before 2026-12-03 lack most). */
export function recorded(def: Channel2D, lap: Lap): boolean {
  return def.needs.every((n) => lap.raw.Channels.includes(n));
}
