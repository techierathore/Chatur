// The run's own settings for the verify tests: the app's address, the desktop head's DevTools address, the
// helper ports and the repository root. They come from tests/verify/testsettings.json with the git-ignored
// testsettings.Local.json laid over it (tf-verify-tests.sh writes Verify:BaseUrl / Verify:CdpUrl there for each
// run), and NEVER from an environment variable (owner rule, 2026-11-04; framework standards scan, rule 1).
// Test users and the test provider stay in support/settings.ts.
import { existsSync, readFileSync } from 'fs';
import { homedir } from 'os';
import * as path from 'path';

/** The repository root: three folders above this file (tests/verify/support). */
export const REPO_ROOT = path.resolve(__dirname, '..', '..', '..');

const SETTINGS_DIR = path.resolve(__dirname, '..');

type Json = { [key: string]: unknown };

function readJson(aFile: string): Json {
  if (!existsSync(aFile)) return {};
  try {
    return JSON.parse(readFileSync(aFile, 'utf8').replace(/^﻿/, '')) as Json;
  } catch {
    return {};
  }
}

function layer(aBase: Json, aOver: Json): Json {
  const vOut: Json = { ...aBase };
  for (const [vKey, vValue] of Object.entries(aOver)) {
    const vHave = vOut[vKey];
    vOut[vKey] =
      vValue && typeof vValue === 'object' && !Array.isArray(vValue) && vHave && typeof vHave === 'object' && !Array.isArray(vHave)
        ? layer(vHave as Json, vValue as Json)
        : vValue;
  }
  return vOut;
}

/** One value under the Verify section, by a colon path such as `BaseUrl` or `Ports:Stub`; undefined when unset. */
export function verifySetting(aKey: string): string | undefined {
  const vAll = layer(readJson(path.join(SETTINGS_DIR, 'testsettings.json')), readJson(path.join(SETTINGS_DIR, 'testsettings.Local.json')));
  let vNode: unknown = vAll.Verify;
  for (const vPart of aKey.split(':')) {
    if (!vNode || typeof vNode !== 'object') return undefined;
    vNode = (vNode as Json)[vPart];
  }
  if (vNode === undefined || vNode === null) return undefined;
  const vText = String(vNode);
  return vText.length > 0 ? vText : undefined;
}

/** The address of the web head under test (Verify:BaseUrl), or the fallback when the run has written none. */
export function baseUrl(aFallback?: string): string | undefined {
  return verifySetting('BaseUrl') ?? aFallback;
}

/** The DevTools address of a desktop head under test (Verify:CdpUrl), or empty when no desktop head is booted. */
export function cdpUrl(): string {
  return verifySetting('CdpUrl') ?? '';
}

/** A helper port (Verify:Ports:<name>), or its default. */
export function verifyPort(aName: string, aDefault: number): number {
  const vValue = Number(verifySetting(`Ports:${aName}`));
  return Number.isFinite(vValue) && vValue > 0 ? vValue : aDefault;
}

/** The machine's NuGet package folder (Verify:NuGetPackages), else NuGet's own default under the home folder. */
export function nugetPackages(): string {
  return verifySetting('NuGetPackages') ?? path.join(homedir(), '.nuget', 'packages');
}
