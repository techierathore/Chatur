// The fixes for the faults the Mac screen walk of 27 Nov 2026 found that are not Mac-only (29 Nov 2026), each checked
// headless against the web harness signed in through the local App Manager stand-in (support/appmanager-standin.py),
// as mac-screen-walk.spec.ts is. Run it with: bash tests/verify/support/mac-walk.sh screen-walk-fixes.spec.ts
// (or CHATUR_WALK_URL=http://localhost:<port> npx playwright test -c tests/verify/mac-walk.config.ts screen-walk-fixes.spec.ts
// against a harness started the same way). The harness must be fresh: the first sign-in is a brand-new account.
// Black-box: it reads what a person sees, plus the disk for where the harness put its fixture project.
import { test, expect, Page, Locator } from '@playwright/test';
import { existsSync, mkdirSync, writeFileSync } from 'fs';
import * as path from 'path';

const EMAIL = 'mac-walk@example.invalid';
// Any password: the stand-in accepts every one, and this one is never sent anywhere else.
const PASSWORD = 'Stand-in-only-1!';
const REPO = path.resolve(__dirname, '..', '..');
const IS_MAC = process.platform === 'darwin';
const DESKTOP = { width: 1280, height: 860 };
const PHONE = { width: 390, height: 844 };

test.setTimeout(180_000);

let objPage: Page;

async function signIn(aPage: Page): Promise<void> {
  for (let vAttempt = 1; vAttempt <= 3; vAttempt++) {
    await aPage.goto('/sign-in', { waitUntil: 'networkidle' });
    if (!/\/sign-in/.test(aPage.url())) return;
    await aPage.waitForTimeout(1_500 * vAttempt); // let the circuit attach before typing
    await aPage.getByTestId('input-email').fill(EMAIL);
    await aPage.getByTestId('input-password').fill(PASSWORD);
    await aPage.getByTestId('signin-submit').click();
    try {
      await expect(aPage).not.toHaveURL(/\/sign-in/, { timeout: 30_000 });
      return;
    } catch {
      // the form posted before Blazor was interactive; try again
    }
  }
  throw new Error('Could not sign in against the App Manager stand-in.');
}

async function open(aPage: Page, aRoute: string): Promise<void> {
  await aPage.goto(aRoute, { waitUntil: 'networkidle' });
  if (/\/sign-in/.test(aPage.url())) {
    await signIn(aPage);
    await aPage.goto(aRoute, { waitUntil: 'networkidle' });
  }
  await aPage.waitForTimeout(1_000);
}

async function openMenu(aPage: Page, aMenu: string): Promise<Locator> {
  const vItems = aPage.getByTestId(`menu-${aMenu}-items`);
  await expect(async () => {
    if (!(await vItems.isVisible())) await aPage.getByTestId(`menu-${aMenu}`).click();
    await expect(vItems).toBeVisible({ timeout: 2_500 });
  }).toPass({ timeout: 20_000 });
  return vItems;
}

async function setLight(aPage: Page): Promise<void> {
  await aPage.emulateMedia({ colorScheme: 'light' });
  for (let vTry = 0; vTry < 4 && (await aPage.evaluate(() => document.documentElement.classList.contains('dark'))); vTry++) {
    await aPage.getByTestId('theme-toggle').first().click();
    await aPage.waitForTimeout(700);
  }
}

/** The contrast of an element's text against what is really behind it: translucent tints composited, as a person sees it. */
async function contrastOf(aLocator: Locator): Promise<number> {
  return aLocator.evaluate((aEl) => {
    const vCanvas = document.createElement('canvas');
    vCanvas.width = 1;
    vCanvas.height = 1;
    const vPaint = vCanvas.getContext('2d', { willReadFrequently: true })!;
    const vRgba = (aColour: string) => {
      vPaint.clearRect(0, 0, 1, 1);
      vPaint.fillStyle = aColour;
      vPaint.fillRect(0, 0, 1, 1);
      const [r, g, b, a] = Array.from(vPaint.getImageData(0, 0, 1, 1).data);
      return { r, g, b, a: a / 255 };
    };
    const vLayers: { r: number; g: number; b: number; a: number }[] = [];
    for (let vEl: Element | null = aEl; vEl; vEl = vEl.parentElement) {
      const vBg = vRgba(getComputedStyle(vEl).backgroundColor);
      if (vBg.a > 0) vLayers.push(vBg);
      if (vBg.a >= 0.999) break;
    }
    let vBehind = { r: 255, g: 255, b: 255 };
    for (const vLayer of vLayers.reverse()) {
      vBehind = {
        r: vLayer.r * vLayer.a + vBehind.r * (1 - vLayer.a),
        g: vLayer.g * vLayer.a + vBehind.g * (1 - vLayer.a),
        b: vLayer.b * vLayer.a + vBehind.b * (1 - vLayer.a),
      };
    }
    const vFg = vRgba(getComputedStyle(aEl).color);
    const vLum = (c: { r: number; g: number; b: number }) => {
      const f = (v: number) => { v /= 255; return v <= 0.04045 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4); };
      return 0.2126 * f(c.r) + 0.7152 * f(c.g) + 0.0722 * f(c.b);
    };
    const vL1 = vLum(vFg), vL2 = vLum(vBehind);
    return (Math.max(vL1, vL2) + 0.05) / (Math.min(vL1, vL2) + 0.05);
  });
}

