import { slugify } from '../../pipeline/lib/text';
import type { EventPick, PlaylistEvent, Suggestion } from '../../pipeline/schema/entities';
import { loadEventPicks, loadEvents, loadSeasons, loadSuggestions, maps } from './data';
import { driftPicksFromOtherWeeks, pictureCar, rewardCarName } from './playlist';

/**
 * Who recommends which car for each event, and the car that goes in its card. Shared by the
 * playlist page and the home page, so both always show the same car.
 *
 * @param events the events on the page
 * @param weeks the files they come from: the season's id, plus the series' for the live week
 */
export function eventCars(events: readonly PlaylistEvent[], weeks: readonly string[]) {
  const { cars } = maps();

  // Community picks per event, grouped by who recommends them (ADR-0020).
  const sheetPicks = new Map<string, Map<string, EventPick[]>>();
  for (const p of weeks.flatMap(loadEventPicks)) {
    const bySource = sheetPicks.get(p.eventId) ?? new Map<string, EventPick[]>();
    bySource.set(p.sourceId, [...(bySource.get(p.sourceId) ?? []), p]);
    sheetPicks.set(p.eventId, bySource);
  }

  // Drift events nobody has filled in yet: drift tunes recommended in other weeks that fit.
  const everyWeek = [...new Set(loadSeasons().flatMap((s) => [s.id, s.seriesId]))];
  const allEvents = everyWeek.flatMap(loadEvents);
  const allPicks = everyWeek.flatMap(loadEventPicks);
  const otherWeeks = new Map(
    events
      .filter((e) => !sheetPicks.has(e.id))
      .map((e) => [e.id, driftPicksFromOtherWeeks(e, allEvents, allPicks)] as const)
      .filter(([, list]) => list.length > 0),
  );

  // The site's own suggestions.
  const picks = new Map<string, Suggestion[]>();
  for (const s of weeks.flatMap(loadSuggestions)) {
    picks.set(s.eventId, [...(picks.get(s.eventId) ?? []), s]);
  }

  /** The car in an event's picture (see pictureCar in lib/playlist). */
  const photoOf = (event: PlaylistEvent) =>
    pictureCar(
      event,
      [
        ...[...(sheetPicks.get(event.id)?.values() ?? [])].flat(),
        ...(otherWeeks.get(event.id) ?? []),
        ...(picks.get(event.id) ?? []),
      ].map((p) => p.carId),
      cars,
    );

  const carByName = new Map([...cars.values()].map((c) => [slugify(c.displayName), c]));
  /** The car an event gives as its reward, when the roster has it. */
  const rewardCar = (event: PlaylistEvent) => {
    const name = rewardCarName(event.reward);
    return name ? carByName.get(slugify(name)) : undefined;
  };

  return { sheetPicks, otherWeeks, picks, photoOf, rewardCar };
}
