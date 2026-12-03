import fs from 'node:fs';
import path from 'node:path';
import { playlistWatch, type PlaylistWatch } from '../normalize/playlist';
import { generatedDir } from '../paths';
import { generatedFile, PlaylistSeason } from '../schema/entities';

/**
 * Reads the published seasons (data/generated/playlist/seasons.json) and says whether the
 * scheduled sync should keep checking forza.net for the next playlist week (sync.yml).
 */
export function checkPlaylistWatch(now: Date): PlaylistWatch {
  const file = path.join(generatedDir('public'), 'playlist', 'seasons.json');
  if (!fs.existsSync(file)) return { watch: false, reason: 'no playlist data yet' };
  const { items } = generatedFile(PlaylistSeason).parse(JSON.parse(fs.readFileSync(file, 'utf8')));
  return playlistWatch(items, now);
}