/** Whether an element's own text is wider than its box (cut, not wrapped). */
async function isClipped(aLocator: Locator): Promise<boolean> {
  return aLocator.evaluate((aEl) => (aEl as HTMLElement).scrollWidth > (aEl as HTMLElement).clientWidth + 1);
}

/** The icon a button shows, as its drawing (the svg's shapes), so two buttons can be compared. */
async function iconOf(aLocator: Locator): Promise<string> {
  return aLocator.evaluate((aEl) => aEl.querySelector('svg')?.innerHTML.replace(/\s+/g, ' ').trim() ?? 'no icon');
}

async function setDark(aPage: Page): Promise<void> {
  await aPage.emulateMedia({ colorScheme: 'dark' });
  for (let vTry = 0; vTry < 4 && !(await aPage.evaluate(() => document.documentElement.classList.contains('dark'))); vTry++) {
    await aPage.getByTestId('theme-toggle').first().click();
    await aPage.waitForTimeout(700);
  }
}

test.beforeAll(async ({ browser }) => {
  const vContext = await browser.newContext({ viewport: DESKTOP });
  objPage = await vContext.newPage();
});

test.beforeEach(async () => {
  await objPage.setViewportSize(DESKTOP);
});

test.afterAll(async () => {
  await objPage?.context().close();
});

test('REQ-UI-037 the light/dark button shows the same icon on Sign in as in the main window, in light and in dark', async () => {
  await objPage.goto('/sign-in', { waitUntil: 'networkidle' });
  if (!/\/sign-in/.test(objPage.url())) {
    await objPage.locator('[data-testid=account] button').first().click();
    await objPage.getByTestId('sign-out').click();
    await expect(objPage).toHaveURL(/\/sign-in/, { timeout: 30_000 });
  }
  await setLight(objPage);
  const vSignInLight = await iconOf(objPage.getByTestId('theme-toggle').first());
  await setDark(objPage);
  const vSignInDark = await iconOf(objPage.getByTestId('theme-toggle').first());
  await signIn(objPage);
  await open(objPage, '/');
  await setLight(objPage);
  const vMainLight = await iconOf(objPage.getByTestId('theme-toggle').first());
  await setDark(objPage);
  const vMainDark = await iconOf(objPage.getByTestId('theme-toggle').first());
  await setLight(objPage);
  expect(vMainLight, 'the light and dark icons differ').not.toBe(vMainDark);
  expect(vSignInLight, 'Sign in and main window in light mode').toBe(vMainLight);
  expect(vSignInDark, 'Sign in and main window in dark mode').toBe(vMainDark);
});

test('REQ-FN-024 a brand-new account is not told it is continuing after an earlier session', async () => {
  await open(objPage, '/');
  const vWhy = objPage.getByTestId('agent-why');
  await expect(vWhy).toBeVisible({ timeout: 30_000 });
  await expect(vWhy).not.toContainText('Continuing after');
  // The conversation the Workbench opened on its own is still empty after a reload: still nothing to continue after.
  await open(objPage, '/');
  await expect(vWhy).toBeVisible({ timeout: 30_000 });
  await expect(vWhy).not.toContainText('Continuing after');
});

test('REQ-NFR-010 the harness keeps its fixture project under the repository tests/.artifacts, not under src', async () => {
  await open(objPage, '/start?all=1');
  const vPath = objPage.getByTestId(/^project-\d+-path$/).first();
  await expect(vPath).toBeVisible({ timeout: 20_000 });
  const vShown = (await vPath.getAttribute('title')) ?? '';
  expect(vShown).toBe(path.join(REPO, 'tests', '.artifacts', 'verify', 'fixtures', 'web-harness-default', 'DefaultApp'));
  expect(existsSync(path.join(REPO, 'src', 'tests'))).toBe(false);
});

