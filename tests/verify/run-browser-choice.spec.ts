// Verify-phase acceptance tests for the choice of browser beside Run (owner, 30 Nov 2026): REQ-UI-134 / BRD-299 (the list
// of installed browsers, for a web project only), REQ-UI-135 / BRD-300 (Browse with... sets the default), REQ-FN-556 /
// BRD-301 (Run opens the web project in the chosen browser) and REQ-UI-136 / BRD-302 (the choice is kept per project).
// Web harness on the machine it runs on. The harness never starts a browser: it records each launch and the test reads
// the record from /test/browser-launches. What this computer really has is found here, not by Chatur's own code, and
// compared with the list. Steps that differ by operating system are named by it in their titles.
import { test, expect, Page } from '@playwright/test';
import { signIn } from './support/auth';
import { removeProjectsUnder } from './support/cleanup';
import { BrowserFixture, macBrowserNames, makeBrowserFixture, windowsBrowserNames } from './support/browser-fixture';
import { rmSync } from 'fs';
import { execFileSync } from 'child_process';

const STAMP = Date.now();

test.describe.configure({ mode: 'serial', timeout: 420_000 });

let page: Page;
let fixture: BrowserFixture;

const picker = () => page.getByTestId('run-browser-picker');
const trigger = () => page.getByTestId('run-browser-trigger');
const pop = () => page.getByTestId('run-browser-pop');
const output = () => page.getByTestId('output');

interface Launch { url: string; browserId: string; browserName: string; kind: string; fileName: string | null; arguments: string[] }

async function launches(): Promise<Launch[]> {
  const vResponse = await page.request.get('/test/browser-launches');
  expect(vResponse.ok(), '/test/browser-launches answers (the harness runs in Development)').toBeTruthy();
  return (await vResponse.json()) as Launch[];
}

/** Opens the solution from Start, as the other Run specs do. */
async function openSolution(): Promise<void> {
  await page.goto('/start?all=1', { waitUntil: 'networkidle' });
  const vDialog = page.getByTestId('open-project-dialog');
  await expect(async () => {
    if (!(await vDialog.isVisible())) {
      await page.getByTestId((await page.getByTestId('empty-start').isVisible()) ? 'way-open-solution' : 'open-solution').click();
    }
    await expect(vDialog).toBeVisible({ timeout: 2_500 });
  }).toPass({ timeout: 30_000 });
  await page.locator('input[data-testid=open-project-path], [data-testid=open-project-path] input').first().fill(fixture.solution);
  await page.getByTestId('open-project-go').click();
  await expect(vDialog).toBeHidden({ timeout: 60_000 });
  await expect(page.getByTestId('project-switch-name')).toHaveText('BrowserApps', { timeout: 60_000 });
}

/** Chooses a project to run by its name in the target picker. */
async function chooseTarget(aName: string): Promise<void> {
  await expect(async () => {
    if (!(await page.getByTestId('target-pop').isVisible())) await page.locator('[data-testid=target] button').first().click();
    await expect(page.getByTestId('target-pop')).toBeVisible({ timeout: 2_500 });
  }).toPass({ timeout: 30_000 });
  await page.getByTestId('target-pop').getByText(aName, { exact: true }).click();
  await expect(page.locator('[data-testid=target] button').first()).toContainText(aName);
}

async function openPop(): Promise<void> {
  await expect(async () => {
    if (!(await pop().isVisible())) await trigger().click();
    await expect(pop()).toBeVisible({ timeout: 2_500 });
  }).toPass({ timeout: 30_000 });
}

/** Closes the list with Escape; when focus was lost (a window resize) the trigger closes it. */
async function closePop(): Promise<void> {
  await page.keyboard.press('Escape');
  if (await pop().isVisible()) await page.mouse.click(5, 400); // outside the list: where Escape finds no focus
  await expect(pop()).toBeHidden({ timeout: 10_000 });
}

/** The names in the list, in order, with "Default browser" first. */
async function listedNames(): Promise<string[]> {
  await openPop();
  const vItems = pop().locator('[role=menuitemradio]');
  const vTexts = await vItems.allInnerTexts();
  await closePop();
  // An item's text is its name, then (for Default browser) what it is now: only the first line is the name.
  return vTexts.map((t) => t.split('\n').map((s) => s.trim()).filter(Boolean)[0].replace(/^✓\s*/, ''));
}

test.beforeAll(async ({ browser }) => {
  test.setTimeout(600_000);
  fixture = await makeBrowserFixture(STAMP);
  page = await browser.newPage();
  try {
    await signIn(page, 'Owner');
  } catch {
    await signIn(page, 'Owner');
  }
  await openSolution();
});

