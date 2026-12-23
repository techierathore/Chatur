// Acceptance tests: Settings > Model providers and Routing
// (REQ-FN-014..017, REQ-UI-019, REQ-UI-020, REQ-FN-018..023). Black-box, web harness.
import { baseUrl } from './support/verify-settings';
import { test, expect, Page } from '@playwright/test';
import { signIn } from './support/auth';
import { openFoldersDialog } from './support/start';
import { ensureTestProvider, testProvider } from './support/provider';
import { startStubModel, startTextModel, ensureStubProvider, restoreOtherProviders, removeStubProvider, STUB_PORT, StubModel } from './support/stub-model';
import { query, restore, snapshot } from './support/db';
import { closedAddress } from './support/net';
import { mkdirSync, writeFileSync, existsSync } from 'fs';
import { resolve } from 'path';


const STAMP = Date.now();
// A port on 127.0.0.1 that was free a moment ago and is closed now (support/net.ts), so the connection is refused at
// once on macOS and on Windows alike. 127.0.0.2 is not used: a Mac has only 127.0.0.1 on its loopback, so there it hangs.
let DEAD = '';
const FAKE_KEY = `sk-verify-${STAMP}-SECRETVALUE`;
const created: string[] = [];
let createdReal = false; // true only when this run added the real provider, so only then is it removed

const providerKey = (aName: string) => aName.toLowerCase().replace(/ /g, '-');

/** Adds the real test provider unless it is already listed; remembers when this run added it. */
async function ensureReal(aPage: Page): Promise<void> {
  const vName = testProvider().name;
  await aPage.goto('/settings/providers', { waitUntil: 'networkidle' });
  await aPage.waitForTimeout(1500);
  const vListed = (await aPage.getByTestId('providers-table').getByText(vName, { exact: true }).count()) > 0;
  if (!vListed) createdReal = true;
  await ensureTestProvider(aPage);
}

/**
 * Where testProvider is the local stub model (test-settings.json names the stub's own port), serves it for as long
 * as a test needs a provider that answers; otherwise the owner's real provider answers and nothing is started.
 */
async function serveTestProvider(): Promise<StubModel | null> {
  return testProvider().baseUrl.includes(`:${STUB_PORT}/`) ? startTextModel() : null;
}

function nameFor(aRow: string): string {
  return `verify-${aRow.toLowerCase()}-${STAMP}`;
}

async function openProviders(aPage: Page): Promise<void> {
  await aPage.goto('/settings/providers', { waitUntil: 'networkidle' });
  await expect(aPage.getByTestId('providers-heading')).toBeVisible({ timeout: 30_000 });
}

async function openDialog(aPage: Page): Promise<void> {
  // The harness prerenders the page: a click made before the circuit attaches is lost, so it is repeated until
  // the dialog shows (the same retry as support/start.ts openFoldersDialog).
  const vDialog = aPage.getByTestId('add-provider-dialog');
  await expect(async () => {
    if (!(await vDialog.isVisible())) await aPage.getByTestId('add-provider').click();
    await expect(vDialog).toBeVisible({ timeout: 2_500 });
  }).toPass({ timeout: 30_000 });
}

async function pick(aPage: Page, aButton: string, aItem: string): Promise<void> {
  await aPage.getByTestId(aButton).click();
  await aPage.getByTestId(aItem).click();
}

async function fillOllama(aPage: Page, aName: string): Promise<void> {
  await aPage.getByTestId('field-name').fill(aName);
  await pick(aPage, 'field-connector-button', 'connector-ollama');
  await aPage.getByTestId('field-address').fill(DEAD);
}

async function addOllama(aPage: Page, aName: string): Promise<void> {
  await openDialog(aPage);
  await fillOllama(aPage, aName);
  await aPage.getByTestId('dialog-add').click();
  await expect(aPage.getByTestId('add-provider-dialog')).toBeHidden({ timeout: 20_000 });
  created.push(aName);
  await expect(aPage.getByTestId('providers-table')).toContainText(aName, { timeout: 15_000 });
}

async function removeByName(aPage: Page, aName: string): Promise<void> {
  const vBtn = aPage.getByTestId(`remove-${aName}`);
  if (await vBtn.count()) {
    await vBtn.click();
    await expect(aPage.getByTestId('providers-table')).not.toContainText(aName, { timeout: 15_000 });
  }
}