test('REQ-UI-005 a long path in Project folders and on Start wraps at its separators with the full path in its title', async () => {
  for (const vSize of [DESKTOP, PHONE]) {
    await objPage.setViewportSize(vSize);
    await open(objPage, '/start?all=1');
    const vRowPath = objPage.getByTestId(/^project-\d+-path$/).first();
    await expect(vRowPath).toBeVisible();
    expect(await isClipped(vRowPath), `Start row path at ${vSize.width}`).toBe(false);
    await expect(async () => {
      if (!(await objPage.getByTestId('folders-dialog').isVisible())) await objPage.getByTestId('manage-folders').first().click();
      await expect(objPage.getByTestId('folders-dialog')).toBeVisible({ timeout: 2_500 });
    }).toPass({ timeout: 20_000 });
    const vFolder = objPage.getByTestId(/^folder-path-\d+$/).first();
    await expect(vFolder).toBeVisible();
    const vFull = (await vFolder.getAttribute('title')) ?? '';
    expect(vFull.length).toBeGreaterThan(40);
    // The full path is what is read and copied; only the line breaks differ.
    expect((await vFolder.innerText()).replace(/\s+/g, '')).toBe(vFull);
    expect(await isClipped(vFolder), `folder path at ${vSize.width}`).toBe(false);
    const vBox = await vFolder.boundingBox();
    expect(vBox!.x + vBox!.width).toBeLessThanOrEqual(vSize.width);
    await objPage.getByTestId('folders-dialog-close').click();
  }
  await objPage.setViewportSize(DESKTOP);
});

