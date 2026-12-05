/**
 * The app page's pictures (public/app/shots/<locale>/<id>.webp) and their sizes, so the page can
 * reserve their space. Made by hand from the app's own --preview shots; rebuild both together.
 */
export const APP_SHOTS = {
  'pt-br': {
    hero: {
      w: 1600,
      h: 900,
    },
    delta: {
      w: 826,
      h: 218,
    },
    ghost: {
      w: 1600,
      h: 606,
    },
    speedo: {
      w: 1440,
      h: 1552,
    },
    inputs: {
      w: 1245,
      h: 375,
    },
    tunes: {
      w: 1140,
      h: 444,
    },
    races: {
      w: 884,
      h: 392,
    },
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
    custom: {
      w: 1600,
      h: 1126,
    },
  },
  en: {
    hero: {
      w: 1600,
      h: 900,
    },
    delta: {
      w: 826,
      h: 218,
    },
    ghost: {
      w: 1600,
      h: 606,
    },
    speedo: {
      w: 1440,
      h: 1552,
    },
    inputs: {
      w: 1245,
      h: 375,
    },
    tunes: {
      w: 1140,
      h: 444,
    },
    races: {
      w: 884,
      h: 392,
    },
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
    custom: {
      w: 1600,
      h: 1126,
    },
  },
} as const;

export type AppShotId = keyof (typeof APP_SHOTS)['pt-br'];
