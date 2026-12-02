// REQ-FN-314 Save as zip on the INSTALLED Windows app, three times in a row (owner, 30 Nov 2026). On the Mac the dialog
// closed twice with no file and no log line after this sequence in one app session, then worked after a restart: Tools ▸
// Settings in the second window with a provider added and that window closed with its Close button; Project ▸ Measurements
// in the second window, the period changed twice, a run's detail opened and closed with Esc. The same sequence is run here in
// the app's real second window, then Save as zip ▸ Save three times, each zip proven on disk with the entries the dialog
// names; then the second window is closed, Measurements opened again, and one more save made.
//
// The project is a console solution made from Start; its docs/metrics holds a copy of Chatur's own measurement files, so the
// numbers and the zip are real ones. Started from the Start menu entry on a test data folder (support/installed.ts), so the
// owner's data is never opened. Windows only; skipped elsewhere.
import { test, expect, Page } from '@playwright/test';
import { copyFileSync, existsSync, mkdirSync, readdirSync, statSync } from 'fs';
import * as path from 'path';
import { InstalledChatur, choose } from './support/installed';

const ON_WINDOWS_HOST = existsSync('/mnt/c/Windows') || process.platform === 'win32';
test.skip(!ON_WINDOWS_HOST, '(Windows) the installed app is a Windows install; the web harness runs measurements.spec.ts');
test.describe.configure({ mode: 'serial', timeout: 900_000 });
test.use({ actionTimeout: 60_000 });

const SHOTS = 'tests/.artifacts/verify/shots';
const METRICS = ['runs.jsonl', 'gates.jsonl', 'misses.jsonl', 'sessions.jsonl', 'commits.jsonl'];
let objApp: InstalledChatur;
let objSolution = '';

/** Waits until a web view other than the main window shows the route, and returns it. */
async function secondaryOn(aMain: Page, aRoute: string): Promise<Page> {
  let vFound: Page | undefined;
  await expect.poll(() => {
    vFound = objApp.views().find((aPage) => aPage !== aMain && new URL(aPage.url()).pathname === aRoute);
    return vFound ? 'open' : objApp.views().map((p) => new URL(p.url()).pathname).join(',');
  }, { timeout: 60_000 }).toBe('open');
  await expect(vFound!.getByTestId('window-title')).toBeVisible({ timeout: 30_000 });
  return vFound!;
}

const zipsOnDisk = () => readdirSync(objSolution).filter((f) => f.endsWith('.zip')).sort();

/** One Save as zip ▸ Save: the dialog stays open and shows the zip's path, the file is on disk, then Close. */
async function saveOnce(aPage: Page, aTry: number): Promise<string> {
  const vBefore = zipsOnDisk();
  await aPage.getByTestId('save-zip').click();
  await expect(aPage.getByTestId('zip-dialog')).toBeVisible({ timeout: 10_000 });
  await expect(aPage.getByTestId('zip-folder')).toHaveValue(/ZipTest$/);
  await aPage.getByTestId('zip-save').click();
  await expect(aPage.getByTestId('zip-error')).toHaveCount(0);
  await expect(aPage.getByTestId('zip-saved'), `save ${aTry}: the dialog shows the zip it wrote`).toBeVisible({ timeout: 60_000 });
  await expect(aPage.getByTestId('zip-dialog'), `save ${aTry}: the dialog is still open`).toBeVisible();
  const vZip = (await aPage.getByTestId('zip-saved').innerText()).trim();
  const vEntries = (await aPage.getByTestId('zip-entries').innerText()).trim();
  const vName = vZip.split('\\').pop()!;
  expect(zipsOnDisk(), `save ${aTry}: one new zip in the solution folder`).toEqual([...vBefore, vName].sort());
  expect(statSync(path.join(objSolution, vName)).size, `save ${aTry}: the zip is not empty`).toBeGreaterThan(1_000);
  for (const vFile of METRICS) expect(vEntries).toContain(`docs/metrics/${vFile}`);
  await aPage.screenshot({ path: `${SHOTS}/REQ-FN-314-windows-save-${aTry}.png` });
  console.log(`save ${aTry}: ${vZip} (${statSync(path.join(objSolution, vName)).size} bytes) — ${vEntries}`);
  await aPage.getByTestId('zip-close').click();
  await expect(aPage.getByTestId('zip-dialog')).toBeHidden({ timeout: 10_000 });
  // Two saves in the same second would get the same name: the next one waits for the clock.
  await aPage.waitForTimeout(1_200);
  return vZip;
}

