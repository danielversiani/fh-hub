import { describe, expect, it } from 'vitest';
import { thumbUrl } from './thumb';

const wiki =
  'https://static.wikia.nocookie.net/forzamotorsport/images/0/0f/FH6_Car.png/revision/latest/scale-to-width-down/480?cb=2026051617';

describe('thumbUrl', () => {
  it('asks the wiki for a narrower thumbnail', () => {
    expect(thumbUrl(wiki, 320)).toBe(wiki.replace('/480?', '/320?'));
  });

  it('keeps the width when it already matches', () => {
    expect(thumbUrl(wiki, 480)).toBe(wiki);
  });

  it('works without a query string', () => {
    const bare = wiki.split('?')[0]!;
    expect(thumbUrl(bare, 240)).toBe(bare.replace('/480', '/240'));
  });

  it('leaves other addresses alone', () => {
    expect(thumbUrl('/cars/photo.png', 320)).toBe('/cars/photo.png');
  });
});
