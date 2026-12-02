// The choice of browser beside Run, on the INSTALLED Windows app (owner, 30 Nov 2026; the Windows half of the Mac
// owner's test 25): REQ-UI-134 (the list is Default browser, then the browsers this computer registers under
// StartMenuInternet), REQ-UI-135 (Browse with... sets the project's default), REQ-FN-556 (Run opens the web project in
// the chosen browser: a real browser process starts with the project's address) and REQ-UI-136 (the choice is the
// project's own and is kept after Chatur is quit and started again). The web harness records launches instead of
// starting a browser and runs on Linux under WSL, so only this spec sees Windows' own registry and processes.
//
// Started from the Start menu entry on a test data folder (support/installed.ts), so the owner's data and sign-in are
// never opened. The browser chosen is one that is not running when the test starts; every process of it the test started
// is ended at the end, so no window is left on the owner's desktop. Windows only; skipped elsewhere.
import { test, expect, Page } from '@playwright/test';
import { existsSync } from 'fs';
import { InstalledChatur, chooseTarget, ps, switchProject } from './support/installed';

const ON_WINDOWS_HOST = existsSync('/mnt/c/Windows') || process.platform === 'win32';
test.skip(!ON_WINDOWS_HOST, '(Windows) the installed app is a Windows install; the Mac runs run-browser-choice.spec.ts');
test.describe.configure({ mode: 'serial', timeout: 900_000 });
test.use({ actionTimeout: 60_000 });

const SHOTS = 'tests/.artifacts/verify/shots';
let objApp: InstalledChatur;
/** The browser picked for the project: its registry key name (the app's id), its name and its program. */
let objPick: { id: string; name: string; exe: string } | undefined;
/** When the browser launch was asked for, as PowerShell's clock reads it. */
let objRunAt = '';

/** What this computer registers as browsers, read here and not by Chatur's code: only those whose program is on disk. */
function registeredBrowsers(): { id: string; name: string; exe: string }[] {
  const vJson = ps(`$r = @(); foreach ($root in 'HKCU:\\SOFTWARE\\Clients\\StartMenuInternet','HKLM:\\SOFTWARE\\Clients\\StartMenuInternet','HKLM:\\SOFTWARE\\WOW6432Node\\Clients\\StartMenuInternet') {
    if (Test-Path $root) { foreach ($k in Get-ChildItem $root) {
      $name = (Get-ItemProperty -LiteralPath $k.PSPath -ErrorAction SilentlyContinue).'(default)'
      $cmd = (Get-ItemProperty -LiteralPath (Join-Path $k.PSPath 'shell\\open\\command') -ErrorAction SilentlyContinue).'(default)'
      if ($cmd) { $exe = if ($cmd.StartsWith('"')) { $cmd.Substring(1, $cmd.IndexOf('"', 1) - 1) } else { $cmd.Substring(0, $cmd.ToLower().IndexOf('.exe') + 4) }
        if (Test-Path -LiteralPath $exe) { $r += [pscustomobject]@{ id = $k.PSChildName; name = $(if ($name) { $name.Trim() } else { $k.PSChildName }); exe = $exe } } } } } }
    ConvertTo-Json -InputObject @($r) -Compress`);
  const vAll = JSON.parse(vJson || '[]') as { id: string; name: string; exe: string }[];
  const vSeen = new Set<string>();
  return vAll.filter((b) => {
    const vKey = b.exe.toLowerCase();
    if (vSeen.has(vKey)) return false;
    vSeen.add(vKey);
    return true;
  });
}

