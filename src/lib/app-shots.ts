/**
 * The app page's pictures (public/app/shots/<locale>/<id>.webp) and their sizes, so the page can
 * reserve their space. Made by hand from the app's own --preview shots; rebuild both together.
 */
export const APP_SHOTS = {
  'pt-br': {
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
 * Short muted loops cut from the owner's own recordings (public/app/clips/<id>.mp4 and a <id>.webp
 * poster, 1280×720): of the game (ADR-0010, update of 2026-12-05) and, for APP_CLIPS_IN_APP, of the
 * app's own window. Those in APP_CLIPS_WITH_TEXT carry a short sentence, so they have one file per
 * language (<id>.<locale>.mp4). app/README.md says where each one comes from.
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
  'analysis',
] as const;

export type AppClipId = (typeof APP_CLIPS)[number];

/** Clips recorded in the app rather than in the game: their caption says "No app", like the pictures. */
export const APP_CLIPS_IN_APP: readonly AppClipId[] = ['analysis'];

/** Clips with a sentence on the picture: one file per language. */
export const APP_CLIPS_WITH_TEXT: readonly AppClipId[] = [
  'hero',
  'delta',
  'ghost',
  'speedo',
  'inputs',
  'races',
];

export const APP_CLIP_SIZE = { w: 1280, h: 720 } as const;
