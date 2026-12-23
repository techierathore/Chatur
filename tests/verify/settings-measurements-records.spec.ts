// Acceptance checks for Settings ▸ Measurements and the records behind it (REQ-FN-040, REQ-FN-041, REQ-FN-042,
// REQ-UI-035, REQ-UI-036), on the running web head. The model is a stand-in service in this file, so that whether the
// reply carries a usage block is the test's choice: TechieRag estimates the tokens when it does not, and an estimate
// must not reach the record (BRD-76). Everything else is the real app: the provider dialog, the chat, the writer, the page.
import { test, expect, Page } from '@playwright/test';
import { chmodSync, existsSync, mkdirSync, readFileSync, readdirSync, writeFileSync } from 'fs';
import { createServer, Server } from 'http';
import { join } from 'path';
import { signIn } from './support/auth';
import { removeProjectsUnder, scratchDir } from './support/cleanup';
import { closeOpenProject } from './support/start';
import { STUB_MODEL, STUB_PORT, chooseStubModel, ensureStubProvider, removeStubProvider, StubModel } from './support/stub-model';

test.describe.configure({ mode: 'serial', timeout: 240_000 });

const STAMP = Date.now();
const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
let objRoot = '';
let objServer: Server;
let objSendsUsage = true;

const chunk = (aChoices: object[], aMore: object = {}) =>
  `data: ${JSON.stringify({ id: 'stub-1', object: 'chat.completion.chunk', created: 0, model: STUB_MODEL, choices: aChoices, ...aMore })}\n\n`;

const stub: StubModel = { baseUrl: `http://127.0.0.1:${STUB_PORT}/v1`, calls: [], close: async () => {}, setDelay: () => {} };

test.beforeAll(async () => {
  objRoot = scratchDir(`measurements-records-${STAMP}`);
  objServer = createServer((aReq, aRes) => {
    if (aReq.method === 'GET') {
      aRes.writeHead(200, { 'content-type': 'application/json' });
      aRes.end(JSON.stringify({ object: 'list', data: [{ id: STUB_MODEL, object: 'model' }] }));
      return;
    }
    aReq.resume();
    aReq.on('end', () => {
      aRes.writeHead(200, { 'content-type': 'text/event-stream', 'cache-control': 'no-cache' });
      aRes.write(chunk([{ index: 0, delta: { role: 'assistant', content: 'Stand-in reply.' }, finish_reason: null }]));
      aRes.write(chunk([{ index: 0, delta: {}, finish_reason: 'stop' }]));
      if (objSendsUsage) aRes.write(chunk([], { usage: { prompt_tokens: 11, completion_tokens: 7, total_tokens: 18 } }));
      aRes.end('data: [DONE]\n\n');
    });
  });
  await new Promise<void>((aDone) => objServer.listen(STUB_PORT, '127.0.0.1', () => aDone()));
});

test.afterAll(async ({ browser }) => {
  const vPage = await browser.newPage();
  await signIn(vPage, 'Owner');
  await removeStubProvider(vPage);
  await closeOpenProject(vPage);
  await vPage.close();
  objServer.close();
  if (objRoot) removeProjectsUnder(objRoot);
});

test.beforeEach(async ({ page }) => {
  await signIn(page, 'Owner');
  await ensureStubProvider(page, stub);
});

const metrics = (aFolder: string) => join(aFolder, 'docs', 'metrics');
const records = (aFile: string): Record<string, unknown>[] =>
  existsSync(aFile) ? readFileSync(aFile, 'utf8').split('\n').filter((l) => l.trim()).map((l) => JSON.parse(l)) : [];

/** Start ▸ Open a folder: the button is `way-open-folder` on an account that has opened nothing, else `open-folder`. */
async function openFolder(aPage: Page, aFolder: string, aName: string): Promise<void> {
  await aPage.goto('/start?all=1', { waitUntil: 'networkidle' });
  const vDialog = aPage.getByTestId('open-project-dialog');
  await expect(async () => {
    if (!(await vDialog.isVisible())) await aPage.getByTestId('open-folder').or(aPage.getByTestId('way-open-folder')).click({ timeout: 2_500 });
    await expect(vDialog).toBeVisible({ timeout: 2_500 });
  }).toPass({ timeout: 30_000 });
  await aPage.getByTestId('open-project-path').fill(aFolder);
  await aPage.getByTestId('open-project-go').click();
  await expect(aPage.getByTestId('project-switch-name')).toHaveText(aName, { timeout: 30_000 });
}

