// Additional offline checks. The live-provider scenarios in workbench-conversation remain separate.
// Only the request for a tool is scripted; Chatur decides whether and when the tool may run.
import { expect, Page, test } from '@playwright/test';
import { readFile, readdir, writeFile } from 'node:fs/promises';
import { basename, dirname, join } from 'node:path';
import { signIn } from './support/auth';
import { removeProjectsUnder, scratchDir } from './support/cleanup';
import { dbPath } from './support/db';
import { chooseStubModel, ensureStubProvider, removeStubProvider, startStubModel, startTextModel, STUB_MODEL } from './support/stub-model';
import { openByDialog } from './support/workbench-b';

test.describe.configure({ timeout: 120_000 });

const Original = 'hello = 1\n';
const Replacement = 'hello = 2\n';

/** Start an empty conversation with only the loopback provider available. */
async function openChat(aPage: Page, aFolder: string, aRole: 'analyst' | 'flow-master') {
  await openByDialog(aPage, 'open-folder', aFolder, basename(aFolder));
  await aPage.getByTestId('agent-pick').click();
  await aPage.getByTestId(`agent-${aRole}`).click();
  await aPage.getByTestId('new-chat').click();
  await expect(aPage.getByTestId('conversation-thread').locator('.msg')).toHaveCount(0);
  await chooseStubModel(aPage);
  const vMode = aRole === 'analyst' ? 'Go ahead' : 'Ask first';
  await aPage.getByTestId('mode').getByRole('radio', { name: vMode, exact: true }).click();
}

/** Isolate the file, account database and local model lifetime for each assertion. */
async function withTool(aPage: Page, aTool: 'edit-file' | 'read-file' | 'text', aRole: 'analyst' | 'flow-master',
  aCheck: (aFile: string) => Promise<void>) {
  await signIn(aPage, 'Owner');
  const vDatabase = dbPath();
  const vArgs = aTool === 'edit-file' ? { path: 'notes.txt', content: Replacement } : { path: 'notes.txt' };
  const vFolder = scratchDir(`LocalTools-${Date.now()}`);
  const vFile = join(vFolder, 'notes.txt');
  const vStub = aTool === 'text' ? await startTextModel() : await startStubModel(aTool, vArgs);
  try {
    await writeFile(vFile, Original);
    await ensureStubProvider(aPage, vStub);
    await openChat(aPage, vFolder, aRole);
    if (aTool === 'read-file') vStub.setDelay(1200);
    expect(await readdir(vFolder)).toEqual(['notes.txt']);
    await aPage.getByTestId('ask-input').fill(aTool === 'text' ? 'Give a two-part reply.' : `Use ${aTool} on notes.txt.`);
    await aPage.getByTestId('send').click();
    await expect.poll(() => vStub.calls[0], { timeout: 15_000 }).toBe(aTool === 'text' ? 'text' : `tool:${aTool}`);
    await aCheck(vFile);
  } finally {
    await vStub.close();
    await removeStubProvider(aPage);
    removeProjectsUnder(vFolder, vDatabase);
  }
}

/** Stop before the second delta and check again after the local endpoint has finished sending. */
test('REQ-UI-023 LocalStop', async ({ page }) => {
  await withTool(page, 'text', 'analyst', async () => {
    await page.getByTestId('stop-agent').click();
    const vSteps = page.getByTestId('activity-step');
    await expect(vSteps.filter({ hasText: /Stopped by the owner/i })).toBeVisible();
    await expect(page.getByTestId('stop-agent')).toHaveCount(0);
    await expect(page.getByTestId('ask-input')).toBeEnabled();
    const vCount = await vSteps.count();
    await page.waitForTimeout(2500);
    await expect(vSteps).toHaveCount(vCount);
    await expect(page.getByTestId('conversation-thread')).not.toContainText('second part');
  });
});

