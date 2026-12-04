import { describe, expect, it } from 'vitest';
import { downloadNewestNumbered, forzaPayloadUrl } from '../fetchers';
import { HttpError } from '../lib/http';
import { datedNear, parseSeasonLine } from './forza-series';

describe('forza.net series article (ADR-0027)', () => {
  it('reads the season lines as forza.net writes them', () => {
    expect(
      parseSeasonLine(
        "Earn 15 PTS during the Summer season on the 'Horizon Holidays’ Festival Playlist Series. Available from December 3 – December 10. ",
      ),
    ).toEqual({
      season: 'summer',
      seriesName: 'Horizon Holidays',
      from: 'December 3',
      to: 'December 10',
    });
    // Older articles: straight quotes, "Season", a hyphen, markdown italics.
    expect(
      parseSeasonLine(
        "_Earn 15 PTS during the Spring Season on the 'City Life' Festival Playlist Series. Available from November 26 - December 3._",
      ),
    ).toMatchObject({ season: 'spring', seriesName: 'City Life', to: 'December 3' });
    // The series-wide line names no season.
    expect(
      parseSeasonLine(
        "Earn 60 PTS during the 'Horizon Holidays’ Festival Playlist Series. Available from December 3 – December 31.",
      ),
    ).toBeUndefined();
  });

  it('places the dates in the right year', () => {
    expect(datedNear('December 3', '2026-11-30T17:53:02Z')).toBe('2026-12-03');
    // Published in late December for a season in January.
    expect(datedNear('January 7', '2026-12-28T10:00:00Z')).toBe('2027-01-07');
    expect(datedNear('Smarch 3', '2026-11-30T17:53:02Z')).toBeUndefined();
  });

  it('walks up to the newest series article without network', async () => {
    const published = new Set([7, 8]);
    const asked: string[] = [];
    const fetch = async (url: string) => {
      asked.push(url);
      const n = Number(/series-(\d+)\//.exec(url)?.[1]);
      if (!published.has(n)) throw new HttpError(404, url);
      return Buffer.from(String(n));
    };
    const bytes = await downloadNewestNumbered('news/forza-horizon-6-series-{n}', 7, fetch);
    expect(bytes.toString()).toBe('8');
    expect(asked).toEqual(
      [7, 8, 9].map((n) => forzaPayloadUrl(`news/forza-horizon-6-series-${n}`)),
    );
    await expect(
      downloadNewestNumbered('news/forza-horizon-6-series-{n}', 9, fetch),
    ).rejects.toThrow(/no page/);
  });
});
