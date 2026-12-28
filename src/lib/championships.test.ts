import { describe, expect, it } from 'vitest';
import { loadChampionships } from '../../pipeline/config';
import {
  ChampionshipsFile,
  type CustomEvent,
  type CustomEventEntry,
} from '../../pipeline/schema/entities';
import {
  championships,
  classOfPi,
  helpers,
  joinChampionships,
  lapGaps,
  logoOf,
  packTheme,
  pictureOf,
  shared,
} from './championships';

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

describe('cars and tracks written by hand', () => {
  const [cup] = joinChampionships(
    ChampionshipsFile.parse({
      ...file,
      championships: [
        {
          id: 'cup',
          name: 'Cup',
          tagline: L('x'),
          summary: L('x'),
          drivetrain: 'AWD',
          cars: [
            { car: 'a-car', tune: '111222333', livery: '444555666' },
            {
              car: 'b-car',
              tune: '222333444',
              pi: 812,
              tires: 'slick',
              times: { Soni: '1:02.500' },
            },
          ],
          tracks: [{ name: 'Loop', code: '777888999', laps: 5, km: 26.7 }],
        },
      ],
    }),
    [],
  );

  it('make a whole championship without a sheet', () => {
    expect(cup).toMatchObject({
      cars: [
        { carId: 'a-car', tuneCode: '111222333', liveryCode: '444555666', drivetrain: 'AWD' },
        { carId: 'b-car', pi: 812, tires: 'slick', times: [{ track: 'Soni', timeMs: 62_500 }] },
      ],
      routes: [{ carText: 'Loop', tuneCode: '777888999', laps: 5, km: 26.7 }],
    });
    expect(cup!.packs).toHaveLength(1);
  });

  it('are not repeated when the sheet has them too', () => {
    const [joined] = joinChampionships(
      ChampionshipsFile.parse({
        ...file,
        championships: [
          {
            id: 'cup',
            name: 'Cup',
            tagline: L('x'),
            summary: L('x'),
            cars: [
              { car: 'a-car', tune: '111222333' },
              { car: 'b-car', tune: '222333444' },
            ],
          },
        ],
      }),
      [
        {
          id: 'cup',
          sourceId: 'sheet',
          organizer: 'WHD',
          name: 'Cup',
          groups: [{ name: '', entries: [car({ carId: 'a-car', tuneCode: '111222333' })] }],
        },
      ],
    );
    expect(joined!.cars.map((c) => c.carId)).toEqual(['a-car', 'b-car']);
  });

  it('come in groups, in the order written', () => {
    const [joined] = joinChampionships(
      ChampionshipsFile.parse({
        ...file,
        championships: [
          {
            id: 'duel',
            name: 'Duel',
            tagline: L('x'),
            summary: L('x'),
            cars: [
              { group: 'JDM', car: 'a-car', tune: '111222333' },
              { group: 'USDM', car: 'b-car', tune: '222333444' },
              { group: 'JDM', car: 'c-car', tune: '333444555' },
            ],
          },
        ],
      }),
      [],
    );
    expect(joined!.packs.map((p) => [p.name, p.cars.map((c) => c.carId)])).toEqual([
      ['JDM', ['a-car', 'c-car']],
      ['USDM', ['b-car']],
    ]);
  });

  it('can have a tune per body kit', () => {
    const cars = [{ car: 'a-car', kits: [{ name: 'Mugen', tune: '111222333' }] }];
    const [joined] = joinChampionships(
      ChampionshipsFile.parse({
        ...file,
        championships: [{ id: 'kits', name: 'K', tagline: L('x'), summary: L('x'), cars }],
      }),
      [],
    );
    expect(joined!.cars).toMatchObject(cars.map((c) => ({ carId: c.car, kits: c.kits })));
  });

  it('puts one championship apart, with the police rules away from the race rules', () => {
    const apart = championships().list.filter((c) => c.text?.featured);
    expect(apart.map((c) => c.id)).toEqual(['underground-racing-league']);
    expect(apart[0]!.text!.copRules.length).toBeGreaterThan(0);
    expect(logoOf(apart[0]!.id)).toBeDefined();
  });

  it('have no picture unless the file exists', () =>
    expect(pictureOf('cup', 'a-car')).toBeUndefined());
});

describe('data/manual/championships.yaml', () => {
  it('has a picture for every car and track of the rally championship', () => {
    const rally = loadChampionships().championships.find((c) => c.id === 'golden-era-legacy-tour')!;
    const names = [...rally.cars.map((c) => c.car), ...rally.tracks.map((r) => r.code)];
    expect(names.filter((n) => !pictureOf(rally.id, n))).toEqual([]);
  });

  it('has a picture for every Classic Americana car and for most of the JGTC grid', () => {
    const missing = (id: string) =>
      loadChampionships()
        .championships.find((c) => c.id === id)!
        .cars.map((c) => c.car)
        .filter((n) => !pictureOf(id, n));
    expect(missing('classic-americana-series')).toEqual([]);
    expect(missing('jdm-vs-usdm')).toEqual([]);
    expect(missing('fwd-cup')).toEqual([]);
    expect(missing('jgtc-gt500-super-gt')).toEqual(['1990-nissan-12-skyline-gt-r-bnr32-gr-a-jtc']);
  });

  it('is valid and has no repeated id', () => {
    const ids = loadChampionships().championships.map((c) => c.id);
    expect(new Set(ids).size).toBe(ids.length);
  });
});