/** The selected role, mode and actual reply survive reopening and identify the same entry in Sessions. */
test('REQ-FN-025 REQ-FN-031 REQ-UI-024 REQ-UI-031 LocalSession', async ({ page }) => {
  await withTool(page, 'text', 'analyst', async (aFile) => {
    const vMode = page.getByTestId('mode').getByRole('radio', { name: 'Go ahead' });
    await expect(vMode).toBeChecked();
    const vReply = page.getByTestId('conversation-thread').locator('.msg.agent').last();
    await expect(vReply).toContainText('Analyst');
    await expect(vReply).toContainText('second part');
    await expect(page.getByTestId('ask-input')).toBeEnabled();
    await page.reload({ waitUntil: 'networkidle' });
    await expect(page.getByTestId('project-switch-name')).toHaveText(basename(dirname(aFile)));
    await expect(page.getByTestId('agent-pick')).toContainText('Analyst');
    await expect(vMode).toBeChecked();
    await expect(vReply).toContainText('second part');
    await page.getByTestId('history').click();
    const vHistory = page.getByTestId('history-pop');
    await expect(vHistory).toContainText(basename(dirname(aFile)));
    const vRow = vHistory.locator('[data-testid^="session-"]').first();
    await expect(vRow).toContainText(/Analyst\s*·\s*GoAhead/i);
    await expect(vRow).toContainText(/\d{1,2} \w{3}, \d{2}:\d{2}/);
    await expect(vRow).toContainText(/Active|Stopped|Finished|Done|Ended|Completed|Idle/);
  });
});

/** Reopening preserves both turns and the refused edit rather than replaying the edit. */
test('REQ-FN-032 LocalHistory', async ({ page }) => {
  await withTool(page, 'edit-file', 'analyst', async (aFile) => {
    const vRefusal = page.getByTestId('activity-step').filter({ hasText: /refused/i });
    await expect(vRefusal).toHaveCount(1);
    const vInput = page.getByTestId('ask-input');
    await expect(vInput).toBeEnabled();
    await vInput.fill('Try the edit again.');
    await page.getByTestId('send').click();
    const vMessages = page.getByTestId('conversation-thread').locator('.msg .said');
    await expect(vMessages).toHaveCount(4);
    await expect(vInput).toBeEnabled();
    // The activity feed polls independently of the reply. Wait for both requests to be refused.
    const vReplies = page.getByTestId('conversation-thread').locator('.msg.agent');
    await expect(vRefusal).toHaveCount(2);
    const vTexts = await vMessages.allInnerTexts();
    const vSteps = await vRefusal.allTextContents();
    expect(vTexts[2]).toContain('Try the edit again.');
    await page.reload({ waitUntil: 'networkidle' });
    await expect(vMessages).toHaveText(vTexts);
    await expect(vRefusal).toHaveText(vSteps);
    for (const vIndex of [0, 1]) {
      await expect(vReplies.nth(vIndex).getByTestId('activity-step')).toHaveText(/refused/i);
    }
    expect(await readFile(aFile, 'utf8')).toBe(Original);
  });
});

/** A proposed edit shows both versions without writing either decision to disk. */
test('REQ-UI-032 LocalDiff', async ({ page }) => {
  await withTool(page, 'edit-file', 'flow-master', async (aFile) => {
    const vProposal = page.getByTestId('proposed-change');
    await expect(vProposal.getByTestId('change-file')).toContainText('notes.txt');
    await expect(vProposal).toContainText(Original.trim());
    await expect(vProposal).toContainText(Replacement.trim());
    expect(await readFile(aFile, 'utf8')).toBe(Original);
  });
});

/** Both deltas must be visible before the reply finishes, not merely after the last event. */
test('REQ-FN-027 LocalStream', async ({ page }) => {
  await withTool(page, 'text', 'analyst', async () => {
    const vText = page.getByTestId('conversation-thread').locator('.msg.agent .said').last();
    for (const vExpected of ['First part', 'First part and second part']) {
      await expect(vText).toHaveText(vExpected);
      await expect(page.getByTestId('ask-input')).toBeDisabled();
    }
    await expect(page.getByTestId('ask-input')).toBeEnabled();
  });
});

