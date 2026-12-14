import { describe, expect, it } from 'vitest';
import { findHeader, HeaderMismatchError, withoutEnglishGloss } from './table';

const context = { sourceId: 'test', tab: 'tab' };

describe('withoutEnglishGloss', () => {
  it('drops an English translation after a Chinese column title', () => {
    expect(withoutEnglishGloss('制造商 Manufacturer')).toBe('制造商');
    expect(withoutEnglishGloss('车辆型号 Model')).toBe('车辆型号');
    expect(withoutEnglishGloss('调校师 Tuner')).toBe('调校师');
  });
  it('leaves plain Chinese and Latin-only labels alone', () => {
    expect(withoutEnglishGloss('竞争力')).toBe('竞争力');
    expect(withoutEnglishGloss('Tuned By')).toBe('Tuned By');
    expect(withoutEnglishGloss('Tune Name')).toBe('Tune Name');
  });
});

describe('findHeader', () => {
  // Noa Miyako's header row since 2026-12-07: some titles in Chinese only, some with English.
  const rows = [
    ['S1 800 公路街头 Road Street', '', ''],
    ['竞争力', '制造商 Manufacturer', '车辆型号 Model', '调校师 Tuner', '', '备注'],
    ['Meta', 'McLaren 迈凯伦', '2025 Mclaren W1', 'ESV Birdy', 'WIL Eclipse', '白川 54.2'],
  ];
  const expected = ['竞争力', '制造商', '车辆型号', '调校师', '备注'] as const;

  it('matches the Chinese titles followed by English when asked to', () =>
    expect(findHeader(rows, expected, context, { englishGloss: true })).toEqual({
      index: 1,
      col: { 竞争力: 0, 制造商: 1, 车辆型号: 2, 调校师: 3, 备注: 5 },
    }));
  it('still requires exact titles by default', () =>
    expect(() => findHeader(rows, expected, context)).toThrow(HeaderMismatchError));
  it('still matches the old Chinese-only titles', () =>
    expect(
      findHeader([['竞争力', '制造商', '车辆型号', '调校师', '', '备注']], expected, context, {
        englishGloss: true,
      }).col['调校师'],
    ).toBe(3));
});
