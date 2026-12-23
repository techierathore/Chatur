// Acceptance tests: Settings ▸ Corrections (REQ-UI-034, REQ-FN-037, REQ-FN-039). Black-box, web harness.
// Every correction here is made by Chatur itself: a stub model asks for the correct-wording tool, and the
// agent loop, the guards and the correction action are the real ones. No row is written by the test.
import { REPO_ROOT } from './support/verify-settings';
import { test, expect, Page } from '@playwright/test';
import { mkdirSync, readFileSync, writeFileSync } from 'fs';
import { signIn } from './support/auth';
// @ts-expect-error the framework's mask module has no type file
import { guardScreenshots } from '../../.tfcore/utils/tf-secret-mask.mjs';
import { openFoldersDialog } from './support/start';
import { startStubModel, ensureStubProvider, chooseStubModel, removeStubProvider, StubModel } from './support/stub-model';
import { query, snapshot, restore, ROLE_TABLES } from './support/db';

const DIR = `${REPO_ROOT}/tests/.artifacts/verify/fixtures/settings-corrections`;
const ROOT = `${DIR}/root`;
const TABLES = [...ROLE_TABLES, 'ProcessStepText', 'Correction'];
const MARK = 'verifycorr';

test.beforeEach(async ({ page }) => {
  test.setTimeout(480_000);
  guardScreenshots(page);
  await signIn(page, 'Yolo');
});

const field = (aPage: Page, aId: string) => aPage.locator(`textarea[data-testid="${aId}"], input[data-testid="${aId}"], [data-testid="${aId}"] textarea, [data-testid="${aId}"] input`).first();

async function open(aPage: Page, aPath: string, aReady: string): Promise<void> {
  await aPage.goto(aPath, { waitUntil: 'domcontentloaded' });
  await expect(aPage.getByTestId(aReady)).toBeVisible({ timeout: 90_000 });
  await aPage.waitForTimeout(2000);
}

async function openProject(aPage: Page): Promise<void> {
  mkdirSync(`${ROOT}/CorrApp`, { recursive: true });
  writeFileSync(`${ROOT}/CorrApp/readme.txt`, 'fixture for the corrections tests\n');
  // an account with nothing opened yet gets the start window without its recent list
  await aPage.goto('/start?all=1', { waitUntil: 'domcontentloaded' });
  await expect(aPage.getByTestId('recent-side').or(aPage.getByRole('button', { name: /Project folders/ })).first()).toBeVisible({ timeout: 90_000 });
  await aPage.waitForTimeout(2000);
  const vItem = aPage.locator('[data-testid^="project-"][data-testid$="-name"]', { hasText: /^CorrApp$/ });
  if ((await vItem.count()) === 0) {
    await openFoldersDialog(aPage);
    if (!(await aPage.getByTestId('folders-dialog').innerText()).includes(ROOT)) {
      await field(aPage, 'new-folder-path').fill(ROOT);
      await aPage.getByTestId('add-folder').click();
    }
    await expect(aPage.getByTestId('folders-dialog')).toContainText(ROOT, { timeout: 20_000 });
    await aPage.getByTestId('folders-dialog-close').click();
    await aPage.waitForTimeout(1500);
    await aPage.reload({ waitUntil: 'domcontentloaded' });
    await expect(vItem.first()).toBeVisible({ timeout: 60_000 });
    await aPage.waitForTimeout(2000);
  }
  await vItem.first().click();
  await expect(aPage.getByTestId('ask-input')).toBeVisible({ timeout: 60_000 });
  await aPage.waitForTimeout(2500);
}

const newestId = () => Number(query('SELECT COALESCE(MAX(CorrectionId), 0) AS n FROM Correction')[0].n);

/** One turn in a new conversation whose model calls correct-wording with these arguments; returns the new row's id. */
async function chaturCorrects(aPage: Page, aKind: string, aTarget: string, aWording: string, aReason: string): Promise<number> {
  const vStub: StubModel = await startStubModel('correct-wording', { kind: aKind, target: aTarget, wording: aWording, reason: aReason });
  try {
    const vBefore = newestId();
    await ensureStubProvider(aPage, vStub);
    await openProject(aPage);
    await aPage.getByTestId('new-chat').click();
    await expect(aPage.getByTestId('conversation-thread').locator('.msg')).toHaveCount(0, { timeout: 15_000 });
    await chooseStubModel(aPage);
    await field(aPage, 'ask-input').fill('Please carry on.');
    await aPage.getByTestId('send').click();
    await expect.poll(newestId, { timeout: 120_000, message: `the ${aKind} correction was recorded` }).toBeGreaterThan(vBefore);
    await expect(aPage.getByTestId('ask-input')).toBeEnabled({ timeout: 120_000 });
    return newestId();
  } finally {
    await removeStubProvider(aPage);
    await vStub.close();
  }
}

const roleWording = () => String(query("SELECT Wording FROM Role WHERE Code = 'architect'")[0].Wording);
const ruleId = () => Number(query('SELECT MIN(RuleId) AS n FROM Rule')[0].n);
const ruleText = (aId: number) => String(query('SELECT Text FROM Rule WHERE RuleId = ?', aId)[0].Text);
const stepText = () => String(query("SELECT Text FROM ProcessStepText WHERE ProcessCode = 'build-phase' AND StepCode = 's1'")[0].Text);

const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
function todayRe(): RegExp {
  const vNow = new Date();
  return new RegExp(`(?<!\\d)${vNow.getDate()} ${MONTHS[vNow.getMonth()]} ${vNow.getFullYear()} · \\d\\d:\\d\\d`);
}

