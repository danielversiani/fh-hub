import fs from 'node:fs';
import path from 'node:path';

/**
 * The app's version as the build gives it (app/Directory.Build.props), e.g. "0.1.0-beta.1", so the
 * download page always says which version it hands out.
 */
export function appVersion(): string {
  const props = fs.readFileSync(
    path.resolve(process.cwd(), 'app', 'Directory.Build.props'),
    'utf8',
  );
  const prefix = /<VersionPrefix>([^<]+)<\/VersionPrefix>/.exec(props)?.[1];
  const suffix = /<VersionSuffix>([^<]+)<\/VersionSuffix>/.exec(props)?.[1];
  const plain = /<Version>([^<]+)<\/Version>/.exec(props)?.[1];
  return prefix ? (suffix ? `${prefix}-${suffix}` : prefix) : (plain ?? '');
}