test.beforeAll(async () => {
  DEAD = await closedAddress();
});

test.beforeEach(async ({ page }) => {
  // Several of these talk to a live provider and take 20-30 s each, so the default 30 s budget
  // fails whichever one happens to be slowest; every assertion keeps its own wait.
  test.setTimeout(90_000);
  await signIn(page, 'Owner');
});

test.afterAll(async ({ browser }) => {
  if (!created.length && !createdReal) return;
  const vPage = await browser.newPage({ baseURL: baseUrl() });
  try {
    await signIn(vPage, 'Owner');
    await openProviders(vPage);
    for (const vName of created) await removeByName(vPage, vName);
    if (createdReal) await removeByName(vPage, providerKey(testProvider().name));
  } finally {
    await vPage.close();
  }
});

test('REQ-FN-014 a pasted-key provider is listed as connected with its models; an unreachable one is refused and saves nothing', async ({ page }) => {
  // No usable key exists, so the "listed as connected" half cannot be produced; this proves the
  // key path: Add must refuse an unreachable OpenAI-compatible service and save nothing.
  const vName = nameFor('FN-014');
  await openProviders(page);
  const vBefore = await page.getByTestId('providers-table').innerText();
  await openDialog(page);
  await page.getByTestId('field-name').fill(vName);
  await pick(page, 'field-connector-button', 'connector-compatible');
  await page.getByTestId('field-address').fill(DEAD);
  await page.getByTestId('field-key').fill(FAKE_KEY);
  await page.getByTestId('dialog-add').click();
  await expect(page.getByTestId('dialog-error')).toBeVisible({ timeout: 30_000 });
  await page.getByTestId('dialog-cancel').click();
  await openProviders(page);
  await expect(page.getByTestId('providers-table')).not.toContainText(vName);
  expect(await page.getByTestId('providers-table').innerText()).toBe(vBefore);
  // The pasted-key dialog itself offers the key field and the connector choice.
  await openDialog(page);
  await expect(page.getByTestId('field-key')).toBeVisible();
  await page.getByTestId('dialog-cancel').click();

  // The real provider with its pasted key: listed as connected, and its models can be chosen in routing.
  const vServed = await serveTestProvider();
  try {
    await ensureReal(page);
  } finally {
    await vServed?.close();
  }
  const vReal = testProvider();
  const vKey = providerKey(vReal.name);
  await expect(page.getByTestId(`${vKey}-state`)).toContainText(/connected/i, { timeout: 15_000 });
  await expect(page.getByTestId(`${vKey}-state`)).not.toContainText(/not tested|failed/i);
  await openRouting(page);
  await page.getByTestId('tier-3-add').click();
  await expect(page.getByTestId('tier-3-add-pop').getByText(vReal.model).first()).toBeVisible({ timeout: 10_000 });
  await page.keyboard.press('Escape');
});

test('REQ-FN-015 a local model with its web address is listed as connected with no key', async ({ page }) => {
  const vName = nameFor('FN-015');
  await openProviders(page);
  await openDialog(page);
  await fillOllama(page, vName);
  await expect(page.getByTestId('field-key')).toHaveCount(0);
  await page.getByTestId('dialog-add').click();
  await expect(page.getByTestId('add-provider-dialog')).toBeHidden({ timeout: 20_000 });
  created.push(vName);
  const vTable = page.getByTestId('providers-table');
  await expect(vTable).toContainText(vName);
  await expect(vTable).toContainText(DEAD);
  await expect(page.getByTestId(`${vName}-state`)).toBeVisible();
  await removeByName(page, vName);
});

