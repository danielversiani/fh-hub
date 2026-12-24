import { describe, expect, it } from 'vitest';
import type { Car, EventPick, PlaylistEvent } from '../../pipeline/schema/entities';
import {
  challengeText,
  driftPicksFromOtherWeeks,
  eventName,
  eventTypeLabel,
  formatReward,
  formatTarget,
  pictureCar,
  quarterGroups,
  requirementText,
  rewardCarName,
  rewardParts,
  shortTypeLabel,
} from './playlist';

const event = (over: Partial<PlaylistEvent>): PlaylistEvent => ({
  id: 'e',
  seasonId: 's07-summer',
  seriesId: 's07',
  type: 'Championship',
  category: 'championship',
  name: 'Test',
  requirementRaw: '',
  requirement: { status: 'parsed', scope: 'any' },
  routeRaw: '',
  routes: [],
  surface: null,
  row: 1,
  ...over,
});

describe('playlist texts in Portuguese', () => {
  it('names event types and car types in Portuguese', () => {
    expect(eventTypeLabel('pt-br', 'PR Stunt - Speed Trap')).toBe('Acrobacia de RP · Radar');
    expect(eventTypeLabel('en', 'PR Stunt - Speed Trap')).toBe('PR Stunt · Speed Trap');
    const req = (scopeLabel: string) =>
      requirementText(
        'pt-br',
        event({ requirement: { status: 'parsed', scope: 'car-type', scopeLabel } }),
      );
    expect(req('Retro Hot Hatch')).toBe('Hot hatch retrô');
    expect(req('1980s Total Rally')).toBe('Anos 1980 · Rali (todos)');
    expect(req('Unknown Type')).toBe('Unknown Type');
  });

  it('translates rewards and reward rows', () => {
    expect(formatReward('pt-br', 'Super Wheelspin')).toBe('Superroleta');
    expect(formatReward('pt-br', 'Car Horn: Halo Theme')).toBe('Buzina: Halo Theme');
    expect(formatReward('pt-br', 'Car: 2009 Ferrari 458 Italia')).toBe('2009 Ferrari 458 Italia');
    expect(eventName('pt-br', event({ name: 'Season Reward 2' }))).toBe(
      'Recompensa da temporada 2',
    );
  });

  it('shows PR stunt goals in metric units in Portuguese', () => {
    expect(
      formatTarget('pt-br', { kind: 'speed', value: 110, unit: 'mph', raw: '110.0 mph' }),
    ).toBe('177 km/h (110 mph)');
    expect(
      formatTarget('pt-br', { kind: 'distance', value: 698.8, unit: 'ft', raw: '698.8 feet' }),
    ).toBe('213 m');
    expect(formatTarget('en', { kind: 'speed', value: 110, unit: 'mph', raw: '110.0 mph' })).toBe(
      '110.0 mph',
    );
  });
});

describe('event cards', () => {
  it('titles the card with the last part of the type', () => {
    expect(shortTypeLabel('pt-br', 'PR Stunt - Speed Trap')).toBe('Radar');
    expect(shortTypeLabel('en', 'Horizon Life - The Trial')).toBe('The Trial');
    expect(shortTypeLabel('pt-br', 'Championship')).toBe('Campeonato');
  });

  it('splits the reward into tag, text and money', () => {
    expect(rewardParts('pt-br', 'Credits: 150000')).toEqual({ text: '150.000', credits: true });
    expect(rewardParts('pt-br', 'Car Horn: Halo Theme')).toEqual({
      tag: 'Buzina',
      text: 'Halo Theme',
      credits: false,
    });
    expect(rewardParts('en', 'Car: 2009 Ferrari 458 Italia')).toEqual({
      text: '2009 Ferrari 458 Italia',
      credits: false,
    });
    expect(rewardParts('en', undefined)).toBeUndefined();
    expect(rewardCarName('Car: 2009 Ferrari 458 Italia')).toBe('2009 Ferrari 458 Italia');
    expect(rewardCarName('Wheelspin')).toBeUndefined();
  });

  it('writes a points threshold in the language of the page', () => {
    expect(challengeText('pt-br', event({ requirementRaw: '1600 points' }))).toBe('1.600 pontos');
  });

  it('writes a time goal in the language of the page', () => {
    const target = { kind: 'time', value: 38, unit: 's', raw: '38 seconds' } as const;
    expect(formatTarget('pt-br', target)).toBe('38 segundos');
    expect(formatTarget('pt-br', { ...target, value: 77, raw: '1:17.000' })).toBe('1:17.000');
  });

  it('puts a lone event beside the next kind when that one has three', () => {
    const groups = (championship: number, singles: string[], stunts: number) => [
      { category: 'championship', count: championship },
      { category: 'trial', count: 1 },
      ...singles.map((category) => ({ category, count: 1 })),
      { category: 'pr-stunt', count: stunts },
    ];
    const three = ['weekly-challenge', 'rivals', 'horizon-life'];
    expect([...quarterGroups(groups(2, three, 3))]).toEqual(['horizon-life', 'pr-stunt']);
    expect(quarterGroups(groups(2, three.slice(1), 3)).size).toBe(0);
    expect(quarterGroups(groups(3, three, 3)).size).toBe(0);
    expect(quarterGroups(groups(2, three, 4)).size).toBe(0);
  });
});

