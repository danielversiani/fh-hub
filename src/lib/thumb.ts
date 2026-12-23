/**
 * Car photos come from the Forza Wiki as "scale-to-width-down/480" thumbnails (ADR-0013). Lists
 * show them small, so they can ask for a narrower copy and save most of the bytes on phones
 * (2026-12-18 UX pass, item S8). Any other address is returned unchanged.
 */
export type ThumbWidth = 240 | 320 | 480;

export function thumbUrl(url: string, width: ThumbWidth): string {
  return url.replace(/\/scale-to-width-down\/\d+(?=\/|\?|$)/, `/scale-to-width-down/${width}`);
}