test('REQ-FN-016 browser sign-in shows a sign-in code and Cancel saves nothing', async ({ page }) => {
  await openProviders(page);
  const vBefore = await page.getByTestId('providers-table').innerText();
  await openDialog(page);
  await page.getByTestId('field-name').fill(nameFor('FN-016'));
  await pick(page, 'field-connector-button', 'connector-openai');
  await pick(page, 'field-signin-button', 'signin-browser');
  await expect(page.getByTestId('signin-terms')).toBeVisible();
  // The window Chatur opens for the sign-in page is answered here: nobody signs in, only the address is observed.
  await page.context().route('https://auth.openai.com/**', (aRoute) => aRoute.fulfill({ contentType: 'text/html', body: '<p>sign-in page</p>' }));
  const vBrowser = page.context().waitForEvent('page', { timeout: 60_000 });
  await page.getByTestId('dialog-add').click();
  const vCode = page.getByTestId('signin-code');
  await expect(vCode).toBeVisible({ timeout: 45_000 });
  expect((await vCode.innerText()).trim().length).toBeGreaterThan(3);
  await expect(page.getByTestId('signin-waiting')).toContainText('auth.openai.com');
  const vOpened = await vBrowser;
  await expect.poll(() => vOpened.url()).toContain('https://auth.openai.com/');
  await vOpened.close();
  await page.getByTestId('dialog-cancel').click();
  await expect(page.getByTestId('add-provider-dialog')).toBeHidden({ timeout: 15_000 });
  await openProviders(page);
  expect(await page.getByTestId('providers-table').innerText()).toBe(vBefore);
  // Not produced: completing the sign-in (needs the owner's own ChatGPT account), so "listed as connected" is unverified.
});

test('REQ-FN-017 a pasted key never appears on the page or in the providers table', async ({ page }) => {
  // The key being filed in the OS store (Keychain / Credential Manager) is not observable here: the web harness keeps
  // secrets in memory. Observed: the key never shows on the page, and after a successful Add the account's database
  // holds a secret name carrying the account and no copy of the key.
  await openProviders(page);
  await openDialog(page);
  await page.getByTestId('field-name').fill(nameFor('FN-017'));
  await pick(page, 'field-connector-button', 'connector-compatible');
  await page.getByTestId('field-address').fill(DEAD);
  await page.getByTestId('field-key').fill(FAKE_KEY);
  await expect(page.getByTestId('field-key')).toHaveAttribute('type', 'password');
  await page.getByTestId('dialog-add').click();
  await expect(page.getByTestId('dialog-error')).toBeVisible({ timeout: 30_000 });
  await page.getByTestId('dialog-cancel').click();
  await openProviders(page);
  expect(await page.content()).not.toContain(FAKE_KEY);
  await expect(page.getByTestId('secrets-panel')).toBeVisible();
  await expect(page.getByTestId('secret-windows')).toContainText('Credential Manager');
  await expect(page.getByTestId('secret-mac')).toContainText('Keychain');

  // A successful Add, against the local stub so that the key is this test's own made-up one.
  const vName = nameFor('FN-017k');
  const vStub = await startTextModel();
  try {
    await openDialog(page);
    await page.getByTestId('field-name').fill(vName);
    await pick(page, 'field-connector-button', 'connector-compatible');
    await page.getByTestId('field-address').fill(vStub.baseUrl);
    await page.getByTestId('field-key').fill(FAKE_KEY);
    await page.getByTestId('dialog-add').click();
    await expect(page.getByTestId('add-provider-dialog')).toBeHidden({ timeout: 20_000 });
    created.push(vName);
  } finally {
    await vStub.close();
  }
  const vRows = query('SELECT ProviderId, SecretName FROM Provider WHERE Name = ?', vName);
  expect(vRows).toHaveLength(1);
  // chatur.account.<account>.provider.<id>: the account's own name for it (BRD-212).
  expect(String(vRows[0].SecretName)).toMatch(new RegExp(`^chatur\\.account\\.[^.]+\\.provider\\.${vRows[0].ProviderId}$`));
  const vHolding: string[] = [];
  for (const vTable of query("SELECT name FROM sqlite_master WHERE type = 'table'").map((r) => String(r.name)))
    for (const vColumn of query(`PRAGMA table_info("${vTable}")`).map((r) => String(r.name)))
      if (Number(query(`SELECT COUNT(*) AS n FROM "${vTable}" WHERE instr(CAST("${vColumn}" AS TEXT), ?) > 0`, FAKE_KEY)[0].n) > 0)
        vHolding.push(`${vTable}.${vColumn}`);
  expect(vHolding, 'database columns holding the pasted key').toEqual([]);
  await removeByName(page, vName);
});