test('REQ-UI-073 at 390px the menu bar keeps "Chatur" and "Project:" whole, with every menu still in the window', async () => {
  await objPage.setViewportSize(PHONE);
  await open(objPage, '/');
  for (const vId of ['wordmark', 'project-switch-label', 'project-switch-name']) {
    const vEl = objPage.getByTestId(vId).first();
    await expect(vEl, vId).toBeVisible();
    // A long project name may end in "…" (its whole name is in the switcher's title); the two words never may.
    if (vId !== 'project-switch-name') expect(await isClipped(vEl), `${vId} clipped`).toBe(false);
    const vBox = await vEl.boundingBox();
    expect(vBox!.width, `${vId} width`).toBeGreaterThan(10);
  }
  await expect(objPage.getByTestId('project-switch-name')).toHaveText('DefaultApp');
  expect(await isClipped(objPage.getByTestId('project-switch-name')), 'a short name is shown whole').toBe(false);
  expect((await objPage.getByTestId('wordmark').first().innerText()).trim()).toBe('Chatur');
  for (const vMenu of ['file', 'edit', 'view', 'project', 'tools', 'help']) {
    const vBox = await objPage.getByTestId(`menu-${vMenu}`).boundingBox();
    expect(vBox, vMenu).not.toBeNull();
    expect(vBox!.x + vBox!.width, `${vMenu} right edge`).toBeLessThanOrEqual(PHONE.width);
  }
  expect(await objPage.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(PHONE.width);
  await objPage.screenshot({ path: path.join(REPO, 'tests', '.artifacts', 'verify', 'walk-fixes-main-phone.png') });
  await objPage.setViewportSize(DESKTOP);
});

test('REQ-UI-081 Project ▸ the startup projects item and every Project menu item carry no three dots', async () => {
  await open(objPage, '/');
  const vItems = await openMenu(objPage, 'project');
  const vText = await vItems.innerText();
  expect(vText).not.toMatch(/…|\.\.\./);
  const vStartup = objPage.getByTestId('menu-project-multiple-startup');
  if (await vStartup.count()) await expect(vStartup).toHaveText('Multiple startup projects');
  await objPage.keyboard.press('Escape');
});

test('REQ-UI-073 Project ▸ Build, Run and Stop show this machine\'s shortcuts, and the keys do what the items do', async () => {
  await open(objPage, '/');
  const vItems = await openMenu(objPage, 'project');
  const [vBuild, vRun, vStop] = IS_MAC ? ['⌘B', '⌘R', '⇧⌘R'] : ['Ctrl+B', 'Ctrl+R', 'Ctrl+Shift+R'];
  await expect(objPage.getByTestId('menu-project-build-shortcut')).toHaveText(vBuild);
  await expect(objPage.getByTestId('menu-project-run-shortcut')).toHaveText(vRun);
  await expect(objPage.getByTestId('menu-project-stop-shortcut')).toHaveText(vStop);
  // Choose the plain net10.0 web fixture, never the Mac Catalyst one: the key builds whatever is chosen.
  const vWeb = vItems.getByText('Web harness', { exact: false }).first();
  await expect(vWeb).toBeVisible({ timeout: 20_000 });
  await vWeb.click();
  await objPage.keyboard.press('Escape').catch(() => undefined);
  await objPage.waitForTimeout(800);

  const vModifier = IS_MAC ? 'Meta' : 'Control';
  await objPage.evaluate(() => { (window as unknown as { chaturMarker: number }).chaturMarker = 42; });
  const vStatus = objPage.getByTestId('output-status');
  const vBefore = (await vStatus.innerText()).trim();

  // ⌘R / Ctrl+R runs, and the page is not reloaded by the browser.
  await objPage.locator('body').click({ position: { x: 5, y: 300 } }).catch(() => undefined);
  await objPage.keyboard.press(`${vModifier}+KeyR`);
  await expect(vStatus).not.toHaveText(vBefore, { timeout: 30_000 });
  expect(await objPage.evaluate(() => (window as unknown as { chaturMarker?: number }).chaturMarker)).toBe(42);
  // ⇧⌘R / Ctrl+Shift+R stops while it runs (or it has already ended): either way nothing is left busy.
  await objPage.keyboard.press(`${vModifier}+Shift+KeyR`);
  expect(await objPage.evaluate(() => (window as unknown as { chaturMarker?: number }).chaturMarker)).toBe(42);
  await expect(objPage.getByTestId('menu-project-build')).toBeEnabled({ timeout: 120_000 }).catch(() => undefined);
  await expect(async () => {
    const vItems2 = await openMenu(objPage, 'project');
    await expect(vItems2.getByTestId('menu-project-stop')).toHaveAttribute('data-disabled', /.*/, { timeout: 2_000 });
    await objPage.keyboard.press('Escape');
  }).toPass({ timeout: 120_000 });
  const vAfterRun = (await vStatus.innerText()).trim();

  // ⌘B / Ctrl+B builds.
  await objPage.keyboard.press(`${vModifier}+KeyB`);
  await expect(vStatus).toHaveText(/building|build passed|build failed/, { timeout: 60_000 });
  await expect(vStatus).toHaveText(/build passed|build failed/, { timeout: 180_000 });
  expect(await objPage.evaluate(() => (window as unknown as { chaturMarker?: number }).chaturMarker)).toBe(42);
  console.log(`status before ${vBefore} · after run+stop ${vAfterRun} · after build ${(await vStatus.innerText()).trim()}`);
});

test('REQ-UI-017 Prerequisites shows the Finder and Homebrew note on a Mac only', async () => {
  await open(objPage, '/prerequisites');
  await expect(objPage.getByTestId('page-heading').or(objPage.locator('h1')).first()).toBeVisible({ timeout: 30_000 });
  if (IS_MAC) await expect(objPage.getByTestId('path-note')).toBeVisible();
  else await expect(objPage.getByTestId('path-note')).toHaveCount(0);
});

test('REQ-FN-002 Settings ▸ Account shows the signed-in account and this machine\'s device id', async () => {
  await open(objPage, '/settings/account');
  const vPanel = objPage.getByTestId('account-panel');
  await expect(vPanel).not.toContainText('Not signed in');
  await expect(objPage.getByTestId('account-email')).toHaveText(EMAIL);
  await expect(objPage.getByTestId('account-name')).toHaveText('Mac Walk');
  await expect(objPage.getByTestId('machine-panel')).not.toContainText('not read yet');
  await expect(objPage.getByTestId('device-id')).toHaveText(/^[0-9a-f]{32}$/);
});

test('REQ-UI-037 a page that opens moves focus to its heading but draws no box round it; a control keeps its ring', async () => {
  for (const vRoute of ['/settings/providers', '/settings/account', '/prerequisites', '/processes']) {
    await open(objPage, vRoute);
    const vFocus = await objPage.evaluate(() => {
      const vEl = document.activeElement as HTMLElement | null;
      if (!vEl) return null;
      const vStyle = getComputedStyle(vEl);
      return { tag: vEl.tagName, outline: vStyle.outlineStyle, width: vStyle.outlineWidth, shadow: vStyle.boxShadow };
    });
    if (vFocus?.tag === 'H1') {
      expect(vFocus.outline === 'none' || vFocus.width === '0px', `${vRoute} heading outline ${JSON.stringify(vFocus)}`).toBe(true);
    }
  }
  // A real keyboard focus on a control still shows: Tab from the heading to the first control after it and read its ring.
  await open(objPage, '/settings/appearance');
  await objPage.keyboard.press('Tab');
  const vRing = await objPage.evaluate(() => {
    const vEl = document.activeElement as HTMLElement | null;
    if (!vEl || vEl === document.body) return 'nothing focused';
    const vStyle = getComputedStyle(vEl);
    return vStyle.outlineStyle !== 'none' && vStyle.outlineWidth !== '0px' ? 'outline' : vStyle.boxShadow !== 'none' ? 'ring' : `none on ${vEl.tagName}`;
  });
  expect(['outline', 'ring']).toContain(vRing);
});

test('REQ-UI-038 light Amber text reaches 4.5:1 where the walk measured less', async () => {
  await objPage.setViewportSize(DESKTOP);
  await open(objPage, '/settings/providers');
  await setLight(objPage);
  // The active nav entry: accent-coloured text on the accent tint (was 3.72).
  const vActive = objPage.locator('[aria-current=page], [data-active=true]').filter({ hasText: /Model providers/ }).first();
  if (await vActive.count()) expect(await contrastOf(vActive), 'active nav entry').toBeGreaterThanOrEqual(4.5);
  // White on the primary button (was 4.46).
  await open(objPage, '/');
  await setLight(objPage);
  const vRunButton = objPage.getByRole('button', { name: 'Run', exact: true }).first();
  expect(await contrastOf(vRunButton), 'Run button').toBeGreaterThanOrEqual(4.5);
  // A warning badge's text on its own tint (was 4.37 against white and ~3.5 on the tint).
  await open(objPage, '/licence');
  const vBadges = objPage.locator('.bg-alert-warning-bg');
  const vCount = await vBadges.count();
  for (let vIndex = 0; vIndex < vCount; vIndex++) {
    if (!(await vBadges.nth(vIndex).isVisible())) continue;
    expect(await contrastOf(vBadges.nth(vIndex)), `warning badge ${await vBadges.nth(vIndex).innerText()}`).toBeGreaterThanOrEqual(4.5);
  }
  // The link to the measurements screen on Settings ▸ Measurements: primary text on the page (was 4.26).
  await open(objPage, '/settings/measurements');
  const vLink = objPage.getByTestId('open-measurements-screen');
  if (await vLink.count()) expect(await contrastOf(vLink), 'measurements link').toBeGreaterThanOrEqual(4.5);
});

test('TR-026 Settings ▸ Routing tier pickers keep a w-40 button and their options sit on one line at 1280 and 390', async () => {
  for (const vSize of [DESKTOP, PHONE]) {
    await objPage.setViewportSize(vSize);
    await open(objPage, '/settings/routing');
    const vButton = objPage.getByTestId('analyst-tier-button');
    await expect(vButton).toBeVisible({ timeout: 30_000 });
    // Back from the w-64 workaround (256 px) to w-40; the table cell's padding takes it a little under 160.
    const vButtonWidth = Math.round((await vButton.boundingBox())!.width);
    expect(vButtonWidth, 'button width').toBeLessThanOrEqual(160);
    await vButton.scrollIntoViewIfNeeded();
    await vButton.click();
    const vPop = objPage.getByTestId('analyst-tier-pop');
    await expect(vPop).toBeVisible();
    for (const vTier of [1, 2, 3]) {
      const vOption = objPage.getByTestId(`analyst-tier-${vTier}`);
      // The lines the option's words sit on: the text's own boxes only (not its tick icon), tops within 4 px are one line.
      const vLines = await vOption.evaluate((aEl) => {
        const vTops: number[] = [];
        const vWalker = document.createTreeWalker(aEl, NodeFilter.SHOW_TEXT);
        for (let vNode = vWalker.nextNode(); vNode; vNode = vWalker.nextNode()) {
          if (!(vNode.textContent ?? '').trim()) continue;
          const vRange = document.createRange();
          vRange.selectNodeContents(vNode);
          for (const vRect of Array.from(vRange.getClientRects())) {
            if (vRect.width > 0 && !vTops.some((t) => Math.abs(t - vRect.top) < 4)) vTops.push(vRect.top);
          }
        }
        return vTops.length;
      });
      expect(vLines, `Tier ${vTier} at ${vSize.width}`).toBe(1);
      const vBox = await vOption.boundingBox();
      expect(vBox!.x + vBox!.width, `Tier ${vTier} right edge at ${vSize.width}`).toBeLessThanOrEqual(vSize.width);
    }
    const vPopBox = await vPop.boundingBox();
    console.log(`TR-026 at ${vSize.width}: button ${vButtonWidth}, list ${Math.round(vPopBox!.width)} wide`);
    expect(vPopBox!.width, 'the list grows past its button').toBeGreaterThan(vButtonWidth);
    await objPage.keyboard.press('Escape');
  }
  await objPage.setViewportSize(DESKTOP);
});

test('TR-025 at 390px File ▸ Recent projects ▸ with a name that wraps stays 8 px inside the window', async () => {
  // The names of TR-025's repro (one wraps to two lines at 390 px), each a folder opened through File ▸ Open a folder.
  // The same check as workbench-menus.spec.ts "REQ-UI-073 at 390px File ▸ Recent projects ▸ …", whose fixture needs git.
  const vRoot = path.join(REPO, 'tests', '.artifacts', 'helper-a', 'recent');
  // The last name is long enough that the list has room on neither side of File at 390 px and must wrap and be pulled
  // back, the case TR-025 is about (with the two-row menu bar the six short names alone fit to the right).
  for (const vName of ['WbAFilesApp', 'workbench-b', 'Fixture', 'ReportRealApp', 'reportspec-proj', 'SetEstFixture', 'report-spec-project-with-a-long-name-that-wraps']) {
    const vFolder = path.join(vRoot, vName);
    mkdirSync(vFolder, { recursive: true });
    writeFileSync(path.join(vFolder, 'readme.txt'), 'TR-025 fixture\n');
    await open(objPage, '/');
    await openMenu(objPage, 'file');
    await objPage.getByTestId('menu-file-open-folder').click();
    await expect(objPage.getByTestId('open-project-dialog')).toBeVisible();
    await objPage.getByTestId('open-project-path').fill(vFolder);
    await objPage.getByTestId('open-project-go').click();
    await expect(objPage.getByTestId('project-switch-name')).toHaveText(vName, { timeout: 20_000 });
  }
  await objPage.setViewportSize({ width: 390, height: 800 });
  await open(objPage, '/');
  // REQ-UI-073: with that long project name open, the first row still holds the name, the switcher, the account and
  // the light/dark button (the name is shortened with "…"); only the menus take the second row.
  const vTops: Record<string, number> = {};
  for (const vId of ['wordmark', 'project-switch', 'signed-in', 'theme-toggle']) vTops[vId] = (await objPage.getByTestId(vId).first().boundingBox())!.y;
  const vMenusTop = (await objPage.getByTestId('menu-file').boundingBox())!.y;
  for (const [vId, vTop] of Object.entries(vTops)) {
    expect(Math.abs(vTop - vTops['wordmark']), `${vId} on the first row (${JSON.stringify(vTops)})`).toBeLessThan(12);
    expect(vMenusTop, `menus below ${vId}`).toBeGreaterThan(vTop);
  }
  expect(await objPage.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(390);
  await objPage.screenshot({ path: path.join(REPO, 'tests', '.artifacts', 'verify', 'walk-fixes-main-phone-long-name.png') });
  await openMenu(objPage, 'file');
  const vList = objPage.getByTestId('menu-file-recent-list');
  await expect(async () => {
    if (!(await vList.isVisible())) await objPage.getByTestId('menu-file-recent').click();
    await expect(vList).toBeVisible({ timeout: 2_500 });
  }).toPass({ timeout: 30_000 });
  await objPage.waitForTimeout(500);
  const vBox = (await vList.boundingBox())!;
  console.log(`TR-025 at 390: recent list x ${vBox.x.toFixed(3)}, right edge ${(vBox.x + vBox.width).toFixed(3)} (limit 382.5)`);
  await objPage.screenshot({ path: path.join(REPO, 'tests', '.artifacts', 'verify', 'walk-fixes-TR-025-file-recent-390.png') });
  expect(vBox.x, 'left edge at least 8 px inside').toBeGreaterThanOrEqual(8);
  expect(vBox.x + vBox.width, 'right edge at most 382 (390 - 8)').toBeLessThanOrEqual(382.5);
});