describe('the car in an event card', () => {
  const car = (id: string, image: string | undefined = `/${id}.png`) =>
    [id, { id, displayName: id, image } as Car] as const;
  const cars = new Map([
    car('mustang'),
    car('beat'),
    car('silvia'),
    ['plain', { id: 'plain' } as Car],
  ]);
  const only = (...carIds: string[]) =>
    event({ requirement: { status: 'parsed', scope: 'make', carIds } });

  it('shows the required car, or the first recommended one the event accepts', () => {
    expect(pictureCar(only('beat'), ['silvia'], cars)).toMatchObject({
      name: 'beat',
      required: true,
    });
    expect(pictureCar(only('beat', 'silvia'), ['mustang', 'plain', 'silvia'], cars)).toMatchObject({
      name: 'silvia',
      required: false,
    });
  });

  it('shows no car when none is known to be accepted', () => {
    expect(pictureCar(only('beat', 'silvia'), ['mustang'], cars)).toBeUndefined();
    expect(pictureCar(event({}), [], cars)).toBeUndefined();
  });

  it('borrows drift picks of other weeks only when class and car fit', () => {
    const drift = (id: string, seasonId: string, carClass: 'A' | 'B', carIds?: string[]) =>
      event({
        id,
        seasonId,
        discipline: 'drift',
        requirement: { status: 'parsed', scope: 'country', class: carClass, carIds },
      });
    const pick = (eventId: string, seasonId: string, carId: string, row = 1): EventPick => ({
      eventId,
      seasonId,
      sourceId: 'logikj-playlist',
      carId,
      row,
    });
    const now = drift('now', 's08-spring', 'B', ['beat', 'silvia']);
    const events = [
      now,
      drift('old', 's04-summer', 'B'),
      drift('new', 's06-autumn', 'B'),
      drift('other-class', 's07-summer', 'A'),
      event({ id: 'race', requirement: { status: 'parsed', scope: 'any', class: 'B' } }),
    ];
    const picks = [
      pick('old', 's04-summer', 'beat'),
      pick('old', 's04-summer', 'silvia', 2),
      pick('new', 's06-autumn', 'silvia'),
      pick('new', 's06-autumn', 'mustang', 2),
      pick('other-class', 's07-summer', 'beat'),
      pick('race', 's07-summer', 'beat'),
    ];
    expect(
      driftPicksFromOtherWeeks(now, events, picks).map((p) => `${p.eventId} ${p.carId}`),
    ).toEqual(['new silvia', 'old beat']);
    expect(driftPicksFromOtherWeeks(event({}), events, picks)).toEqual([]);
  });

  it('names the country an event asks for', () => {
    const japan = event({
      requirement: { status: 'parsed', scope: 'country', scopeLabel: 'Japan' },
    });
    expect(requirementText('pt-br', japan)).toBe('País: Japão');
    expect(requirementText('en', japan)).toBe('Country: Japan');
  });
});