async function openFresh(aPage: Page, aName: string, aPrepare?: (aFolder: string) => void): Promise<string> {
  const vFolder = join(objRoot, aName);
  mkdirSync(vFolder, { recursive: true });
  writeFileSync(join(vFolder, 'notes.txt'), 'hello = 1\n');
  aPrepare?.(vFolder);
  await openFolder(aPage, vFolder, aName);
  return vFolder;
}

/** One chat turn with the stand-in model; returns once the reply is on the screen and the turn has ended. */
async function chat(aPage: Page, aText: string): Promise<void> {
  await aPage.goto('/', { waitUntil: 'networkidle' });
  await expect(aPage.getByTestId('chat-panel')).toBeVisible({ timeout: 30_000 });
  await chooseStubModel(aPage);
  const vSaid = aPage.getByTestId('conversation-thread').locator('.msg.agent .said');
  const vBefore = await vSaid.count();
  await aPage.getByTestId('ask-input').fill(aText);
  await aPage.getByTestId('send').click();
  await expect(vSaid).toHaveCount(vBefore + 1, { timeout: 60_000 });
  await expect(vSaid.last()).toContainText('Stand-in reply.');
  await expect(aPage.getByTestId('stop-agent')).toHaveCount(0, { timeout: 60_000 });
  await expect(aPage.getByTestId('ask-input')).toBeEnabled({ timeout: 30_000 });
}

async function openMeasurements(aPage: Page): Promise<void> {
  await aPage.goto('/settings/measurements', { waitUntil: 'networkidle' });
  await expect(aPage.getByTestId('stream-tiles')).toBeVisible({ timeout: 30_000 });
}

test('REQ-FN-040 REQ-FN-041 a folder only opened gets no file, and a model call is recorded in TechieFlow\'s shape, signed chatur', async ({ page }) => {
  objSendsUsage = true;
  const vFolder = await openFresh(page, 'Recorded');
  await openMeasurements(page);
  expect(readdirSync(vFolder), 'opening the folder and its Measurements put nothing in it').toEqual(['notes.txt']);

  await chat(page, 'Say something.');

  await expect.poll(() => records(join(metrics(vFolder), 'sessions.jsonl')).length, { timeout: 20_000 }).toBe(1);
  expect(readdirSync(metrics(vFolder)), 'only the stream written to has a file').toEqual(['sessions.jsonl']);
  const [vRecord] = records(join(metrics(vFolder), 'sessions.jsonl'));
  expect(vRecord).toMatchObject({
    v: 1, kind: 'session', app: 'Recorded', project_type: 'app', harness: 'chatur', model: STUB_MODEL,
    input_tokens: 11, output_tokens: 7, cache_read_tokens: null, cache_creation_tokens: null, cost_usd: null,
  });
  expect(vRecord.ts).toMatch(/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z$/);
  expect(typeof vRecord.duration_s).toBe('number');
});

test('REQ-FN-042 a reply with no usage is recorded with its token fields empty, also after a later measured turn', async ({ page }) => {
  objSendsUsage = false;
  const vFolder = await openFresh(page, 'Unmeasured');
  await chat(page, 'Say something without counting.');
  const vFile = join(metrics(vFolder), 'sessions.jsonl');
  await expect.poll(() => records(vFile).length, { timeout: 20_000 }).toBe(1);
  expect(records(vFile)[0]).toMatchObject({ input_tokens: null, output_tokens: null, cost_usd: null, harness: 'chatur' });

  objSendsUsage = true;
  await chat(page, 'And one that is counted.');
  await expect.poll(() => records(vFile).length, { timeout: 20_000 }).toBe(2);
  expect(records(vFile)[1], 'a part total is not the total').toMatchObject({ input_tokens: null, output_tokens: null });

  await openMeasurements(page);
  const vEmpty = records(vFile).reduce((aSum, r) => aSum + Object.values(r).filter((v) => v === null || v === '').length, 0);
  await expect(page.getByTestId('sessions-empty')).toHaveText(String(vEmpty));
});

