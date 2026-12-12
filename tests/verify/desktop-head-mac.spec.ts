// The (Mac) variants of the desktop-head tests (desktop-head.spec.ts, which are the (Windows) ones and need the Windows
// app over CDP). On a Mac there is no Windows head, so these run the same rows against the web harness, which is the
// same Chatur.Core and ChaturUI: the harness shows a secondary window's page in the same tab (HarnessSecondaryWindow),
// so what is proved here is that every menu item reaches its page, that the page names itself, that Close and the
// keyboard shortcut work, and that the data stays under tests/.artifacts. That the page opens in a window of its own
// is proved only by the (Windows) tests, and the title of each (Mac) test says it runs in the same tab.
// Runs whenever CDP_URL is empty (a desktop head, when named, is run by desktop-head.spec.ts instead).
import { REPO_ROOT, baseUrl, cdpUrl } from './support/verify-settings';
import { test, expect, Page } from '@playwright/test';
import { existsSync, statSync } from 'fs';
import * as path from 'path';
import { signIn } from './support/auth';
import { ROOT as FIXTURE_ROOT, NAME as FIXTURE_PROJECT, openProject, resetFixture } from './support/workbench-a';
import { HARNESS_DATA, INSTALL_DB, dbPath } from './support/db';

test.skip(!!cdpUrl(), 'a desktop head is named in CDP_URL: its own (Windows) tests run in desktop-head.spec.ts');
test.describe.configure({ timeout: 180_000 });

const PAGES: { ids: string; menu: string; item: string; route: string; title: string }[] = [
  { ids: 'REQ-FN-011 REQ-UI-017 REQ-UI-018 REQ-FN-012 REQ-FN-013', menu: 'menu-project', item: 'menu-project-prerequisites', route: '/prerequisites', title: 'Prerequisites' },
  { ids: 'REQ-UI-042 REQ-UI-043 REQ-UI-044 REQ-FN-047 REQ-FN-048', menu: 'menu-project', item: 'menu-project-repository', route: '/repository', title: 'Repository' },
  { ids: 'REQ-FN-014 REQ-FN-015 REQ-FN-016 REQ-FN-017 REQ-UI-019 REQ-UI-020', menu: 'menu-tools', item: 'menu-tools-settings', route: '/settings/providers', title: 'Model providers' },
  { ids: 'REQ-FN-018 REQ-FN-019 REQ-FN-020 REQ-FN-021 REQ-FN-022 REQ-FN-023', menu: 'menu-tools', item: 'menu-tools-nav-routing', route: '/settings/routing', title: 'Routing' },
  { ids: 'REQ-UI-025 REQ-UI-026 REQ-FN-028 REQ-FN-029 REQ-UI-027 REQ-UI-028 REQ-UI-029 REQ-UI-030 REQ-FN-030', menu: 'menu-tools', item: 'menu-tools-nav-agents', route: '/settings/agents', title: 'Agents' },
  { ids: 'REQ-UI-034 REQ-FN-037 REQ-FN-038 REQ-FN-039', menu: 'menu-tools', item: 'menu-tools-nav-corrections', route: '/settings/corrections', title: 'Corrections' },
  { ids: 'REQ-FN-040 REQ-FN-041 REQ-FN-042 REQ-FN-043 REQ-UI-035 REQ-UI-036', menu: 'menu-tools', item: 'menu-tools-nav-measurements', route: '/settings/measurements', title: 'Measurements' },
  { ids: 'REQ-UI-037 REQ-UI-038', menu: 'menu-tools', item: 'menu-tools-nav-appearance', route: '/settings/appearance', title: 'Appearance' },
];

let page: Page;

test.beforeAll(async ({ browser }) => {
  page = await browser.newPage({ baseURL: baseUrl() });
  await signIn(page, 'Owner');
  resetFixture();
});
test.afterAll(async () => { await page.close(); });

/** Opens the fixture project in the Workbench, the main window the menus belong to. */
async function onWorkbench(): Promise<void> {
  await openProject(page, FIXTURE_PROJECT);
  await expect(page.getByTestId('menubar')).toBeVisible({ timeout: 30_000 });
}

/** Clicks a menu item in the main window's menu bar. */
async function choose(aMenu: string, aItem: string): Promise<void> {
  await page.getByTestId(aMenu).click();
  await page.getByTestId(aItem).click();
}

for (const vPage of PAGES) {
  test(`REQ-FN-106 ${vPage.ids} ${vPage.title} opens from the main window's menu (Mac, same tab)`, async () => {
    await onWorkbench();
    await choose(vPage.menu, vPage.item);
    await expect(page).toHaveURL(new RegExp(`${vPage.route.replace(/\//g, '\\/')}$`), { timeout: 30_000 });
    await expect(page.getByTestId('window-title')).toHaveText(vPage.title, { timeout: 30_000 });
  });
}

test('REQ-UI-073 REQ-FN-106 Cmd+, in the main window opens Settings (Mac, same tab)', async () => {
  await onWorkbench();
  await page.getByTestId('wordmark').click(); // the key goes to the page itself; the name opens no menu
  await page.keyboard.press('Meta+Comma');
  await expect(page).toHaveURL(/\/settings\/providers$/, { timeout: 30_000 });
  await expect(page.getByTestId('window-title')).toBeVisible();
});

test('REQ-FN-106 the secondary page closes with its Close button and the main window is back (Mac, same tab)', async () => {
  await onWorkbench();
  await choose('menu-tools', 'menu-tools-settings');
  await expect(page).toHaveURL(/\/settings\/providers$/, { timeout: 30_000 });
  await page.getByTestId('close-window').click();
  await expect(page).toHaveURL(/\/$/, { timeout: 30_000 });
  await expect(page.getByTestId('menubar')).toBeVisible();
});

test('REQ-NFR-010 the harness under test keeps its database under tests/.artifacts and writes the signed-in account there (Mac)', async () => {
  // The owner's application-data folder is never opened, not even to read a timestamp: where the app writes is shown
  // by where this run's own sign-in and project were written.
  const vArtifacts = path.resolve(REPO_ROOT, 'tests', '.artifacts') + path.sep;
  expect(HARNESS_DATA.startsWith(vArtifacts), `harness data ${HARNESS_DATA} is under ${vArtifacts}`).toBe(true);
  expect(existsSync(INSTALL_DB), `the install database ${INSTALL_DB} exists`).toBe(true);
  const vAccountDb = dbPath();
  expect(vAccountDb.startsWith(vArtifacts), 'the signed-in account database is under tests/.artifacts').toBe(true);
  expect(existsSync(vAccountDb)).toBe(true);
  expect(statSync(vAccountDb).size).toBeGreaterThan(0);
  expect(FIXTURE_ROOT.startsWith(vArtifacts), 'the fixture project is under tests/.artifacts').toBe(true);
});
