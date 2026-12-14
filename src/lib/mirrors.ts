import type { Mirror, MirrorCell } from '../../pipeline/schema/entities';
import { tMaybe, type Locale } from '../i18n';

/** Name of a mirrored table in the Meta submenu (ADR-0037). */
export const mirrorLabel = (locale: Locale, m: Pick<Mirror, 'sourceId' | 'author' | 'name'>) =>
  tMaybe(locale, `mirror.label.${m.sourceId}`, m.author ?? m.name);

/** A mirrored cell in the page's language. */
export const cellText = (locale: Locale, cell: MirrorCell | undefined): string =>
  cell === undefined ? '' : typeof cell === 'string' ? cell : cell[locale];

/** A cell that is a plain web address (a profile link in an introduction tab). */
export const isUrl = (text: string): boolean => /^https?:\/\/\S+$/.test(text);

/** What a link cell shows: the site it leads to ("space.bilibili.com"), not the whole address. */
export const linkLabel = (url: string): string => {
  try {
    return new URL(url).hostname.replace(/^www\./, '');
  } catch {
    return url;
  }
};

/** "2026-12-14" in the page's language, as a date only. */
export const formatDay = (locale: Locale, day: string | undefined): string =>
  day
    ? new Intl.DateTimeFormat(locale === 'en' ? 'en' : 'pt-BR', {
        dateStyle: 'long',
        timeZone: 'UTC',
      }).format(new Date(`${day.slice(0, 10)}T12:00:00Z`))
    : '';