test('REQ-UI-036 every stream shows its file\'s record count and the newest record\'s time', async ({ page }) => {
  // Each stream its own count and newest time, in no order, so a mixed-up row or a time in the wrong zone shows.
  const vFixtures: Record<string, string[]> = {
    runs: ['2026-12-01T03:05:00Z', '2026-12-04T09:41:00Z', '2026-12-02T23:00:00Z'],
    gates: ['2026-12-03T06:12:00Z', '2026-12-03T06:14:00Z'],
    misses: ['2026-11-29T17:55:00Z'],
    estimates: ['2026-12-10T11:16:00Z', '2026-12-10T11:16:00Z', '2026-12-10T11:16:00Z', '2026-12-10T11:16:00Z'],
    sessions: ['2026-12-05T01:02:00Z', '2026-12-05T00:58:00Z', '2026-12-05T01:30:00Z', '2026-12-04T01:30:00Z', '2026-12-05T01:29:00Z'],
  };
  await openFresh(page, 'Counted', (aFolder) => {
    mkdirSync(metrics(aFolder), { recursive: true });
    for (const [vName, vTimes] of Object.entries(vFixtures)) {
      writeFileSync(join(metrics(aFolder), `${vName}.jsonl`), vTimes.map((ts) => JSON.stringify({ v: 1, ts })).join('\n') + '\n\n');
    }
  });
  await openMeasurements(page);

  const two = (n: number) => String(n).padStart(2, '0');
  for (const vName of ['runs', 'gates', 'misses', 'estimates', 'sessions', 'commits']) {
    const vTimes = vFixtures[vName] ?? [];
    const vNewest = vTimes.length ? new Date([...vTimes].sort().at(-1)!) : null;
    const vClock = vNewest ? `${two(vNewest.getHours())}:${two(vNewest.getMinutes())}` : '';
    await expect(page.getByTestId(`${vName}-records`), vName).toHaveText(String(vTimes.length));
    await expect(page.getByTestId(`stream-${vName}`).locator('td').nth(3), vName)
      .toHaveText(vNewest ? `${vNewest.getDate()} ${MONTHS[vNewest.getMonth()]} ${vClock}` : '—');
    if (vName === 'estimates') continue; // a row, no tile (the mockup)
    await expect(page.getByTestId(`tile-${vName}-count`), vName).toHaveText(String(vTimes.length));
    await expect(page.getByTestId(`tile-${vName}`), vName).toContainText(vNewest ? `newest ${vClock}` : 'no records yet');
  }
});

test('REQ-UI-035 when docs/metrics cannot be written the chat still answers, and Measurements shows the failure', async ({ page }) => {
  test.skip(process.platform === 'win32', 'the folder is made read-only with a Unix mode');
  objSendsUsage = true;
  const vFolder = await openFresh(page, 'ReadOnly', (aFolder) => mkdirSync(metrics(aFolder), { recursive: true }));
  chmodSync(metrics(vFolder), 0o555);
  try {
    await chat(page, 'Carry on although nothing can be written.');
    await chat(page, 'And again.');
    await openMeasurements(page);
    await expect(page.getByTestId('write-failed')).toContainText('sessions.jsonl');
    await expect(page.getByTestId('sessions-failed')).toBeVisible();
    await expect(page.getByTestId('sessions-refused')).toHaveText('2');
    await expect(page.getByTestId('runs-failed')).toHaveCount(0);
    expect(readdirSync(metrics(vFolder))).toEqual([]);
  } finally {
    chmodSync(metrics(vFolder), 0o755);
  }
});

test('REQ-UI-035 a stream file that cannot be opened leaves the page open and says so', async ({ page }) => {
  test.skip(process.platform === 'win32', 'the file is locked with a Unix mode');
  const vFolder = await openFresh(page, 'Locked', (aFolder) => {
    mkdirSync(metrics(aFolder), { recursive: true });
    writeFileSync(join(metrics(aFolder), 'runs.jsonl'), '{"v":1,"ts":"2026-12-01T03:05:00Z"}\n');
  });
  const vFile = join(metrics(vFolder), 'runs.jsonl');
  chmodSync(vFile, 0o000);
  try {
    await openMeasurements(page);
    await expect(page.getByTestId('tile-runs-count')).toHaveText('—');
    await expect(page.getByTestId('tile-runs')).toContainText('could not be read');
    await expect(page.getByTestId('runs-record-empty')).toBeVisible();
  } finally {
    chmodSync(vFile, 0o644);
  }
});
