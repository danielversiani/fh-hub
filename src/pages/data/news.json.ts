import type { APIRoute } from 'astro';
import { buildBrowseData } from '../../lib/browse';
import { buildNews, type NewsChip, type NewsItem } from '../../lib/news';

/**
 * The home page's updates of the reference lists, for the Windows app's home (ADR-0025, item 4):
 * the same updates, already without pending sources and opted-out tuners, as one plain list per
 * source (newest first, with the earlier changes of a car too). Built with the site.
 */
export const GET: APIRoute = () => {
  const today = new Date().toISOString().slice(0, 10);
  const browse = buildBrowseData();
  const carNames = new Map(browse.cars.map((c) => [c.id, c.name]));
  const tunes = new Map(browse.tunes.map((tune) => [tune.id, tune]));
  const chip = (c: NewsChip | undefined) => (c ? { label: c.label, tier: c.tier ?? null } : null);
  const item = (n: NewsItem) => {
    const tune = n.tuneId ? tunes.get(n.tuneId) : undefined;
    return {
      date: n.date,
      kind: n.kind,
      car: n.carId,
      carName: carNames.get(n.carId) ?? n.carId,
      cls: n.cls,
      surface: n.surface,
      before: chip(n.before),
      after: chip(n.after),
      tuners: n.tuners ?? tune?.tunerName ?? null,
      code: tune?.code ?? null,
    };
  };
  const sources = buildNews(today).map((b) => ({
    id: b.id,
    name: b.title,
    url: b.url,
    checkedAt: b.checkedAt ?? null,
    items: [...b.items, ...b.history]
      .sort((x, y) => y.date.localeCompare(x.date) || y.magnitude - x.magnitude)
      .map(item),
  }));
  return new Response(JSON.stringify({ generatedAt: new Date().toISOString(), sources }), {
    headers: { 'content-type': 'application/json; charset=utf-8' },
  });
};
