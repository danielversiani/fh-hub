/**
 * The app page's pictures (public/app/shots/<locale>/<id>.webp) and their sizes, so the page can
 * reserve their space. Made by hand from the app's own --preview shots; rebuild both together.
 */
export const APP_SHOTS = {
  'pt-br': {
    analysis: {
      w: 1379,
      h: 804,
    },
    share: {
      w: 1600,
      h: 1126,
    },
    pad: {
      w: 1600,
      h: 1126,
    },
    obs: {
      w: 768,
      h: 161,
    },
    home: {
      w: 1600,
      h: 1126,
    },
  },
  en: {
    analysis: {
      w: 1379,
      h: 804,
    },
    share: {
      w: 1600,
      h: 1126,
    },
    pad: {
      w: 1600,
      h: 1126,
    },
    obs: {
      w: 768,
      h: 161,
    },
    home: {
      w: 1600,
      h: 1126,
    },
  },
} as const;

export type AppShotId = keyof (typeof APP_SHOTS)['pt-br'];

/**
 * Short muted loops cut from the owner's own recordings of the game (ADR-0010, update of
 * 2026-12-05): public/app/clips/<id>.mp4 and a <id>.webp poster, 1280×720, the same in both
 * languages (the game and the app were in English). app/README.md says where each one comes from.
 */
export const APP_CLIPS = [
  'hero',
  'delta',
  'ghost',
  'speedo',
  'inputs',
  'tunes',
  'races',
  'custom',
] as const;

export type AppClipId = (typeof APP_CLIPS)[number];

export const APP_CLIP_SIZE = { w: 1280, h: 720 } as const;
