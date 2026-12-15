// The providers here are loopback-only. No subscription, provider key or model balance is required.
import { expect, Page, test } from '@playwright/test';
import { basename } from 'node:path';
import { signIn } from './support/auth';
import { removeProjectsUnder, scratchDir } from './support/cleanup';
import { dbPath, restore, ROLE_TABLES, snapshot } from './support/db';
import { closedAddress } from './support/net';
import { chooseStubModel, ensureStubProvider, removeStubProvider, startStubModel, startTextModel, STUB_MODEL, STUB_PROVIDER_NAME } from './support/stub-model';
import { openByDialog } from './support/workbench-b';

test.describe.configure({ timeout: 150_000 });

/** Open an isolated project with no earlier conversation or model override. */
async function startChat(aPage: Page, aFolder: string, aRole: string) {
  await openByDialog(aPage, 'open-folder', aFolder, basename(aFolder));
  await aPage.getByTestId('agent-pick').click();
  await aPage.getByTestId(`agent-${aRole}`).click();
  await aPage.getByTestId('new-chat').click();
  await expect(aPage.getByTestId('conversation-thread').locator('.msg')).toHaveCount(0);
}

/** A correction produced through the real tool must have a dated explanation and the new wording. */
test('REQ-UI-034 LocalCorrection', async ({ page }) => {
  await signIn(page, 'Yolo');
  const vBefore = snapshot([...ROLE_TABLES, 'Correction']);
  const vFolder = scratchDir(`LocalCorrection-${Date.now()}`);
  const vReason = `Record the project scope ${Date.now()}`;
  const vWording = 'Designs the solution and records its project scope.';
  const vStub = await startStubModel('correct-wording', { kind: 'role', target: 'architect', wording: vWording, reason: vReason });
  try {
    await ensureStubProvider(page, vStub);
    await startChat(page, vFolder, 'architect');
    await chooseStubModel(page);
    await page.getByTestId('ask-input').fill('Correct your role wording to include the project scope.');
    await page.getByTestId('send').click();
    await expect.poll(() => vStub.calls[0]).toBe('tool:correct-wording');
    await expect(page.getByTestId('ask-input')).toBeEnabled({ timeout: 15_000 });
    await page.goto('/settings/corrections');
    const vRow = page.getByTestId('corrections-table').getByRole('row').filter({ hasText: vReason });
    await expect(vRow).toContainText(/architect/i);
    await expect(vRow).toContainText(new Date().toLocaleDateString('en-GB', { dateStyle: 'medium' }));
    await expect(page.getByTestId('correction-diff')).toContainText(vWording);
  } finally {
    await vStub.close();
    await removeStubProvider(page);
    restore(vBefore);
    removeProjectsUnder(vFolder, dbPath());
  }
});

/** Set up a first choice which exists in the picker but cannot answer on this machine. */
async function addUnavailable(aPage: Page, aName: string) {
  await aPage.getByTestId('add-provider').click();
  await aPage.getByTestId('field-name').fill(aName);
  await aPage.getByTestId('field-connector-button').click();
  await aPage.getByTestId('connector-ollama').click();
  await aPage.getByTestId('field-address').fill(await closedAddress());
  await aPage.getByTestId('dialog-add').click();
  await expect(aPage.getByTestId('providers-table')).toContainText(aName, { timeout: 20_000 });
}

/** Configure the chain through Settings, not by asking for a specific model in the composer. */
async function setChain(aPage: Page, aName: string) {
  await aPage.goto('/settings/routing', { waitUntil: 'networkidle' });
  const vRows = aPage.locator('[data-testid^="tier-3-row-"]');
  await expect(aPage.getByTestId('tier-3-add')).toBeVisible();
  for (let vCount = await vRows.count(); vCount > 0; vCount--) {
    await aPage.getByTestId(`tier-3-remove-${vCount}`).click();
    await expect(vRows).toHaveCount(vCount - 1);
  }
  for (const vChoice of [`${aName} (${aName})`, `${STUB_MODEL} (${STUB_PROVIDER_NAME})`]) {
    await aPage.getByTestId('tier-3-add').click();
    await aPage.getByTestId('tier-3-add-pop').getByText(vChoice, { exact: true }).click();
  }
  await expect(vRows.nth(0)).toContainText(aName);
  await expect(vRows.nth(1)).toContainText(STUB_MODEL);
  await aPage.getByTestId('analyst-tier-button').click();
  await aPage.getByTestId('analyst-tier-3').click();
  await expect(aPage.getByTestId('analyst-tier-button')).toContainText('3');
}

/** An unavailable first choice must be reported before the fallback's named answer appears. */
test('REQ-FN-021 LocalFallback', async ({ page }) => {
  await signIn(page, 'Owner');
  const vBefore = snapshot(['RoutingSetting', ...ROLE_TABLES]);
  const vFolder = scratchDir(`LocalFallback-${Date.now()}`);
  const vName = `unavailable-${Date.now()}`;
  const vStub = await startTextModel();
  try {
    await ensureStubProvider(page, vStub);
    await addUnavailable(page, vName);
    await setChain(page, vName);
    await startChat(page, vFolder, 'analyst');
    await expect(page.getByTestId('model-pick')).toContainText('Automatic');
    await page.getByTestId('ask-input').fill('Give a two-part reply.');
    await page.getByTestId('send').click();
    const vActivity = page.getByTestId('activity-step').filter({ hasText: vName });
    await expect(vActivity.first()).toContainText(/limited or unavailable/i, { timeout: 60_000 });
    const vReply = page.getByTestId('conversation-thread').locator('.msg.agent').last();
    await expect(vReply.locator('.said')).toContainText('second part', { timeout: 15_000 });
    await expect(vReply.locator('.model')).toContainText(STUB_MODEL);
    expect(vStub.calls).toContain('text');
  } finally {
    await vStub.close();
    await removeStubProvider(page);
    restore(vBefore);
    removeProjectsUnder(vFolder, dbPath());
    const vRemove = page.getByTestId(`remove-${vName}`);
    if (await vRemove.isVisible()) await vRemove.click();
  }
});