test.afterEach(async () => {
  try {
    if (await page.getByTestId('stop').isVisible({ timeout: 1_000 })) {
      await page.getByTestId('stop').click();
      await expect(page.getByTestId('stop')).toBeHidden({ timeout: 30_000 });
    }
  } catch {
    /* nothing running */
  }
});

test.afterAll(async () => {
  await page?.close();
  removeProjectsUnder(fixture.root);
  try {
    execFileSync('pkill', ['-f', fixture.root], { stdio: 'ignore' });
  } catch {
    /* nothing was running */
  }
  rmSync(fixture.root, { recursive: true, force: true, maxRetries: 10, retryDelay: 1_000 });
});

test('REQ-UI-134 the browser list is beside Run for a web project and not for a console project', async () => {
  await chooseTarget('BrowserWeb');
  await expect(picker()).toBeVisible({ timeout: 30_000 });
  // Beside Run: the same toolbar, and to its right.
  const vRun = await page.getByTestId('run').boundingBox();
  const vPicker = await picker().boundingBox();
  expect(vRun && vPicker && vPicker.x >= vRun.x + vRun.width - 1, 'the list is to the right of Run').toBeTruthy();
  expect(Math.abs((vPicker!.y + vPicker!.height / 2) - (vRun!.y + vRun!.height / 2)), 'on the same row as Run').toBeLessThan(8);
  await chooseTarget('BrowserConsole');
  await expect(picker()).toBeHidden({ timeout: 10_000 });
  await chooseTarget('BrowserWeb');
  await expect(picker()).toBeVisible({ timeout: 10_000 });
  await page.screenshot({ path: 'tests/.artifacts/verify/shots/REQ-UI-134-toolbar.png' });
});

test('REQ-UI-134 at 390 px the list fits beside Run and the page does not scroll sideways', async () => {
  await page.setViewportSize({ width: 390, height: 800 });
  try {
    await expect(picker()).toBeVisible({ timeout: 10_000 });
    const vBox = await picker().boundingBox();
    expect(vBox!.x + vBox!.width, 'inside the window').toBeLessThanOrEqual(390);
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), 'no sideways scroll').toBeTruthy();
    await openPop();
    const vPop = await pop().boundingBox();
    expect(vPop!.x >= 0 && vPop!.x + vPop!.width <= 390, 'the open list is inside the window').toBeTruthy();
    await page.screenshot({ path: 'tests/.artifacts/verify/shots/REQ-UI-134-390.png' });
    await closePop();
  } finally {
    await page.setViewportSize({ width: 1280, height: 720 });
  }
});

test('REQ-UI-134 on macOS the list is Default browser then every browser found in /Applications and ~/Applications', async () => {
  test.skip(process.platform !== 'darwin', 'macOS only: Windows has its own test below, named for it.');
  const vFound = macBrowserNames();
  expect(vFound.length, 'this Mac has at least one browser (Safari ships with it)').toBeGreaterThan(0);
  const vListed = await listedNames();
  expect(vListed[0]).toBe('Default browser');
  expect(vListed.slice(1)).toEqual(expect.arrayContaining(vFound));
  expect(vListed.slice(1).length, 'nothing listed that the computer does not have').toBe(vFound.length);
  await openPop();
  await expect(pop().getByTestId('run-browser-default')).toHaveAttribute('aria-checked', 'true');
  await page.screenshot({ path: 'tests/.artifacts/verify/shots/REQ-UI-134-list-open.png' });
  await page.keyboard.press('Escape');
});

test('REQ-UI-134 on Windows the list is Default browser then every Start menu internet browser', async () => {
  test.skip(process.platform !== 'win32', 'Windows only: tonight\'s Windows run checks this one; the macOS test is above.');
  const vFound = windowsBrowserNames();
  const vListed = await listedNames();
  expect(vListed[0]).toBe('Default browser');
  expect(vListed.slice(1)).toEqual(expect.arrayContaining(vFound));
});

