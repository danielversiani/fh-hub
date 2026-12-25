/**
 * Site-wide settings that are not data.
 *
 * DONATE_LINKS: the owner's donation pages, one button each in the donation box (the first one
 * is the main button). Add a Ko-fi link here for supporters abroad. The site has no ads (ADR-0013).
 * The app's "Apoie o projeto" page has a copy (app/src/ForzaPaddock.App/Creator.cs): change both.
 */
export const DONATE_LINKS: {
  url: string;
  label: 'donate.pix' | 'donate.pixMonthly' | 'donate.kofi';
}[] = [
  { url: 'https://livepix.gg/danielversiani', label: 'donate.pix' },
  { url: 'https://livepix.gg/danielversiani/assinatura', label: 'donate.pixMonthly' },
  { url: 'https://ko-fi.com/danielversiani', label: 'donate.kofi' },
];

/** Notice required by Microsoft's Game Content Usage Rules (kept in English, as published). */
export const MICROSOFT_NOTICE =
  'Forza Horizon 6 © Microsoft Corporation. Forza Paddock was created under Microsoft\'s "Game Content Usage Rules" using assets from Forza Horizon 6, and it is not endorsed by or affiliated with Microsoft.';
/** Where authors ask for removal or correction (data-use page) and players send Lab feedback. */
export const FEEDBACK_URL = 'https://github.com/danielversiani/fh-hub/issues';

/** A new feedback issue about a Paddock Lab prototype, with its title started. */
export const labFeedbackUrl = (subject = '') =>
  `${FEEDBACK_URL}/new?title=${encodeURIComponent(`[Lab] ${subject}`)}`;

export const MICROSOFT_RULES_URL = 'https://www.xbox.com/en-US/developers/rules';

/**
 * The Windows app (ADR-0025). The .exe files are GitHub release assets, built by the app workflow
 * from a tag `app-v…`; "latest" always points at the newest release, so these links never change.
 */
export const APP_REPO_URL = 'https://github.com/danielversiani/fh-hub';
export const APP_DOWNLOAD_URL = `${APP_REPO_URL}/releases/latest/download/ForzaPaddock.exe`;
export const APP_SOURCE_URL = `${APP_REPO_URL}/tree/main/app`;
/** The code's licence (ADR-0032): PolyForm Noncommercial 1.0.0; own texts and images are reserved. */
export const LICENSE_URL = `${APP_REPO_URL}/blob/main/LICENSE.md`;
export const POLYFORM_NC_URL = 'https://polyformproject.org/licenses/noncommercial/1.0.0';
/**
 * The collaborators' edition and its page, which only invited people get (ADR-0021 step 5). The
 * page is left out of the menu, the sitemap, llms.txt and search results; sending laps still
 * needs each person's invite code, so the address being found does no harm.
 */
export const COLLAB_DOWNLOAD_URL = `${APP_REPO_URL}/releases/latest/download/ForzaPaddockColaborador.exe`;
export const COLLAB_PAGE_PATH = '/app/colaborar-8q3z/';
/**
 * Community championships (ADR-0044), at an unlisted address while the organizer reviews them:
 * only these pages show their tab in the menu; they are left out of the sitemap, llms.txt and
 * search results. The folders under src/pages/ carry the same name.
 */
export const CHAMPIONSHIPS_PATH = '/championships-6w2k/';
