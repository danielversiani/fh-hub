import fs from 'node:fs';
import path from 'node:path';
import { unflatten } from 'devalue';
import type { TabPayload } from '../adapters/types';
import { fetchBytes, HttpError } from '../lib/http';
import { parseCsv } from '../lib/table';
import { privateDocEnv, type SourceDef, type SourceTab } from '../schema/source';
import { downloadFhstatsOnline, downloadFhstatsRivals } from './fhstats';
import { downloadCategory, downloadPageImages } from './mediawiki';
import { downloadQqDoc } from './qq-docs';

/** `qq.json` is a QQ Docs bundle (fetchers/qq-docs.ts); `json` is a forza.net Nuxt payload. */
export type RawExt = 'csv' | 'xlsx' | 'json' | 'qq.json' | 'wiki.json' | 'data.json';

/** Bytes exactly as downloaded, kept for caching and fixtures. */
export interface RawTab {
  tabId: string;
  ext: RawExt;
  bytes: Buffer;
}

/** Faithful CSV export of one tab. Owners can disable it (HTTP 401/403), e.g. GBR Ozzy. */
export const exportCsvUrl = (docId: string, gid: string): string =>
  `https://docs.google.com/spreadsheets/d/${docId}/export?format=csv&gid=${gid}`;

/**
 * Fallback when the export is disabled. Caveat: gviz guesses a type per column and blanks the
 * cells that do not match it (e.g. the "Year" header above a numeric column). headers=0 stops
 * it from merging the rows above the real header into one cell.
 */
export const gvizCsvUrl = (docId: string, gid: string): string =>
  `https://docs.google.com/spreadsheets/d/${docId}/gviz/tq?tqx=out:csv&headers=0&gid=${gid}`;

const looksLikeHtml = (bytes: Buffer) =>
  /^\s*<(!doctype|html)/i.test(bytes.subarray(0, 200).toString('utf8'));

async function downloadGoogleCsv(source: SourceDef, tab: SourceTab): Promise<Buffer> {
  let bytes: Buffer;
  try {
    bytes = await fetchBytes(exportCsvUrl(source.docId!, tab.gid!), 0);
  } catch (error) {
    if (!(error instanceof HttpError) || (error.status !== 401 && error.status !== 403))
      throw error;
    bytes = await fetchBytes(gvizCsvUrl(source.docId!, tab.gid!));
  }
  if (looksLikeHtml(bytes)) {
    throw new Error(`[${source.id}/${tab.id}] sheet is not publicly readable (got HTML)`);
  }
  return bytes;
}

/** The source with its document address: a private one keeps it in the environment (ADR-0044). */
export const withAddress = (source: SourceDef): SourceDef =>
  source.private
    ? { ...source, docId: process.env[privateDocEnv(source.id)]?.trim() || undefined }
    : source;

/** A message safe for logs and data files: without the address of a private source. */
export function withoutAddress(source: SourceDef, message: string): string {
  const docId = source.private && withAddress(source).docId;
  return docId ? message.replaceAll(docId, '<private>') : message;
}

export const xlsxExportUrl = (docId: string): string =>
  `https://docs.google.com/spreadsheets/d/${docId}/export?format=xlsx`;

export const forzaPayloadUrl = (pagePath: string): string =>
  `https://forza.net/${pagePath}/_payload.json`;

const EXT: Record<SourceDef['fetcher'], RawExt> = {
  'google-csv': 'csv',
  'google-xlsx': 'xlsx',
  'forza-net': 'json',
  'qq-docs': 'qq.json',
  mediawiki: 'wiki.json',
  'mediawiki-images': 'wiki.json',
  fhstats: 'data.json',
};
const extFor = (source: SourceDef): RawExt => EXT[source.fetcher];

/** Hints from the source's last good data, for pages whose address changes over time. */
export interface DownloadHints {
  /** Number to start from in a numbered path (`{n}`), e.g. the newest series already seen. */
  number?: number;
}

/**
 * The newest page of a numbered path ("news/forza-horizon-6-series-{n}"): walks up from `from`
 * until forza.net answers 404, so a new series is found without anyone editing sources.yaml.
 */
export async function downloadNewestNumbered(
  template: string,
  from: number,
  fetch: (url: string) => Promise<Buffer> = fetchBytes,
): Promise<Buffer> {
  let newest: Buffer | undefined;
  for (let n = Math.max(1, from); n < from + 50; n++) {
    try {
      newest = await fetch(forzaPayloadUrl(template.replace('{n}', String(n))));
    } catch (error) {
      if (!(error instanceof HttpError) || error.status !== 404) throw error;
      if (newest) return newest;
      throw new Error(`forza.net has no page ${template.replace('{n}', String(n))}`, {
        cause: error,
      });
    }
  }
  if (!newest) throw new Error(`no page found for ${template}`);
  return newest;
}