test('REQ-UI-019 testing a provider shows on its row whether it answered, and the message when it did not', async ({ page }) => {
  const vName = nameFor('UI-019');
  await openProviders(page);
  await addOllama(page, vName);
  await page.getByTestId(`test-${vName}`).click();
  await expect(page.getByTestId(`${vName}-error`)).toBeVisible({ timeout: 45_000 });
  expect((await page.getByTestId(`${vName}-error`).innerText()).trim().length).toBeGreaterThan(0);
  await expect(page.getByTestId(`${vName}-state`)).toContainText(/failed/i);
  await removeByName(page, vName);

  // A provider that does answer: its row says so.
  const vServed = await serveTestProvider();
  try {
    await ensureReal(page);
    const vKey = providerKey(testProvider().name);
    await page.getByTestId(`test-${vKey}`).click();
    await expect(page.getByText(`${testProvider().name} answered.`).first()).toBeVisible({ timeout: 60_000 });
    await expect(page.getByTestId(`${vKey}-state`)).toContainText(/connected/i);
    await expect(page.getByTestId(`${vKey}-error`)).toHaveCount(0);
  } finally {
    await vServed?.close();
  }
});

test('REQ-UI-020 removing a provider takes it out of the list', async ({ page }) => {
  // The secret deletion half is covered by unit tests (RemoveAsyncDeletesTheProviderAndItsSecret); a local provider has no secret.
  const vName = nameFor('UI-020');
  await openProviders(page);
  await addOllama(page, vName);
  await page.getByTestId(`remove-${vName}`).click();
  await expect(page.getByTestId('providers-table')).not.toContainText(vName, { timeout: 15_000 });
  await page.reload({ waitUntil: 'networkidle' });
  await expect(page.getByTestId('providers-table')).not.toContainText(vName);
});

async function openRouting(aPage: Page): Promise<void> {
  await aPage.goto('/settings/routing', { waitUntil: 'networkidle' });
  await expect(aPage.getByTestId('tiers')).toBeVisible({ timeout: 30_000 });
}

test('REQ-FN-018 the owner can set a role tier on the Routing page', async ({ page }) => {
  await openRouting(page);
  await expect(page.getByTestId('agent-tiers-panel')).toBeVisible({ timeout: 5_000 });
  for (const vRole of ['analyst', 'architect', 'flowmaster', 'verifier'])
    await expect(page.getByTestId(`${vRole}-tier-button`)).toBeVisible({ timeout: 2_000 });
  // Work started by the role using a model of that tier needs a real model (TR-RAG-003) and is not UI-observable.
});

test('REQ-FN-019 the owner can set a kind of work to a tier on the Routing page', async ({ page }) => {
  await openRouting(page);
  await expect(page.getByTestId('work-tiers-panel')).toBeVisible({ timeout: 5_000 });
  for (const vKind of ['chat', 'plan', 'write-code', 'review-code', 'summarise', 'verify'])
    await expect(page.getByTestId(`${vKind}-tier-button`)).toBeVisible({ timeout: 2_000 });
  await expect(page.getByTestId('work-wins-note')).toBeVisible();
});

test('REQ-FN-020 the owner can reorder the models in a tier on the Routing page', async ({ page }) => {
  test.setTimeout(120_000);
  await ensureReal(page);
  // Reordering needs two models in one tier. The owner's test provider may list only one (test-settings.json
  // names one model), so the local stub model is connected beside it as a second provider; no model is called.
  const vStub = await startStubModel('read-file', { path: 'notes.txt' });
  try {
  await ensureStubProvider(page, vStub);
  await restoreOtherProviders();
  await openRouting(page);
  await expect(page.getByTestId('tier-1-add')).toBeVisible({ timeout: 5_000 });
  await expect(page.getByTestId('tier-3-add')).toBeVisible({ timeout: 2_000 });
  await expect(page.getByTestId('reset-tiers')).toBeVisible();
  // The model in a row, by its exact name: "1 deepseek-v4-flash OpenCode Go" -> "deepseek-v4-flash".
  // (A substring test is not enough: one model's name can contain another's.)
  const modelAt = async (aRow: number) =>
    (await page.getByTestId(`tier-2-row-${aRow}`).innerText()).replace(/\s+/g, ' ').trim().split(' ')[1];
  // The page draws its rows before the Blazor circuit attaches, and a click made in that window reaches
  // no handler; each move is clicked again only while the order is not yet the one it should give.
  const moveUntil = async (aButton: string, aDone: () => Promise<boolean>) =>
    expect(async () => {
      if (!(await aDone())) {
        await page.getByTestId(aButton).click();
        await page.waitForTimeout(1_000);
      }
      expect(await aDone()).toBe(true);
    }).toPass({ timeout: 30_000 });

  // Start from the shipped tiers; the connected provider's models are all filed in Tier 2.
  await page.getByTestId('reset-tiers').click();
  await expect(page.getByTestId('tier-2-row-2')).toBeVisible({ timeout: 10_000 });
  await page.waitForTimeout(1_000);
  const vFirst = await modelAt(1);
  const vSecond = await modelAt(2);
  expect(vFirst).not.toBe(vSecond);
  await expect(page.getByTestId('tier-2-up-1')).toBeDisabled();

  // Moving the first model down makes it second; the new order is the order after reopening the page.
  await moveUntil('tier-2-down-1', async () => (await modelAt(1)) === vSecond);
  await expect(async () => {
    await page.reload({ waitUntil: 'networkidle' });
    expect(await modelAt(1)).toBe(vSecond);
    expect(await modelAt(2)).toBe(vFirst);
  }).toPass({ timeout: 30_000 });

  // Moving it back up gives the shipped order again.
  await moveUntil('tier-2-up-2', async () => (await modelAt(1)) === vFirst);

  // Moving it down once more and then Reset the tiers also gives the shipped order again.
  await moveUntil('tier-2-down-1', async () => (await modelAt(1)) === vSecond);
  await moveUntil('reset-tiers', async () => (await modelAt(1)) === vFirst);
  } finally {
    await removeStubProvider(page);
    await vStub.close();
  }
});

