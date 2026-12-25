import { describe, expect, it } from 'vitest';
import { copCars } from './whd-url';

describe('copCars (Underground Racing League)', () => {
  it('reads the police cars beside the event routes', () =>
    expect(
      copCars([
        [
          '',
          'Difficulty',
          'Track List/Share Codes',
          '',
          '',
          'Creator',
          '',
          '',
          'Cop Car/Tune Codes',
        ],
        [
          '',
          '',
          'Sprint',
          '799 669 583',
          '',
          'Someone',
          '',
          '',
          'Time Attack R32',
          '',
          '244 572 236',
        ],
        ['', '', 'Circuit', '103 672 581', '', 'Someone', '', '', '', '', ''],
      ]),
    ).toEqual([
      {
        row: 2,
        kind: 'car',
        role: 'cop',
        label: '',
        car: { text: 'Time Attack R32' },
        tuneCode: '244 572 236',
      },
    ]));

  it('finds none when the block is not there', () => expect(copCars([['Sprint']])).toEqual([]));
});
