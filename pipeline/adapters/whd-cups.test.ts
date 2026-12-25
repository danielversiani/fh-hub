import { describe, expect, it } from 'vitest';
import { fixtureOutput } from '../testing';
import { readCups, readTracks } from './whd-cups';

const out = await fixtureOutput('whd-cups');

/** A row of the cups tab: two empty columns, then the car, its code and the rest. */
const row = (...cells: string[]) => ['', '', ...cells];

describe('whd-cups (sample of the sheet)', () => {
  it('keeps only the cups whose cars all have a tune code, plus the tracks', () => {
    expect(out.customEvents.length).toBeGreaterThan(1);
    for (const event of out.customEvents) {
      for (const entry of event.groups.flatMap((g) => g.entries)) {
        expect(entry.tuneCode).toMatch(/^\d{3} \d{3} \d{3}$/);
      }
    }
    expect(out.customEvents.at(-1)).toMatchObject({ id: 'whd-custom-tracks', kind: 'tracks' });
  });
});

describe('readCups', () => {
  const cups = readCups(
    [
      row('Ready Cup'),
      row('Car/Tune Code', '', 'PI', "Lat G's", 'Tires', 'LIC Time', 'Ito Half Mile', ''),
      row(
        'Car A',
        '111 222 333',
        '823',
        '1.64/120mph',
        'Rally',
        '1:17.665',
        '15.682 @ 176',
        'DONE',
      ),
      row('Car B', '444 555 666', '820', '1.69/120mph', 'Rally', '', '', 'internal note'),
      row(''),
      row('Cup in progress'),
      row('Car/Tune', '', 'Track/Code'),
      row('Car C', '777 888 999'),
      row('Car D', ''),
    ],
    'Host',
  );

  it('leaves a cup out while one of its cars has no code', () =>
    expect(cups.map((c) => c.id)).toEqual(['ready-cup']));

  it('reads PI, tires and lap times by column title, and never the notes', () => {
    expect(cups[0]!.groups[0]!.entries[0]).toMatchObject({
      row: 3,
      tuneCode: '111 222 333',
      pi: '823',
      tires: 'Rally',
      times: [
        { track: 'Legend Island', time: '1:17.665' },
        { track: 'Ito Half Mile', time: '15.682' },
      ],
    });
    expect(JSON.stringify(cups)).not.toContain('internal note');
  });
});

describe('readTracks', () => {
  it('reads the blocks side by side and moves the length out of the name', () => {
    const groups = readTracks([
      ['', 'Road Tracks', '', '', '', 'Offroad Tracks'],
      ['', 'Track', 'Share Code', 'Location', '', 'Track', 'Share Code', 'Location'],
      ['', 'Park Circuit (5lp)', '111 222 333', 'Japan', '', 'Sunset Rally (64km)', '444 555 666'],
      ['', 'No code yet', '', '', '', '', ''],
    ]);
    expect(groups).toMatchObject([
      { name: 'Road Tracks', entries: [{ row: 3, car: { text: 'Park Circuit' }, laps: '5' }] },
      { name: 'Offroad Tracks', entries: [{ row: 3, car: { text: 'Sunset Rally' }, km: '64' }] },
    ]);
  });
});
