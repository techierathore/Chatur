// Acceptance tests: Settings > Routing, proved by what the app then does (REQ-FN-018..023, BRD-38..43).
// The model service is a local stub with three models that records which one each request named, and can answer
// 429 for one of them. Everything else - the Routing page, the Workbench, the agent loop, TechieRag's client, the
// approval, dotnet build and the database - is the real thing. No paid and no local model is called, so these tests
// prove which model Chatur asks, not what a real model would answer.
import { test, expect, Page } from '@playwright/test';
import { createServer, Server } from 'http';
import { existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'fs';
import { resolve } from 'path';
import { verifyPort, REPO_ROOT, baseUrl } from './support/verify-settings';
import { signIn } from './support/auth';
import { openFoldersDialog } from './support/start';
import { restartHarness } from './support/restart';
import { query, run, snapshot, restore, Snapshot } from './support/db';

const PORT = verifyPort('Stub', 18951);
const PROVIDER = 'Routing stub';
const ALPHA = 'rt-alpha';
const BRAVO = 'rt-bravo';
const CHARLIE = 'rt-charlie';
const BROKEN = 'this is not C#\n';
const ROOT = resolve(REPO_ROOT, 'tests/.artifacts/verify/fixtures/routing-effects-root');
const PROJECT = 'routing-effects';
const DIR = resolve(ROOT, PROJECT);
const TABLES = ['RoutingSetting', 'RoutingEntry', 'RoutingEscalation', 'WorkFailureCount'];

type Call = { model: string; status: number };
const calls: Call[] = [];
const limited = new Set<string>();
let objServer: Server;
let objSaved: Snapshot;
let objRoleTiers: { RoleId: number; Tier: number }[] = [];

const chunk = (aModel: string, aDelta: object, aFinish: string | null = null) =>
  `data: ${JSON.stringify({ id: 'rt', object: 'chat.completion.chunk', created: 0, model: aModel, choices: [{ index: 0, delta: aDelta, finish_reason: aFinish }] })}\n\n`;

/** "please-edit" makes the model propose the broken file, "please-build" makes it build; anything else is answered in words. */
function startStub(): Promise<Server> {
  const vServer = createServer((aReq, aRes) => {
    const vChunks: Buffer[] = [];
    aReq.on('data', (c) => vChunks.push(c));
    aReq.on('end', () => {
      if (aReq.method === 'GET') {
        aRes.writeHead(200, { 'content-type': 'application/json' });
        aRes.end(JSON.stringify({ object: 'list', data: [ALPHA, BRAVO, CHARLIE].map((id) => ({ id, object: 'model' })) }));
        return;
      }
      const vBody = JSON.parse(Buffer.concat(vChunks).toString('utf8') || '{}');
      const vModel: string = vBody.model;
      if (limited.has(vModel)) {
        calls.push({ model: vModel, status: 429 });
        aRes.writeHead(429, { 'content-type': 'application/json', 'retry-after': '1' });
        aRes.end(JSON.stringify({ error: { message: 'rate limit reached' } }));
        return;
      }
      calls.push({ model: vModel, status: 200 });
      const vMessages: { role: string; content?: unknown }[] = vBody.messages ?? [];
      const vLast = vMessages[vMessages.length - 1];
      const vText = JSON.stringify(vLast?.content ?? '');
      const vTool = vLast?.role !== 'user' ? null
        : vText.includes('please-edit') ? { name: 'edit-file', args: { path: 'Program.cs', content: BROKEN } }
        : vText.includes('please-build') ? { name: 'run-build', args: {} }
        : null;
      if (vBody.stream === false) {
        aRes.writeHead(200, { 'content-type': 'application/json' });
        aRes.end(JSON.stringify({ id: 'rt', object: 'chat.completion', created: 0, model: vModel, choices: [{ index: 0, finish_reason: 'stop', message: { role: 'assistant', content: 'ready' } }] }));
        return;
      }
      aRes.writeHead(200, { 'content-type': 'text/event-stream', 'cache-control': 'no-cache' });
      if (vTool === null) {
        aRes.write(chunk(vModel, { role: 'assistant', content: `Answer from ${vModel}.` }));
        aRes.write(chunk(vModel, {}, 'stop'));
      } else {
        aRes.write(chunk(vModel, { role: 'assistant', tool_calls: [{ index: 0, id: `call_${calls.length}`, type: 'function', function: { name: vTool.name, arguments: JSON.stringify(vTool.args) } }] }));
        aRes.write(chunk(vModel, {}, 'tool_calls'));
      }
      aRes.end('data: [DONE]\n\n');
    });
  });
  return new Promise((aDone, aFail) => {
    vServer.once('error', aFail);
    vServer.listen(PORT, '127.0.0.1', () => aDone(vServer));
  });
}

const field = (aPage: Page, aId: string) => aPage.locator(`input[data-testid=${aId}], [data-testid=${aId}] input`).first();

async function addStubProvider(aPage: Page): Promise<void> {
  await aPage.goto('/settings/providers', { waitUntil: 'networkidle' });
  await aPage.waitForTimeout(1500);
  if ((await aPage.getByTestId('providers-table').getByText(PROVIDER, { exact: true }).count()) > 0) return;
  await aPage.getByTestId('add-provider').click();
  await field(aPage, 'field-name').fill(PROVIDER);
  await aPage.getByTestId('field-connector-button').click();
  await aPage.getByTestId('connector-compatible').click();
  await field(aPage, 'field-address').fill(`http://127.0.0.1:${PORT}/v1`);
  await field(aPage, 'field-key').fill('stub-key');
  await aPage.getByTestId('dialog-add').click();
  await expect(aPage.getByTestId('add-provider-dialog')).toHaveCount(0, { timeout: 60_000 });
}

async function openRouting(aPage: Page): Promise<void> {
  await aPage.goto('/settings/routing', { waitUntil: 'networkidle' });
  await expect(aPage.getByTestId('agent-tiers-table')).toBeVisible({ timeout: 30_000 });
  await aPage.waitForTimeout(1500); // the rows are drawn before the circuit attaches
}

const rows = (aPage: Page, aTier: number) => aPage.locator(`[data-testid^="tier-${aTier}-row-"]`);

/** The models of a tier as the page shows them, top first. */
async function shown(aPage: Page, aTier: number): Promise<string[]> {
  return (await rows(aPage, aTier).allInnerTexts()).map((t) => t.match(/rt-\w+/)?.[0] ?? t.trim());
}

/** Empties a tier and adds the named stub models to it, all through the page. */
async function setChain(aPage: Page, aTier: number, aModels: string[]): Promise<void> {
  for (let vCount = await rows(aPage, aTier).count(); vCount > 0; vCount--) {
    await aPage.getByTestId(`tier-${aTier}-remove-${vCount}`).click();
    await expect(rows(aPage, aTier)).toHaveCount(vCount - 1);
  }
  for (const [vIndex, vModel] of aModels.entries()) {
    await aPage.getByTestId(`tier-${aTier}-add`).click();
    await aPage.getByTestId(`tier-${aTier}-add-pop`).locator(`[data-testid^="tier-${aTier}-add-"]`).filter({ hasText: `${vModel} (${PROVIDER})` }).click();
    await expect(rows(aPage, aTier)).toHaveCount(vIndex + 1);
  }
  expect(await shown(aPage, aTier)).toEqual(aModels);
}

async function pickTier(aPage: Page, aKey: string, aTier: number): Promise<void> {
  await aPage.getByTestId(`${aKey}-tier-button`).click();
  await aPage.getByTestId(`${aKey}-tier-${aTier}`).click();
  await expect(aPage.getByTestId(`${aKey}-tier-button`)).toContainText(`Tier ${aTier}`);
}

/** Forgets every kind-of-work choice, so an agent's own tier applies again (the page has no control for that). */
function forgetWorkTiers(): void {
  run('DELETE FROM RoutingEntry');
}

async function openWorkbench(aPage: Page): Promise<void> {
  await aPage.goto('/start?all=1', { waitUntil: 'networkidle' });
  const vList = aPage.getByTestId('recent-list');
  // an account that has opened nothing gets the ways to start and the Project folders button, with no list yet
  await expect(vList.or(aPage.getByTestId('manage-folders')).first()).toBeVisible({ timeout: 20_000 });
  await expect(aPage.getByTestId('recent-loading')).toHaveCount(0, { timeout: 20_000 });
  if (!(await vList.getByText(PROJECT, { exact: true }).count())) {
    await openFoldersDialog(aPage);
    await aPage.getByTestId('new-folder-path').fill(ROOT);
    await aPage.getByTestId('add-folder').click();
    await expect(aPage.getByTestId('folders-list')).toContainText(ROOT);
    await aPage.getByTestId('folders-dialog-close').click();
  }
  await expect(async () => {
    if (!(await aPage.getByTestId('chat-panel').isVisible())) await vList.getByText(PROJECT, { exact: true }).click();
    await expect(aPage.getByTestId('chat-panel')).toBeVisible({ timeout: 4000 });
  }).toPass({ timeout: 30_000 });
  await expect(aPage.getByTestId('ask-input')).toBeEnabled({ timeout: 15_000 });
}

/** A new conversation with the agent, so nothing approved earlier counts towards it. */
async function newChat(aPage: Page, aAgent: string): Promise<void> {
  await openWorkbench(aPage);
  await expect(async () => {
    await aPage.getByTestId('new-chat').click();
    await expect(aPage.getByTestId('conversation-thread').locator('.msg.agent')).toHaveCount(0, { timeout: 3000 });
  }).toPass({ timeout: 30_000 });
  await aPage.getByTestId('agent-pick').click();
  await aPage.getByTestId(`agent-${aAgent}`).click();
}

/** Sends a message and returns the models the stub was asked for while the reply was made. */
async function send(aPage: Page, aText: string): Promise<Call[]> {
  const vFrom = calls.length;
  const vReplies = aPage.getByTestId('conversation-thread').locator('.msg.agent [data-testid=msg-model]');
  const vBefore = await vReplies.count();
  await aPage.getByTestId('ask-input').fill(aText);
  await aPage.getByTestId('send').click();
  await expect(vReplies).toHaveCount(vBefore + 1, { timeout: 180_000 });
  await expect(vReplies.last()).toContainText('rt-', { timeout: 180_000 });
  await expect(aPage.getByTestId('stop-agent')).toHaveCount(0, { timeout: 180_000 });
  return calls.slice(vFrom);
}

const lastModelShown = (aPage: Page) => aPage.getByTestId('conversation-thread').locator('.msg.agent [data-testid=msg-model]').last();

test.describe.configure({ mode: 'serial' });

test.beforeAll(async () => {
  objServer = await startStub();
  mkdirSync(DIR, { recursive: true });
});

test.afterAll(async () => {
  await new Promise((aDone) => objServer.close(aDone));
});

test.beforeEach(async ({ page }) => {
  calls.length = 0;
  limited.clear();
  await signIn(page);
  await addStubProvider(page);
  objSaved = snapshot(TABLES);
  objRoleTiers = query('SELECT RoleId, Tier FROM Role') as { RoleId: number; Tier: number }[];
  forgetWorkTiers();
  run("UPDATE RoutingSetting SET Value = '0' WHERE Key = 'AutoRouting'");
  run('DELETE FROM WorkFailureCount');
});

test.afterEach(async ({ page }) => {
  restore(objSaved);
  for (const vRole of objRoleTiers) run('UPDATE Role SET Tier = ? WHERE RoleId = ?', vRole.Tier, vRole.RoleId);
  await page.goto('/settings/providers', { waitUntil: 'networkidle' });
  await page.waitForTimeout(1500);
  const vRemove = page.getByTestId('remove-routing-stub');
  if (await vRemove.count()) await vRemove.click();
});

test('REQ-FN-018 work started by an agent is asked of a model from the tier set for that agent', async ({ page }) => {
  test.setTimeout(240_000);
  await openRouting(page);
  await setChain(page, 1, [ALPHA]);
  await setChain(page, 3, [BRAVO]);
  await pickTier(page, 'analyst', 3);
  await newChat(page, 'analyst');
  expect((await send(page, 'hello')).map((c) => c.model)).toEqual([BRAVO]);
  await expect(lastModelShown(page)).toContainText(BRAVO);

  await openRouting(page);
  await pickTier(page, 'analyst', 1);
  await newChat(page, 'analyst');
  expect((await send(page, 'hello')).map((c) => c.model)).toEqual([ALPHA]);
  await expect(lastModelShown(page)).toContainText(ALPHA);
});

test('REQ-FN-019 the tier set for a kind of work wins over the agent tier for that work', async ({ page }) => {
  test.setTimeout(240_000);
  await openRouting(page);
  await setChain(page, 1, [ALPHA]);
  await setChain(page, 3, [BRAVO]);
  await pickTier(page, 'analyst', 1);
  // Nobody has set chat: the page says the agent's tier applies.
  await expect(page.getByTestId('chat-tier-button')).toContainText("Agent's tier");
  await pickTier(page, 'chat', 3);
  await newChat(page, 'analyst');
  expect((await send(page, 'hello')).map((c) => c.model)).toEqual([BRAVO]);
  await expect(lastModelShown(page)).toContainText(BRAVO);
});

test('REQ-FN-020 the order shown in a tier is the order the models are tried', async ({ page }) => {
  test.setTimeout(240_000);
  await openRouting(page);
  await setChain(page, 3, [ALPHA, BRAVO, CHARLIE]);
  await pickTier(page, 'analyst', 3);
  // charlie to the top, using the page's own arrows: the order is now charlie, alpha, bravo
  await page.getByTestId('tier-3-up-3').click();
  await expect.poll(() => shown(page, 3)).toEqual([ALPHA, CHARLIE, BRAVO]);
  await page.getByTestId('tier-3-up-2').click();
  await expect.poll(() => shown(page, 3)).toEqual([CHARLIE, ALPHA, BRAVO]);
  // the first two are limited, so the whole order shows in the calls
  limited.add(CHARLIE);
  limited.add(ALPHA);
  await newChat(page, 'analyst');
  const vCalls = await send(page, 'hello');
  expect(vCalls.map((c) => c.model).filter((m, i, a) => a[i - 1] !== m)).toEqual([CHARLIE, ALPHA, BRAVO]);
});

test('REQ-FN-021 a model that answers 429 steps aside and the conversation says which model answered', async ({ page }) => {
  test.setTimeout(240_000);
  await openRouting(page);
  await setChain(page, 3, [ALPHA, BRAVO]);
  await pickTier(page, 'analyst', 3);
  limited.add(ALPHA);
  await newChat(page, 'analyst');
  const vCalls = await send(page, 'hello');
  expect(vCalls[0]).toEqual({ model: ALPHA, status: 429 });
  expect(vCalls[vCalls.length - 1]).toEqual({ model: BRAVO, status: 200 });
  await expect(lastModelShown(page)).toContainText(BRAVO);
  await expect(lastModelShown(page)).not.toContainText(ALPHA);
  const vNote = page.getByTestId('activity-step').filter({ hasText: /limited or unavailable/i }).last();
  await expect(vNote).toContainText(ALPHA);
  await expect(vNote).toContainText(BRAVO);
});

test('REQ-FN-022 builds failing the set number of times after an approved change move the work to a stronger tier and record it', async ({ page }) => {
  test.setTimeout(420_000);
  writeFileSync(resolve(DIR, 'Directory.Build.props'), '<Project />\n');
  writeFileSync(resolve(DIR, 'Climb.csproj'), '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>\n');
  writeFileSync(resolve(DIR, 'Program.cs'), 'System.Console.WriteLine(1);\n');
  for (const vFolder of ['bin', 'obj']) rmSync(resolve(DIR, vFolder), { recursive: true, force: true });

  await openRouting(page);
  await setChain(page, 2, [ALPHA]);
  await setChain(page, 3, [BRAVO]);
  await pickTier(page, 'flowmaster', 3);
  const vThreshold = page.locator('input[data-testid=failed-fixes], [data-testid=failed-fixes] input').first();
  await vThreshold.fill('2');
  await vThreshold.blur();
  await expect.poll(() => query("SELECT Value FROM RoutingSetting WHERE Key = 'EscalationThreshold'")[0].Value).toBe('2');
  const vBefore = Number(query('SELECT COUNT(*) AS N FROM RoutingEscalation')[0].N);

  await newChat(page, 'flow-master');
  await send(page, 'please-edit');
  expect(readFileSync(resolve(DIR, 'Program.cs'), 'utf8')).not.toContain('not C#'); // held until approved
  await page.getByTestId('change-approve').last().click();
  await expect.poll(() => readFileSync(resolve(DIR, 'Program.cs'), 'utf8'), { timeout: 15_000 }).toContain('not C#');

  // first failed build: below the set number, nothing moves
  expect((await send(page, 'please-build')).map((c) => c.model)).toEqual([BRAVO, BRAVO]);
  expect(Number(query('SELECT COUNT(*) AS N FROM RoutingEscalation')[0].N)).toBe(vBefore);
  // second failed build: the set number is reached
  await send(page, 'please-build');
  const vMoves = query('SELECT WorkKind, FromTier, ToTier, Reason FROM RoutingEscalation ORDER BY RoutingEscalationId');
  expect(vMoves.length).toBe(vBefore + 1);
  expect(vMoves[vMoves.length - 1]).toMatchObject({ WorkKind: 'write-code', FromTier: 3, ToTier: 2 });
  expect(String(vMoves[vMoves.length - 1].Reason)).toContain('failed 2 times');

  // the work has moved: the next message of the same conversation is asked of the stronger tier's model
  expect((await send(page, 'and now?')).map((c) => c.model)).toEqual([ALPHA]);
  await openRouting(page);
  await expect(page.getByTestId('write-code-tier-button')).toContainText('Tier 2');
});

test('REQ-FN-023 every tier, chain, agent tier and setting is as it was left after Chatur is restarted', async ({ page }) => {
  test.setTimeout(300_000);
  await openRouting(page);
  await setChain(page, 1, [CHARLIE, ALPHA]);
  await setChain(page, 2, [BRAVO]);
  await setChain(page, 3, [ALPHA, CHARLIE, BRAVO]);
  await pickTier(page, 'analyst', 3);
  await pickTier(page, 'verifier', 1);
  await pickTier(page, 'chat', 1);
  await pickTier(page, 'summarise', 2);
  const vThreshold = page.locator('input[data-testid=failed-fixes], [data-testid=failed-fixes] input').first();
  await vThreshold.fill('5');
  await vThreshold.blur();
  await expect.poll(() => query("SELECT Value FROM RoutingSetting WHERE Key = 'EscalationThreshold'")[0].Value).toBe('5');

  const read = async () => ({
    chains: [await shown(page, 1), await shown(page, 2), await shown(page, 3)],
    agents: await page.locator('[data-testid$="-tier-button"]').allInnerTexts(),
    threshold: await vThreshold.inputValue(),
    auto: await page.getByTestId('auto-routing-state').innerText(),
  });
  const vLeft = await read();

  // The restarted process needs the same environment the running one was booted with.
  const vBoot = resolve(REPO_ROOT, `tests/.artifacts/verify/boot-${new URL(baseUrl()).port}.json`);
  if (existsSync(vBoot)) Object.assign(process.env, JSON.parse(readFileSync(vBoot, 'utf8')).env ?? {});
  await restartHarness();

  await signIn(page);
  await openRouting(page);
  expect(await read()).toEqual(vLeft);
});