test.beforeAll(async () => {
  test.setTimeout(300_000);
  objApp = new InstalledChatur(`installed-zip-${Date.now()}`);
  await objApp.start();
});

test.afterAll(async () => {
  await objApp?.dispose();
});

test('REQ-FN-314 (Windows) setup: a console solution made from Start, its docs/metrics a copy of Chatur\'s own', async () => {
  await objApp.signIn();
  await objApp.newSolution('ZipTest', 'console', 'ZipApp');
  objSolution = path.join(objApp.work, 'ZipTest');
  const vMetrics = path.join(objSolution, 'docs', 'metrics');
  mkdirSync(vMetrics, { recursive: true });
  for (const vFile of METRICS) copyFileSync(path.resolve('docs/metrics', vFile), path.join(vMetrics, vFile));
});

test('REQ-FN-314 (Windows) after Settings in the second window (a provider added, the window closed) and Measurements used there, Save as zip writes a zip three times in a row', async () => {
  const vMain = await objApp.mainWindow();
  await choose(vMain, 'tools', 'settings');
  const vSettings = await secondaryOn(vMain, '/settings/providers');
  const vAdd = vSettings.getByTestId('add-provider-dialog');
  await expect(async () => {
    if (!(await vAdd.isVisible())) await vSettings.getByTestId('add-provider').click();
    await expect(vAdd).toBeVisible({ timeout: 2_500 });
  }).toPass({ timeout: 30_000 });
  await vSettings.getByTestId('field-name').fill('zip-sequence');
  await vSettings.getByTestId('field-connector-button').click();
  await vSettings.getByTestId('connector-ollama').click();
  await vSettings.getByTestId('field-address').fill('http://127.0.0.1:9/');
  await vSettings.getByTestId('dialog-add').click();
  await expect(vAdd).toBeHidden({ timeout: 20_000 });
  await expect(vSettings.getByTestId('providers-table')).toContainText('zip-sequence', { timeout: 15_000 });
  await vSettings.getByTestId('close-window').click();
  await expect.poll(() => objApp.views().filter((aPage) => aPage !== vMain).length, { timeout: 30_000 }).toBe(0);

  await choose(vMain, 'project', 'measurements');
  const vPage = await secondaryOn(vMain, '/measurements');
  await expect(vPage.getByTestId('metrics-project')).toHaveText('ZipTest', { timeout: 60_000 });
  await expect(vPage.getByTestId('tile-runs-value')).not.toHaveText('—', { timeout: 60_000 });
  await vPage.getByTestId('period-button').click();
  await vPage.getByTestId('period-7').click();
  await expect(vPage.getByTestId('metrics-period-note')).toContainText('Last 7 days', { timeout: 30_000 });
  await vPage.getByTestId('period-button').click();
  await vPage.getByTestId('period-all').click();
  await vPage.locator('[data-testid^="run-row-"]').first().click();
  await expect(vPage.getByTestId('run-detail')).toBeVisible({ timeout: 15_000 });
  await vPage.keyboard.press('Escape');
  await expect(vPage.getByTestId('run-detail')).toBeHidden();

  const vZips = [];
  for (let vTry = 1; vTry <= 3; vTry++) vZips.push(await saveOnce(vPage, vTry));
  expect(new Set(vZips).size, 'three different zips').toBe(3);
});

test('REQ-FN-314 (Windows) with the second window closed and Measurements opened again, Save as zip still writes a zip', async () => {
  const vMain = await objApp.mainWindow();
  const vOld = objApp.views().find((aPage) => aPage !== vMain && new URL(aPage.url()).pathname === '/measurements');
  if (vOld) {
    await vOld.getByTestId('close-window').click();
    await expect.poll(() => objApp.views().filter((aPage) => aPage !== vMain).length, { timeout: 30_000 }).toBe(0);
  }
  await choose(vMain, 'project', 'measurements');
  const vPage = await secondaryOn(vMain, '/measurements');
  await expect(vPage.getByTestId('tile-runs-value')).not.toHaveText('—', { timeout: 60_000 });
  await saveOnce(vPage, 4);
  expect(zipsOnDisk().length).toBe(4);
});