test('REQ-UI-135 Browse with... picks a browser, sets it as the default for the project, and shows it ticked', async () => {
  const vNames = await listedNames();
  const vOthers = vNames.slice(1);
  await openPop();
  await page.getByTestId('run-browser-browse-with').click();
  const vDialog = page.getByTestId('browse-with-dialog');
  await expect(vDialog).toBeVisible({ timeout: 10_000 });
  await expect(vDialog.getByTestId('browse-with-set-default')).toBeVisible();
  await page.screenshot({ path: 'tests/.artifacts/verify/shots/REQ-UI-135-browse-with.png' });
  // The dialog lists the same browsers, Default browser first.
  for (const vName of vNames) await expect(vDialog).toContainText(vName);
  // Pick the last browser that is not the default, or Default browser when this computer has no other.
  const vPick = vOthers.length > 0 ? vOthers[vOthers.length - 1] : 'Default browser';
  await vDialog.getByText(vPick, { exact: true }).first().click();
  await vDialog.getByTestId('browse-with-set-default').click();
  await expect(vDialog).toBeHidden({ timeout: 10_000 });
  await expect(page.getByTestId('run-browser-name')).toHaveText(vPick);
  await openPop();
  await expect(pop().locator('[role=menuitemradio][aria-checked=true]')).toHaveCount(1);
  await expect(pop().locator('[role=menuitemradio][aria-checked=true]')).toContainText(vPick);
  await page.keyboard.press('Escape');
});

test('REQ-FN-556 Run opens the web project in the browser chosen for it, and records the launch instead of starting one', async () => {
  const vChosen = (await page.getByTestId('run-browser-name').innerText()).trim();
  expect((await page.request.delete('/test/browser-launches')).ok()).toBeTruthy();
  await page.getByTestId('run').click();
  await expect(output()).toContainText(`Opening ${fixture.address} in the browser`, { timeout: 300_000 });
  await expect(async () => {
    const vAll = await launches();
    expect(vAll.length).toBe(1);
    expect(vAll[0].url).toBe(fixture.address);
    expect(vAll[0].browserName).toBe(vChosen === 'Default browser' ? 'Default browser' : vChosen);
    if (vChosen !== 'Default browser') {
      // What would have been started: open -a <app> <url> on a Mac, the browser's exe with the address on Windows.
      expect(vAll[0].kind).toBe(process.platform === 'win32' ? 'WindowsExe' : 'MacApp');
      expect(vAll[0].arguments).toContain(fixture.address);
      if (process.platform === 'darwin') {
        expect(vAll[0].fileName).toBe('/usr/bin/open');
        expect(vAll[0].arguments.slice(0, 1)).toEqual(['-a']);
      }
    } else {
      expect(vAll[0].kind).toBe('SystemDefault');
    }
  }).toPass({ timeout: 30_000 });
  await page.screenshot({ path: 'tests/.artifacts/verify/shots/REQ-FN-556-run-opened.png' });
  await page.getByTestId('stop').click();
  await expect(page.getByTestId('stop')).toBeHidden({ timeout: 30_000 });
});

test('REQ-FN-556 with Default browser chosen Run records a launch of the computer\'s default', async () => {
  await openPop();
  await pop().getByTestId('run-browser-default').click();
  await expect(page.getByTestId('run-browser-name')).toHaveText('Default browser');
  expect((await page.request.delete('/test/browser-launches')).ok()).toBeTruthy();
  await page.getByTestId('run').click();
  await expect(output()).toContainText(`Opening ${fixture.address} in the browser`, { timeout: 300_000 });
  await expect(async () => {
    const vAll = await launches();
    expect(vAll.length).toBe(1);
    expect(vAll[0].browserId).toBe('default');
    expect(vAll[0].kind).toBe('SystemDefault');
    expect(vAll[0].fileName).toBeNull();
  }).toPass({ timeout: 30_000 });
  await page.getByTestId('stop').click();
  await expect(page.getByTestId('stop')).toBeHidden({ timeout: 30_000 });
});

test('REQ-UI-136 the choice survives a reload and opening the project again, and is the project\'s own', async () => {
  const vNames = await listedNames();
  test.skip(vNames.length < 2, 'This computer has no browser besides Default browser to choose.');
  const vPick = vNames[vNames.length - 1];
  await openPop();
  await pop().locator('[role=menuitemradio]').filter({ hasText: vPick }).first().click();
  await expect(page.getByTestId('run-browser-name')).toHaveText(vPick);

  await page.reload({ waitUntil: 'networkidle' });
  await expect(page.getByTestId('project-switch-name')).toHaveText('BrowserApps', { timeout: 60_000 });
  await chooseTarget('BrowserWeb');
  await expect(page.getByTestId('run-browser-name')).toHaveText(vPick, { timeout: 30_000 });

  // The project opened again from Start (a new visit to it) shows the same choice.
  await openSolution();
  await chooseTarget('BrowserWeb');
  await expect(page.getByTestId('run-browser-name')).toHaveText(vPick, { timeout: 30_000 });
  await page.screenshot({ path: 'tests/.artifacts/verify/shots/REQ-UI-136-kept.png' });
});