/** Ids of the running processes of one program. */
function processesOf(aExe: string): string[] {
  const vExe = aExe.replace(/'/g, "''");
  return ps(`Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -eq '${vExe}' } | ForEach-Object { $_.ProcessId }`).split(/\s+/).filter(Boolean);
}

async function openPop(aMain: Page): Promise<void> {
  const vPop = aMain.getByTestId('run-browser-pop');
  await expect(async () => {
    if (!(await vPop.isVisible())) await aMain.getByTestId('run-browser-trigger').click();
    await expect(vPop).toBeVisible({ timeout: 2_500 });
  }).toPass({ timeout: 30_000 });
}

/** The names in the list, in order: the first line of each item. */
async function listedNames(aMain: Page): Promise<string[]> {
  await openPop(aMain);
  const vTexts = await aMain.getByTestId('run-browser-pop').locator('[role=menuitemradio]').allInnerTexts();
  await aMain.keyboard.press('Escape');
  await expect(aMain.getByTestId('run-browser-pop')).toBeHidden({ timeout: 10_000 });
  return vTexts.map((t) => t.split('\n').map((s) => s.trim()).filter(Boolean)[0]);
}

test.beforeAll(async () => {
  test.setTimeout(300_000);
  objApp = new InstalledChatur(`installed-browser-${Date.now()}`);
  await objApp.start();
});

test.afterAll(async () => {
  await objApp?.dispose();
  // The browser this test started (it was not running before): every process of it, so no window stays open.
  if (objPick && objRunAt) {
    const vExe = objPick.exe.replace(/'/g, "''");
    ps(`Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -eq '${vExe}' -and $_.CreationDate -ge [datetime]'${objRunAt}' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }`);
  }
});

test('REQ-UI-134 REQ-UI-135 REQ-FN-556 REQ-UI-136 (Windows) setup: a web solution made from Start on the installed app', async () => {
  await objApp.signIn();
  const vMain = await objApp.newSolution('BrowserPick', 'blazor', 'TryWeb');
  await expect(vMain.getByTestId('target').locator('button')).toContainText('TryWeb', { timeout: 60_000 });
});

test('REQ-UI-134 (Windows) the list beside Run is Default browser, then every browser this computer registers, and only those', async () => {
  const vMain = await objApp.mainWindow();
  await chooseTarget(vMain, 'TryWeb');
  await expect(vMain.getByTestId('run-browser-picker')).toBeVisible({ timeout: 30_000 });
  const vFound = registeredBrowsers();
  expect(vFound.length, 'this computer registers at least one browser').toBeGreaterThan(0);
  const vListed = await listedNames(vMain);
  console.log(`Browsers registered: ${vFound.map((b) => b.name).join(', ')}; listed: ${vListed.join(', ')}`);
  expect(vListed[0]).toBe('Default browser');
  expect([...vListed.slice(1)].sort()).toEqual(vFound.map((b) => b.name).sort());
  await openPop(vMain);
  await expect(vMain.getByTestId('run-browser-default')).toHaveAttribute('aria-checked', 'true');
  await vMain.screenshot({ path: `${SHOTS}/REQ-UI-134-windows-list.png` });
  await vMain.keyboard.press('Escape');
});

test('REQ-UI-135 (Windows) Browse with... picks a browser that is not running, sets it as the project\'s default, and the list shows it ticked', async () => {
  const vMain = await objApp.mainWindow();
  // A browser not running now, so the process Run starts is the proof and nothing of the owner's is touched.
  const vFree = registeredBrowsers().filter((b) => processesOf(b.exe).length === 0 && !/iexplore/i.test(b.exe));
  test.skip(vFree.length === 0, 'every browser on this computer is running; Run could not be told apart from the owner\'s own');
  objPick = vFree.find((b) => /brave/i.test(b.exe)) ?? vFree[0];
  await openPop(vMain);
  await vMain.getByTestId('run-browser-browse-with').click();
  const vDialog = vMain.getByTestId('browse-with-dialog');
  await expect(vDialog).toBeVisible({ timeout: 10_000 });
  await vDialog.getByText(objPick.name, { exact: true }).first().click();
  await vMain.screenshot({ path: `${SHOTS}/REQ-UI-135-windows-browse-with.png` });
  await vDialog.getByTestId('browse-with-set-default').click();
  await expect(vDialog).toBeHidden({ timeout: 10_000 });
  await expect(vMain.getByTestId('run-browser-name')).toHaveText(objPick.name);
  await openPop(vMain);
  const vTicked = vMain.getByTestId('run-browser-pop').locator('[role=menuitemradio][aria-checked=true]');
  await expect(vTicked).toHaveCount(1);
  await expect(vTicked).toContainText(objPick.name);
  await vMain.keyboard.press('Escape');
});

test('REQ-FN-556 (Windows) Run opens the web project in the chosen browser: its program starts with the project\'s address', async () => {
  test.skip(!objPick, 'no browser was picked');
  const vMain = await objApp.mainWindow();
  objRunAt = ps("(Get-Date).AddSeconds(-2).ToString('o')");
  await vMain.getByTestId('run').click();
  const vOutput = vMain.getByTestId('output');
  await expect(vOutput).toContainText('Now listening on:', { timeout: 400_000 });
  await expect(vOutput).toContainText('in the browser', { timeout: 60_000 });
  const vAddress = /Opening (\S+) in the browser/.exec(await vOutput.innerText())?.[1] ?? '';
  expect(vAddress, 'the address Output names').toMatch(/^https?:\/\/localhost:\d+/);
  const vExe = objPick!.exe.replace(/'/g, "''");
  await expect.poll(() => ps(`Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -eq '${vExe}' -and $_.CreationDate -ge [datetime]'${objRunAt}' -and $_.CommandLine -like '*${vAddress}*' } | Measure-Object | ForEach-Object { $_.Count }`),
    { timeout: 30_000, intervals: [1_000, 2_000] }).not.toBe('0');
  console.log(`Run opened ${vAddress} in ${objPick!.name} (${objPick!.exe})`);
  await vMain.screenshot({ path: `${SHOTS}/REQ-FN-556-windows-run.png` });
  await vMain.getByTestId('stop').click();
  await expect(vOutput).toContainText('Run stopped.', { timeout: 60_000 });
});

test('REQ-UI-136 (Windows) the choice is the project\'s own: another web project still opens in Default browser', async () => {
  test.skip(!objPick, 'no browser was picked');
  const vOther = await objApp.newSolution('OtherSite', 'blazor', 'OtherWeb');
  await expect(vOther.getByTestId('run-browser-picker')).toBeVisible({ timeout: 60_000 });
  await expect(vOther.getByTestId('run-browser-name')).toHaveText('Default browser');
  await switchProject(vOther, 'BrowserPick');
  const vMain = await objApp.mainWindow();
  await chooseTarget(vMain, 'TryWeb');
  await expect(vMain.getByTestId('run-browser-name')).toHaveText(objPick!.name, { timeout: 30_000 });
});

test('REQ-UI-136 (Windows) the choice is kept after Chatur is quit and started again', async () => {
  test.skip(!objPick, 'no browser was picked');
  await objApp.quit();
  await objApp.start();
  await objApp.signIn();
  let vMain: Page;
  const vStart = await objApp.viewOn(/^\/(start|)$/, 120_000);
  if (new URL(vStart.url()).pathname === '/') vMain = vStart;
  else {
    await vStart.getByTestId('recent-list').getByText('BrowserPick', { exact: true }).first().click();
    vMain = await objApp.mainWindow();
  }
  await switchProject(vMain, 'BrowserPick');
  await chooseTarget(vMain, 'TryWeb');
  await expect(vMain.getByTestId('run-browser-name')).toHaveText(objPick!.name, { timeout: 30_000 });
  await vMain.screenshot({ path: `${SHOTS}/REQ-UI-136-windows-kept.png` });
});
