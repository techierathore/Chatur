import { verifySetting } from './support/verify-settings';
import { defineConfig } from '@playwright/test';

// The Mac screen walk (tests/verify/support/mac-walk.sh starts the harness on 9244 against a local App Manager
// stand-in) and the checks of the walk's fixes (screen-walk-fixes.spec.ts, 29 Nov 2026). Their own config: no global
// cleanup (that sweeps the real test accounts), no test-settings.json. CHATUR_WALK_URL points both at a harness on
// another port; name the spec file on the command line to run one of them.
export default defineConfig({
  testDir: './',
  testMatch: ['mac-screen-walk.spec.ts', 'screen-walk-fixes.spec.ts'],
  outputDir: '../.artifacts/mac-walk/test-results',
  reporter: 'line',
  workers: 1,
  timeout: 1_800_000,
  use: { baseURL: verifySetting('MacWalk:Url') ?? 'http://localhost:9244', headless: true, screenshot: 'off', trace: 'off' },
});
