import { afterEach, describe, expect, it, vi } from 'vitest';
import { loadSources } from '../config';
import { SourceDef } from '../schema/source';
import { downloadSource, withAddress, withoutAddress } from './index';

const definition = {
  id: 'my-sheet',
  name: 'My sheet',
  kind: 'google-sheet',
  url: 'https://example.com',
  fetcher: 'google-csv',
  adapter: 'x',
  tabs: [{ id: 'a', role: 'custom-event', gid: '1' }],
  permission: 'granted',
  active: true,
  weight: 1,
  private: true,
};

describe('private sources', () => {
  afterEach(() => vi.unstubAllEnvs());

  it('take the address from the environment and keep it out of messages', () => {
    vi.stubEnv('SHEET_MY_SHEET', 'abc123');
    const source = SourceDef.parse(definition);
    expect(withAddress(source).docId).toBe('abc123');
    expect(withoutAddress(source, 'HTTP 404 for /d/abc123/export')).toBe(
      'HTTP 404 for /d/<private>/export',
    );
  });

  it('are never downloaded without an address', async () => {
    vi.stubEnv('SHEET_MY_SHEET', '');
    await expect(downloadSource(SourceDef.parse(definition))).rejects.toThrow('no address');
  });

  it('may not have their address in sources.yaml', () => {
    expect(SourceDef.safeParse({ ...definition, docId: 'abc123' }).success).toBe(false);
    expect(loadSources().sources.some((s) => s.private)).toBe(true);
  });
});
