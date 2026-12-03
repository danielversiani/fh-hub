import type { APIRoute } from 'astro';
import { appVersion } from '../../lib/app';

/**
 * The Windows app's latest version (ADR-0025), for the app's own new-version notice: the app asks
 * for this file when it opens and every few hours, and shows a notice when the version here is later
 * than its own. Built with the site from app/Directory.Build.props, the same version the download
 * page shows, so it changes with the deploy that follows a release (RUNBOOK §3e3).
 */
export const GET: APIRoute = () =>
  new Response(JSON.stringify({ version: appVersion() }), {
    headers: { 'content-type': 'application/json; charset=utf-8' },
  });