async function setState(aPage: Page, aId: number, aButton: 'keep' | 'undo', aState: RegExp): Promise<void> {
  await aPage.getByTestId(`${aButton}-${aId}`).click();
  await expect(aPage.getByTestId(`correction-${aId}-state`)).toHaveText(aState, { timeout: 20_000 });
}

test('REQ-UI-034 when Chatur changes an agent, a rule or a step\'s wording itself, the corrections page gains a row for each', async ({ page }) => {
  const vSnap = snapshot(TABLES);
  try {
    const vRule = ruleId();
    const vCases = [
      { kind: 'role', target: 'architect', shown: 'architect', badge: 'agent', read: roleWording },
      { kind: 'rule', target: String(vRule), shown: `rule:${vRule}`, badge: 'rule', read: () => ruleText(vRule) },
      { kind: 'step', target: 'build-phase/s1', shown: 'step:build-phase/s1', badge: 'step', read: stepText },
    ];
    for (const vCase of vCases) {
      const vOld = vCase.read();
      const vNew = `New ${vCase.kind} wording that Chatur wrote itself, ${MARK}, long enough to be accepted.`;
      const vWhy = `${MARK} the ${vCase.kind} wording was wrong`;
      await open(page, '/settings/corrections', 'corrections-heading');
      const vRows = await page.locator('[data-testid^="correction-"][data-testid$="-state"]').count();
      const vId = await chaturCorrects(page, vCase.kind, vCase.target, vNew, vWhy);
      expect(vCase.read(), 'the wording in the database changed').toBe(vNew);
      await open(page, '/settings/corrections', 'corrections-heading');
      await expect(page.locator('[data-testid^="correction-"][data-testid$="-state"]'), 'the page gained a row').toHaveCount(vRows + 1);
      const vRow = page.getByTestId('corrections-table').locator('tr', { has: page.getByTestId(`correction-${vId}-state`) });
      await expect(vRow).toContainText(vCase.shown);
      await expect(page.getByTestId(`correction-${vId}-kind`)).toHaveText(vCase.badge);
      await expect(vRow).toContainText(vWhy);
      await expect(vRow).toContainText(todayRe());
      await expect(page.getByTestId('correction-diff')).toContainText(vNew);
      await expect(page.getByTestId('correction-diff')).toContainText(vOld.split('\n')[0].slice(0, 30));
    }
    // the screen with rows on it, both widths and both modes, for the comparison with the mockup
    for (const vMode of ['first', 'other']) {
      if (vMode === 'other') await page.getByTestId('theme-toggle').click();
      await page.waitForTimeout(1500);
      for (const vWidth of [1280, 390]) {
        await page.setViewportSize({ width: vWidth, height: 900 });
        await page.waitForTimeout(800);
        await page.screenshot({ path: `${DIR}/UI-034-${vMode}-${vWidth}.png`, fullPage: true });
      }
      await page.setViewportSize({ width: 1280, height: 720 });
    }
    await page.getByTestId('theme-toggle').click();
  } finally {
    restore(vSnap);
  }
});

test('REQ-FN-037 keeping an undone correction brings its wording back into force', async ({ page }) => {
  const vSnap = snapshot(TABLES);
  try {
    const vOld = stepText();
    const vNew = `Step wording ${MARK} that is kept after it was undone.`;
    const vId = await chaturCorrects(page, 'step', 'build-phase/s1', vNew, `${MARK} keep after undo`);
    await open(page, '/settings/corrections', 'corrections-heading');
    await setState(page, vId, 'undo', /undone/i);
    expect(stepText()).toBe(vOld);
    await setState(page, vId, 'keep', /kept/i);
    expect(stepText(), 'a kept correction is in force').toBe(vNew);
  } finally {
    restore(vSnap);
  }
});

test('REQ-FN-039 the exported file holds every kept correction and no undone one', async ({ page }) => {
  const vSnap = snapshot(TABLES);
  try {
    const vRule = ruleId();
    const vKeptRole = `KEPT role wording ${MARK}, long enough for the forty character rule.`;
    const vKeptStep = `KEPT step wording ${MARK}.`;
    const vUndoneRule = `UNDONE rule wording ${MARK}.`;
    const vA = await chaturCorrects(page, 'role', 'architect', vKeptRole, `${MARK} a`);
    const vB = await chaturCorrects(page, 'rule', String(vRule), vUndoneRule, `${MARK} b`);
    const vC = await chaturCorrects(page, 'step', 'build-phase/s1', vKeptStep, `${MARK} c`);
    await open(page, '/settings/corrections', 'corrections-heading');
    await setState(page, vA, 'keep', /kept/i);
    await setState(page, vB, 'keep', /kept/i);
    await setState(page, vB, 'undo', /undone/i);
    await setState(page, vC, 'keep', /kept/i);
    const vKept = query("SELECT After FROM Correction WHERE Status = 'Kept'").map((r) => String(r.After));

    const vDownload = page.waitForEvent('download', { timeout: 20_000 });
    await page.getByTestId('export-seed').click();
    const vPath = `${DIR}/seed-export.json`;
    await (await vDownload).saveAs(vPath);
    const vFile = JSON.parse(readFileSync(vPath, 'utf8'));
    const vAfter = (vFile.corrections as { After: string }[]).map((c) => c.After);
    expect(vAfter.sort()).toEqual(vKept.sort());
    expect(vAfter).toContain(vKeptRole);
    expect(vAfter).toContain(vKeptStep);
    expect(vAfter).not.toContain(vUndoneRule);
  } finally {
    restore(vSnap);
  }
});