async function downloadTab(
  source: SourceDef,
  tab: SourceTab,
  hints: DownloadHints,
): Promise<Buffer> {
  switch (source.fetcher) {
    case 'fhstats': {
      const url = `${source.url.replace(/\/$/, '')}/${tab.path!}`;
      const data =
        tab.id === 'rivals' ? await downloadFhstatsRivals(url) : await downloadFhstatsOnline(url);
      return Buffer.from(JSON.stringify(data), 'utf8');
    }
    case 'mediawiki-images':
      return Buffer.from(JSON.stringify(await downloadPageImages(source.url, tab.path!)), 'utf8');
    case 'mediawiki':
      return Buffer.from(JSON.stringify(await downloadCategory(source.url, tab.path!)), 'utf8');
    case 'qq-docs':
      // The whole spreadsheet (every tab) as one JSON bundle of still-encoded blobs.
      return Buffer.from(JSON.stringify(await downloadQqDoc(source.docId!, () => true)), 'utf8');
    case 'google-csv':
      return downloadGoogleCsv(source, tab);
    case 'google-xlsx': {
      const bytes = await fetchBytes(xlsxExportUrl(source.docId!));
      if (bytes.subarray(0, 2).toString('latin1') !== 'PK') {
        throw new Error(`[${source.id}] expected an .xlsx (zip) file`);
      }
      return bytes;
    }
    case 'forza-net':
      return tab.path!.includes('{n}')
        ? downloadNewestNumbered(tab.path!, hints.number ?? 1)
        : fetchBytes(forzaPayloadUrl(tab.path!));
  }
}

/** Downloads every tab of a source. Workbook-based sources are downloaded once. */
export async function downloadSource(
  definition: SourceDef,
  hints: DownloadHints = {},
): Promise<RawTab[]> {
  const source = withAddress(definition);
  if (source.private && !source.docId)
    throw new Error(`[${source.id}] no address in the environment`);
  const ext = extFor(source);
  const result: RawTab[] = [];
  let workbook: Buffer | undefined;
  for (const tab of source.tabs) {
    if (source.fetcher === 'google-xlsx') {
      workbook ??= await downloadTab(source, tab, hints);
      result.push({ tabId: tab.id, ext, bytes: workbook });
    } else {
      result.push({ tabId: tab.id, ext, bytes: await downloadTab(source, tab, hints) });
    }
  }
  return result;
}

/** Reads raw tabs previously saved under `<dir>/<source-id>/<tab-id>.<ext>`. */
export function readSavedSource(dir: string, source: SourceDef): RawTab[] {
  const ext = extFor(source);
  return source.tabs.map((tab) => {
    const file = path.join(dir, source.id, `${tab.id}.${ext}`);
    if (!fs.existsSync(file)) throw new Error(`[${source.id}] saved tab not found: ${file}`);
    return { tabId: tab.id, ext, bytes: fs.readFileSync(file) };
  });
}

export function saveSource(dir: string, sourceId: string, tabs: RawTab[]): void {
  for (const tab of tabs) {
    const file = path.join(dir, sourceId, `${tab.tabId}.${tab.ext}`);
    fs.mkdirSync(path.dirname(file), { recursive: true });
    fs.writeFileSync(file, tab.bytes);
  }
}

// Nuxt serialises its payload with devalue plus a few custom types.
const passthrough = (value: unknown) => value;
const NUXT_REVIVERS = {
  ShallowReactive: passthrough,
  Reactive: passthrough,
  Ref: passthrough,
  ShallowRef: passthrough,
  EmptyRef: () => undefined,
  EmptyShallowRef: () => undefined,
  NuxtError: passthrough,
  Island: passthrough,
};

export function decodeNuxtPayload(text: string): unknown {
  return unflatten(JSON.parse(text), NUXT_REVIVERS);
}

export function toPayload(tab: RawTab): TabPayload {
  switch (tab.ext) {
    case 'csv':
      return { kind: 'table', rows: parseCsv(tab.bytes.toString('utf8')) };
    case 'xlsx':
      return { kind: 'workbook', bytes: tab.bytes };
    case 'json':
      return { kind: 'json', data: decodeNuxtPayload(tab.bytes.toString('utf8')) };
    case 'qq.json':
    case 'wiki.json':
    case 'data.json':
      return { kind: 'json', data: JSON.parse(tab.bytes.toString('utf8')) as unknown };
  }
}
