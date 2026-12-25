import { describe, expect, it } from 'vitest';
import { loadChampionships } from '../../pipeline/config';
import {
  ChampionshipsFile,
  type CustomEvent,
  type CustomEventEntry,
} from '../../pipeline/schema/entities';
import { classOfPi, helpers, joinChampionships, lapGaps, packTheme, shared } from './championships';

const L = (text: string) => ({ 'pt-br': text, en: text });
const car = (extra: Partial<CustomEventEntry> = {}): CustomEventEntry => ({
  row: 1,
  kind: 'car',
  label: '',
  carText: 'Car',
  carId: null,
  ...extra,
});
const event = (id: string, entries: CustomEventEntry[], kind?: 'tracks'): CustomEvent => ({
  id,
  kind,
  sourceId: 'sheet',
  organizer: 'Host',
  name: `${id} from the sheet`,
  groups: [{ name: 'Tier 1 car pack (Theme)', entries }],
});
const file = ChampionshipsFile.parse({
  organizers: [{ name: 'Host', alsoKnownAs: ['HST'], about: L('x'), links: [] }],
  championships: [
    { id: 'written', name: 'Written', tagline: L('x'), summary: L('x') },
    { id: 'gone', name: 'Gone', tagline: L('x'), summary: L('x'), rules: [L('r')] },
    { id: 'rules', name: 'R', fromSheet: false, tagline: L('x'), summary: L('x'), rules: [L('r')] },
  ],
});

describe('joinChampionships', () => {
  const list = joinChampionships(file, [
    event('new-cup', [car()]),
    event('written', [car(), car({ role: 'cop' }), car({ kind: 'route', tuneCode: '123456789' })]),
    event('some-tracks', [car({ kind: 'route' })], 'tracks'),
  ]);

  it('puts the hand-written ones first, then the new cups of the sheet', () =>
    expect(list.map((c) => [c.id, c.name])).toEqual([
      ['written', 'Written'],
      ['rules', 'R'],
      ['new-cup', 'new-cup from the sheet'],
    ]));

  it('separates racers, police cars and tracks', () => {
    const [written] = list;
    expect([written!.cars.length, written!.cops.length, written!.routes.length]).toEqual([1, 1, 1]);
    expect(written!.packs).toMatchObject([{ id: 'theme', cars: [{}] }]);
  });
});

describe('helpers', () => {
  it('credits the others by how much they made, never the organizer', () => {
    const list = joinChampionships(
      ChampionshipsFile.parse({
        ...file,
        championships: [
          {
            id: 'cup',
            name: 'Cup',
            tagline: L('x'),
            summary: L('x'),
            tuners: { '111222333': 'By Hand' },
          },
        ],
      }),
      [
        event('cup', [
          car({ tunedBy: 'HST' }),
          car({ tunedBy: 'Zed' }),
          car({ tunedBy: 'Zed' }),
          car({ tuneCode: '111222333' }),
          car({ kind: 'route', tunedBy: 'Track Maker' }),
        ]),
      ],
    );
    expect(helpers(file, list)).toEqual({ tunes: ['Zed', 'By Hand'], tracks: ['Track Maker'] });
  });
});

describe('championship facts', () => {
  it('names a pack after its theme', () => {
    expect(packTheme('Bonus Pack! (NFS: MW Pack 1)')).toBe('NFS: MW Pack 1');
    expect(packTheme('Road Tracks - under 15min region')).toBe('Road Tracks - under 15min region');
  });

  it('gives the class of a PI', () =>
    expect([580, 800, 801, 900].map(classOfPi)).toEqual(['B', 'S1', 'S2', 'S2']));

  it('says what every car shares, and the gap only where all of them were timed', () => {
    const cars = [
      car({ tires: 'rally', times: [{ track: 'A', timeMs: 60_000 }] }),
      car({
        tires: 'rally',
        times: [
          { track: 'A', timeMs: 60_360 },
          { track: 'B', timeMs: 1 },
        ],
      }),
    ];
    expect(shared(cars, 'tires')).toBe('rally');
    expect(shared(cars, 'drivetrain')).toBeUndefined();
    expect(lapGaps(cars)).toEqual([{ track: 'A', gapMs: 360 }]);
  });
});

describe('data/manual/championships.yaml', () => {
  it('is valid and has no repeated id', () => {
    const ids = loadChampionships().championships.map((c) => c.id);
    expect(new Set(ids).size).toBe(ids.length);
  });
});