/** Session totals add the two reported usage events, rather than repeating the last reply's count. */
test('REQ-UI-021 LocalUsage', async ({ page }) => {
  await withTool(page, 'text', 'analyst', async () => {
    const vLast = page.getByTestId('conversation-thread').locator('.msg.agent .model').last();
    await expect(vLast).toContainText('18 tokens');
    await expect(page.getByTestId('cost')).toHaveText('18 tokens');
    await page.getByTestId('ask-input').fill('Give another two-part reply.');
    await page.getByTestId('send').click();
    await expect(page.getByTestId('cost')).toHaveText('36 tokens', { timeout: 15_000 });
    await expect(vLast).toContainText('18 tokens');
  });
});

/** The first model call makes only the session stream; its measured values reach the Measurements view. */
test('REQ-FN-040 REQ-FN-041 REQ-FN-042 LocalMeasurements', async ({ page }) => {
  await withTool(page, 'text', 'analyst', async (aFile) => {
    await expect(page.getByTestId('ask-input')).toBeEnabled({ timeout: 15_000 });
    const vFolder = dirname(aFile);
    const vMetrics = join(vFolder, 'docs', 'metrics');
    expect(await readdir(vMetrics)).toEqual(['sessions.jsonl']);
    const vRecord = JSON.parse((await readFile(join(vMetrics, 'sessions.jsonl'), 'utf8')).trim());
    expect(vRecord).toMatchObject({
      v: 1, kind: 'session', harness: 'chatur', app: basename(vFolder), model: STUB_MODEL,
      input_tokens: 11, output_tokens: 7, cost_usd: null,
    });
    await page.goto('/measurements');
    await expect(page.getByTestId('metrics-project')).toHaveText(basename(vFolder));
    await expect(page.getByTestId('tile-tokens-in-value')).toHaveText('11');
    await expect(page.getByTestId('tile-tokens-out-value')).toHaveText('7');
  });
});

/** The proposed text stays off disk until approval and replaces the file afterwards. */
test('REQ-FN-033 REQ-FN-035 LocalApproval', async ({ page }) => {
  await withTool(page, 'edit-file', 'flow-master', async (aFile) => {
    await expect(page.getByTestId('change-approve')).toBeVisible();
    await expect(page.getByTestId('ask-input')).toBeEnabled();
    expect(await readFile(aFile, 'utf8')).toBe(Original);
    await page.getByTestId('change-approve').click();
    await expect(page.getByTestId('proposed-change')).toHaveCount(0);
    expect(await readFile(aFile, 'utf8')).toBe(Replacement);
  });
});

/** Rejecting an edit removes the proposal and leaves the file untouched. */
test('REQ-FN-034 LocalRejection', async ({ page }) => {
  await withTool(page, 'edit-file', 'flow-master', async (aFile) => {
    await page.getByTestId('change-reject').click();
    await expect(page.getByTestId('proposed-change')).toHaveCount(0);
    expect(await readFile(aFile, 'utf8')).toBe(Original);
  });
});

/** Go ahead never grants the analyst permission to edit. */
test('REQ-FN-036 LocalRefusal', async ({ page }) => {
  await withTool(page, 'edit-file', 'analyst', async (aFile) => {
    await expect(page.getByTestId('activity-step').filter({ hasText: /refused/i })).toBeVisible();
    await expect(page.getByTestId('ask-input')).toBeEnabled();
    await expect(page.getByTestId('proposed-change')).toHaveCount(0);
    expect(await readFile(aFile, 'utf8')).toBe(Original);
  });
});

/** The read appears while the model is still working and the completed reply names its source. */
test('REQ-UI-022 REQ-FN-026 LocalRead', async ({ page }) => {
  await withTool(page, 'read-file', 'flow-master', async () => {
    await expect(page.getByTestId('activity-step').filter({ hasText: /notes\.txt/ })).toBeVisible();
    await expect(page.getByTestId('ask-input')).toBeDisabled();
    const vReply = page.getByTestId('conversation-thread').locator('.msg.agent').last();
    await expect(vReply.locator('.said')).toContainText('Understood.');
    await expect(vReply.locator('.model')).toContainText(STUB_MODEL);
  });
});
