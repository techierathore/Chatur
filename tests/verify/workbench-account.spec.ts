// REQ-FN-008: a project opens on the signed-in account's own conversation, and an account that never chatted there
// starts an empty one. Black-box, web harness, two test accounts on one scratch folder. The model is the local
// stand-in of support/stub-model.ts: what is observed is whose conversation shows, not what a model says.
import { test, expect, Page } from '@playwright/test';
import { join } from 'path';
import { signIn } from './support/auth';
import { removeProjectsUnder, scratchDir } from './support/cleanup';
import { put } from './support/workbench-b';
import { startStubModel, ensureStubProvider, chooseStubModel, removeStubProvider } from './support/stub-model';

test.describe.configure({ timeout: 240_000 });

const thread = (aPage: Page) => aPage.getByTestId('conversation-thread');

/** Opens a folder on the Workbench through Start's dialog, from the first-run cards or the recent list, whichever Start shows. */
async function openFolder(aPage: Page, aPath: string): Promise<void> {
  await aPage.goto('/start?all=1', { waitUntil: 'networkidle' });
  const vDialog = aPage.getByTestId('open-project-dialog');
  await expect(async () => {
    if (!(await vDialog.isVisible())) {
      await aPage.getByTestId((await aPage.getByTestId('empty-start').isVisible()) ? 'way-open-folder' : 'open-folder').click();
    }
    await expect(vDialog).toBeVisible({ timeout: 2_500 });
  }).toPass({ timeout: 30_000 });
  await aPage.getByTestId('open-project-path').fill(aPath);
  await aPage.getByTestId('open-project-go').click();
  const vAsk = aPage.getByTestId('open-project-no-solution-go');
  const vName = aPage.getByTestId('project-switch-name');
  await expect(async () => {
    if (await vAsk.isVisible()) await vAsk.click();
    await expect(vName).toHaveText(aPath.split(/[\\/]/).pop()!, { timeout: 2_500 });
  }).toPass({ timeout: 40_000 });
}

/** Signs out from the Workbench's account menu, then signs in as this test user. */
async function switchAccount(aPage: Page, aUser: 'Owner' | 'Second'): Promise<void> {
  await aPage.goto('/');
  await expect(async () => {
    if (!(await aPage.getByTestId('account-pop').isVisible())) await aPage.getByTestId('account').click();
    await expect(aPage.getByTestId('sign-out')).toBeVisible({ timeout: 2_500 });
  }).toPass({ timeout: 30_000 });
  await aPage.getByTestId('sign-out').click();
  await expect(aPage).toHaveURL(/\/sign-in/, { timeout: 30_000 });
  await signIn(aPage, aUser);
}

test('REQ-FN-008 the account\'s own conversation is there when the project opens, and an account that never chatted there starts an empty one', async ({ page }) => {
  const vRoot = scratchDir(`own-chat-${Date.now()}`);
  const vAsked = `Only the owner asked this ${Date.now()}`;
  put(join(vRoot, 'notes.txt'), 'hello = 1\n');
  const vStub = await startStubModel('read-file', { path: 'notes.txt' });
  const open = () => openFolder(page, vRoot);
  try {
    await signIn(page, 'Owner');
    await ensureStubProvider(page, vStub);
    await open();
    await chooseStubModel(page);
    await page.getByTestId('ask-input').fill(vAsked);
    await page.getByTestId('send').click();
    await expect(thread(page)).toContainText('Understood.', { timeout: 60_000 });

    // opened again: the same conversation, with no step taken to find it
    await page.goto('/start?all=1');
    await open();
    await expect(thread(page)).toContainText(vAsked, { timeout: 30_000 });

    // another account on the same folder: nothing of it
    await switchAccount(page, 'Second');
    await open();
    await expect(page.getByTestId('ask-input')).toBeEnabled({ timeout: 30_000 });
    await expect(thread(page)).toBeVisible();
    await expect(page.locator('[data-testid^="msg-"]')).toHaveCount(0);
    await expect(thread(page)).not.toContainText(vAsked);

    // and the first account still finds its own
    await switchAccount(page, 'Owner');
    await open();
    await expect(thread(page)).toContainText(vAsked, { timeout: 30_000 });
  } finally {
    await removeStubProvider(page);
    removeProjectsUnder(vRoot);
    await vStub.close();
  }
});