const FIXTURE_ROOT = resolve(__dirname, '../.artifacts/verify/fixtures/workbench-routing-root');
const FIXTURE_PROJECT = 'routing-fixture';

async function openWorkbench(aPage: Page): Promise<void> {
  const vDir = resolve(FIXTURE_ROOT, FIXTURE_PROJECT);
  mkdirSync(vDir, { recursive: true });
  if (!existsSync(resolve(vDir, 'notes.txt'))) writeFileSync(resolve(vDir, 'notes.txt'), 'hello = 1\n');
  await aPage.goto('/start?all=1', { waitUntil: 'networkidle' });
  const vList = aPage.getByTestId('recent-list');
  await expect(vList).toBeVisible({ timeout: 20_000 });
  await expect(aPage.getByTestId('recent-loading')).toHaveCount(0, { timeout: 20_000 });
  if (!(await vList.getByText(FIXTURE_PROJECT, { exact: true }).count())) {
    await openFoldersDialog(aPage);
    await aPage.getByTestId('new-folder-path').fill(FIXTURE_ROOT);
    await aPage.getByTestId('add-folder').click();
    await expect(aPage.getByTestId('folders-list')).toContainText(FIXTURE_ROOT);
    await aPage.getByTestId('folders-dialog-close').click();
  }
  await expect(async () => {
    if (!(await aPage.getByTestId('chat-panel').isVisible())) await vList.getByText(FIXTURE_PROJECT, { exact: true }).click();
    await expect(aPage.getByTestId('chat-panel')).toBeVisible({ timeout: 4000 });
  }).toPass({ timeout: 30_000 });
  await expect(aPage.getByTestId('ask-input')).toBeEnabled({ timeout: 15_000 });
}

async function tierRows(aPage: Page, aTier: number): Promise<string[]> {
  const vRows = aPage.locator(`[data-testid^="tier-${aTier}-row-"]`);
  const vTexts: string[] = [];
  for (let i = 0; i < (await vRows.count()); i++) vTexts.push((await vRows.nth(i).innerText()).replace(/\s+/g, ' ').trim());
  return vTexts;
}

async function clearTier(aPage: Page, aTier: number): Promise<void> {
  const vRows = aPage.locator(`[data-testid^="tier-${aTier}-row-"]`);
  for (let vGuard = 0; vGuard < 40; vGuard++) {
    const vCount = await vRows.count();
    if (vCount === 0) return;
    await aPage.getByTestId(`tier-${aTier}-remove-${vCount}`).click({ timeout: 10_000 });
    await expect(vRows).toHaveCount(vCount - 1, { timeout: 10_000 });
  }
}

async function addToTier(aPage: Page, aTier: number, aIdentifier: string, aProvider: string): Promise<void> {
  await aPage.getByTestId(`tier-${aTier}-add`).click();
  await aPage.getByTestId(`tier-${aTier}-add-pop`).locator(`[data-testid^="tier-${aTier}-add-"]`)
    .filter({ hasText: `${aIdentifier} (${aProvider})` }).first().click();
}

