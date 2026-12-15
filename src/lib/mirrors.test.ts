import { describe, expect, it } from 'vitest';
import type { MirrorTab } from '../../pipeline/schema/entities';
import { cellLook, columnKinds, rowViews, SURFACE_COLORS } from './mirrors';
import { CLASS_COLORS, DIFFICULTY_COLORS, TIER_COLORS } from './ui';

const col = (en: string, pt = en) => ({ en, 'pt-br': pt });

describe('mirror reading aids', () => {
  it('knows a column by its English title', () => {
    expect(
      columnKinds([col('Tier'), col('Car'), 'Terrain', col('Difficulty', 'Dificuldade'), 'Notes']),
    ).toEqual(['tier', undefined, 'surface', 'difficulty', undefined]);
  });

  it('colours values as written, in Portuguese or English', () => {
    expect(cellLook('class', 'S1-Class')).toEqual({ look: 'fill', color: CLASS_COLORS.S1 });
    expect(cellLook('class', 'A 700')).toEqual({ look: 'fill', color: CLASS_COLORS.A });
    expect(cellLook('tier', 'Meta+')?.color).toBe(TIER_COLORS['meta-plus']);
    expect(cellLook('tier', 'Meta < 59.5')?.color).toBe(TIER_COLORS.meta);
    expect(cellLook('difficulty', 'Muito difícil')?.color).toBe(DIFFICULTY_COLORS.death);
    expect(cellLook('difficulty', 'Very Easy')?.color).toBe(DIFFICULTY_COLORS['very-easy']);
    expect(cellLook('difficulty', 'BrainAFK')?.color).toBe(DIFFICULTY_COLORS['brain-afk']);
    expect(cellLook('surface', 'Asfalto e rua')).toEqual({
      look: 'line',
      color: SURFACE_COLORS.road,
    });
    expect(cellLook('surface', 'CC')?.color).toBe(SURFACE_COLORS.cross);
    expect(cellLook('surface', 'Dirt/CC')?.color).toBe(SURFACE_COLORS.dirt);
    expect(cellLook('drivetrain', 'RWD')?.look).toBe('text');
    expect(cellLook('lap', '0:59.227')).toEqual({ look: 'mono' });
  });

  it('leaves other text plain', () => {
    expect(cellLook('difficulty', 'Tricky to drive')).toBeUndefined();
    expect(cellLook('drivetrain', 'AWD swap')).toBeUndefined();
    expect(cellLook(undefined, 'Meta')).toBeUndefined();
    expect(cellLook('tier', 'Meta\nT1')).toBeUndefined();
  });

  it('numbers the tunes, carries the tier bar and shades each car with its extra rows', () => {
    const tab: MirrorTab = {
      id: 'a',
      name: '',
      title: col('A'),
      kind: 'table',
      columns: [col('Tier'), col('Car'), col('Tuner')],
      carColumn: 1,
      untranslated: 0,
      rows: [
        { cells: ['Meta', 'Car 1', 'Ann'] },
        { cells: ['', '', 'Bob'] },
        { cells: ['', 'Car 2', 'Cid'] },
        { cells: ['T1', 'Car 3', 'Dan'] },
        { cells: ['Not rated', '', ''] },
        { cells: ['Tier list'], heading: true },
        { cells: ['', '', ''] },
      ],
    };
    const views = rowViews(tab, columnKinds(tab.columns));
    expect(views.map((v) => v.number)).toEqual([1, 2, 3, 4, undefined, undefined, undefined]);
    expect(views.map((v) => v.band)).toEqual([
      TIER_COLORS.meta,
      TIER_COLORS.meta,
      TIER_COLORS.meta,
      TIER_COLORS.t1,
      undefined,
      undefined,
      undefined,
    ]);
    expect(views.slice(0, 4).map((v) => v.shaded)).toEqual([false, false, true, false]);
  });

  it('does not number tabs without tunes', () => {
    const tab: MirrorTab = {
      id: 'b',
      name: '',
      title: col('B'),
      kind: 'table',
      columns: [col('Event'), col('Reward')],
      untranslated: 0,
      rows: [{ cells: ['Race', '100,000 CR'] }],
    };
    expect(rowViews(tab, columnKinds(tab.columns))[0]?.number).toBeUndefined();
  });
});
