// Acceptance tests: Settings ▸ Appearance (REQ-UI-037, REQ-UI-038). Black-box, web harness.
import { REPO_ROOT } from './support/verify-settings';
import { test, expect, Page } from '@playwright/test';
import { mkdirSync, writeFileSync } from 'fs';
import { signIn } from './support/auth';
// @ts-expect-error the framework's mask module has no type file
import { guardScreenshots } from '../../.tfcore/utils/tf-secret-mask.mjs';
import { restartHarness } from './support/restart';
import { query, run } from './support/db';

const DIR = `${REPO_ROOT}/tests/.artifacts/verify/fixtures/settings-appearance`;
mkdirSync(DIR, { recursive: true });

test.beforeEach(async ({ page }) => {
  test.setTimeout(300_000);
  guardScreenshots(page);
  await signIn(page, 'Yolo');
});

async function open(aPage: Page, aPath: string, aReady: string): Promise<void> {
  await aPage.goto(aPath, { waitUntil: 'domcontentloaded' });
  await expect(aPage.getByTestId(aReady)).toBeVisible({ timeout: 90_000 });
  await aPage.waitForTimeout(2000);
}

const look = (aPage: Page) => aPage.evaluate(() => ({ theme: document.documentElement.getAttribute('data-theme'), dark: document.documentElement.classList.contains('dark') }));

async function chooseMode(aPage: Page, aDark: boolean): Promise<void> {
  await aPage.getByTestId('mode-button').click();
  await aPage.getByTestId(aDark ? 'mode-dark' : 'mode-light').click();
}

async function reset(aPage: Page): Promise<void> {
  await open(aPage, '/settings/appearance', 'theme-panel');
  await aPage.getByTestId('reset-appearance').click();
  await expect.poll(() => look(aPage), { timeout: 15_000 }).toEqual({ theme: 'amber', dark: true });
}

test('REQ-UI-037 a choice changes a second open appearance page at once and is still there after the app restarts', async ({ page, context }) => {
  await reset(page);
  const vOther = await context.newPage();
  try {
    await open(vOther, '/settings/appearance', 'theme-panel');

    await page.getByTestId('theme-teal').click();
    await expect.poll(() => look(vOther), { timeout: 15_000 }).toEqual({ theme: 'teal', dark: true });
    await expect(vOther.getByTestId('theme-teal-tick'), 'the other window ticks the chosen theme').not.toHaveClass(/opacity-0/);
    await expect(vOther.getByTestId('theme-amber-tick')).toHaveClass(/opacity-0/);
    await expect(vOther.getByTestId('preview-theme')).toContainText('teal · dark');

    await chooseMode(page, false);
    await expect.poll(() => look(vOther), { timeout: 15_000 }).toEqual({ theme: 'teal', dark: false });
    await expect(vOther.getByTestId('preview-theme')).toContainText('teal · light');
    await expect(vOther.getByTestId('mode-button')).toContainText('Light');
    await vOther.screenshot({ path: `${DIR}/UI-037-other-window.png`, fullPage: true });
    await vOther.close();

    await restartHarness();
    await signIn(page, 'Yolo');
    await open(page, '/settings/appearance', 'theme-panel');
    await expect.poll(() => look(page), { timeout: 15_000 }).toEqual({ theme: 'teal', dark: false });
    await expect(page.getByTestId('theme-teal-tick')).not.toHaveClass(/opacity-0/);
    await expect(page.getByTestId('preview-theme')).toContainText('teal · light');
  } finally {
    await reset(page);
  }
});

const tokens = () => Object.fromEntries(['bg', 'card', 'fg', 'dim', 'faint', 'line', 'line2', 'soft', 'hover', 'accent', 'accentFg', 'accentSoft'].map((t) => [t, 'oklch(0.5 0.1 200)']));
const BROKEN: { name: string; text: string; reason: RegExp }[] = [
  { name: 'brokennotjson', text: '{ "light": ', reason: /not a valid theme file/i },
  { name: 'brokenarray', text: '[1, 2]', reason: /light/i },
  { name: 'brokenmissing', text: JSON.stringify({ light: tokens() }), reason: /dark/i },
  { name: 'brokennumber', text: JSON.stringify({ light: { ...tokens(), radius: 5 }, dark: tokens() }), reason: /radius/i },
  { name: 'brokencss', text: JSON.stringify({ light: tokens(), dark: { ...tokens(), bg: 'red} body{display:none' } }), reason: /not a colour/i },
];

test('REQ-UI-038 a broken theme file is refused with its reason and the page carries on', async ({ page }) => {
  try {
    await open(page, '/settings/appearance', 'theme-panel');
    const vCount = await page.getByTestId('theme-count').innerText();
    for (const vBroken of BROKEN) {
      const vFile = `${DIR}/${vBroken.name}.json`;
      writeFileSync(vFile, vBroken.text);
      await open(page, '/settings/appearance', 'theme-panel');
      await page.getByTestId('add-theme').click();
      await page.locator('input[data-testid="theme-file-path"], [data-testid="theme-file-path"] input').first().fill(vFile);
      await page.getByTestId('theme-add-confirm').click();
      await expect(page.getByTestId('theme-add-error'), vBroken.name).toContainText(vBroken.reason, { timeout: 15_000 });
      expect(query('SELECT Name FROM Theme WHERE Name = ?', vBroken.name), vBroken.name).toHaveLength(0);
      await open(page, '/settings/appearance', 'theme-panel');
      await expect(page.getByTestId('theme-count')).toHaveText(vCount);
      await expect(page.locator('#blazor-error-ui')).toBeHidden();
    }
  } finally {
    for (const vBroken of BROKEN) run('DELETE FROM Theme WHERE Name = ?', vBroken.name);
  }
});