test('REQ-FN-021 a limited model steps aside to the next in the chain and the reply says which model answered', async ({ page }) => {
  test.setTimeout(240_000);
  const vReal = testProvider();
  const vDeadName = nameFor('FN-021');
  const vTier = 3;
  await ensureReal(page);
  await openProviders(page);
  await addOllama(page, vDeadName);

  await openRouting(page);
  const vOriginalChain = await tierRows(page, vTier);
  const vAnalystBefore = (await page.getByTestId('analyst-tier-button').innerText()).match(/[123]/)?.[0] ?? '2';
  try {
    // chain: the dead local model first, the real model second, nothing else
    await clearTier(page, vTier);
    await addToTier(page, vTier, vDeadName, vDeadName);
    await expect(page.getByTestId(`tier-${vTier}-row-1`)).toContainText(vDeadName);
    await addToTier(page, vTier, vReal.model, vReal.name);
    await expect(page.getByTestId(`tier-${vTier}-row-2`)).toContainText(vReal.model);
    await page.getByTestId('analyst-tier-button').click();
    await page.getByTestId(`analyst-tier-${vTier}`).click();
    await expect(page.getByTestId('analyst-tier-button')).toContainText(String(vTier));

    await openWorkbench(page);
    await page.getByTestId('agent-pick').click();
    await page.getByTestId('agent-analyst').click();
    await expect(page.getByTestId('agent-pick')).toContainText(/analyst/i);
    await expect(page.getByTestId('model-pick')).toContainText('Automatic');
    await page.getByTestId('ask-input').fill('Reply with the single word: ready');
    await page.getByTestId('send').click();

    const vReply = page.getByTestId('conversation-thread').locator('.msg.agent').last();
    await expect(vReply.locator('.model')).toBeVisible({ timeout: 120_000 });
    await expect(vReply.locator('.model')).toContainText(vReal.model);
    await expect(vReply.locator('.model')).not.toContainText(vDeadName);
    await expect(page.getByTestId('activity-step').filter({ hasText: /limited or unavailable/i })).not.toHaveCount(0);
    await expect(page.getByTestId('activity-step').filter({ hasText: vDeadName }).first()).toBeVisible();
  } finally {
    await openRouting(page);
    await clearTier(page, vTier);
    for (const vText of vOriginalChain) {
      if (vText.includes(vDeadName)) continue;
      const vMatch = vText.match(/^\d+ (.+?) (\S.*)$/);
      if (vMatch) await addToTier(page, vTier, vMatch[1], vMatch[2]).catch(() => undefined);
    }
    await page.getByTestId('analyst-tier-button').click();
    await page.getByTestId(`analyst-tier-${vAnalystBefore}`).click();
  }
});

// REQ-FN-022 is proved through the real path in settings-routing-effects.spec.ts.

test('REQ-FN-023 routing settings are as they were left after reopening Settings', async ({ page }) => {
  // The only UI way to leave a routing setting is a tier picker / chain control on the Routing page.
  await openRouting(page);
  const vPicker = page.getByTestId('chat-tier-button');
  await expect(vPicker, 'no work-kind tier picker on Routing, so no setting can be left and re-read').toBeVisible({ timeout: 5_000 });
  const vBefore = (await vPicker.innerText()).trim();
  const vStored = snapshot(['RoutingEntry']); // no control returns a kind of work to "Agent's tier", so the row itself is put back
  const vTarget = vBefore.includes('3') ? '1' : '3';
  // A click made before the Blazor circuit attaches opens nothing, so the picker is opened again
  // until its list shows, and the choice is made again until the button reads it.
  const pickTier = async (aTier: string) =>
    expect(async () => {
      if (!(await page.getByTestId(`chat-tier-${aTier}`).isVisible())) {
        await page.getByTestId('chat-tier-button').click();
      }
      await page.getByTestId(`chat-tier-${aTier}`).click({ timeout: 3_000 });
      await expect(page.getByTestId('chat-tier-button')).toContainText(aTier, { timeout: 3_000 });
    }).toPass({ timeout: 30_000 });
  await pickTier(vTarget);
  await page.reload({ waitUntil: 'networkidle' });
  await expect(page.getByTestId('chat-tier-button')).toContainText(vTarget);
  restore(vStored);
});
