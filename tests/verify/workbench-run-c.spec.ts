// The parts of the Workbench build and run rows the older specs did not observe: Stop ends the programs the run's own
// program started (REQ-UI-015), an error in a folder with brackets in its name is listed and opens its file
// (REQ-UI-016), and a project of one target framework this machine cannot build is shown unavailable (REQ-UI-011).
// Black-box, web harness, on small projects made under this test project's scratch folder and removed afterwards.
import { test, expect, Page } from '@playwright/test';
import { existsSync, readFileSync } from 'fs';
import { join } from 'path';
import { signIn } from './support/auth';
import { removeProjectsUnder, scratchDir } from './support/cleanup';
import { put, openTargets } from './support/workbench-b';
import { closeOpenProject } from './support/start';
import { remoteTfm, stopIfRunning } from './support/workbench-a';

const STAMP = Date.now();
const WINDOWS = process.platform === 'win32';
const EXE = (aTfm: string) =>
  `<Project Sdk="Microsoft.NET.Sdk">\n  <PropertyGroup>\n    <OutputType>Exe</OutputType>\n    <TargetFramework>${aTfm}</TargetFramework>\n    <ImplicitUsings>enable</ImplicitUsings>\n  </PropertyGroup>\n</Project>\n`;

test.describe.configure({ mode: 'serial', timeout: 240_000 });

let page: Page;
const roots: string[] = [];

/** A folder of its own holding one project, shielded from Chatur's own build settings. */
function makeProject(aName: string, aTfm: string, aFiles: Record<string, string>): string {
  const vRoot = scratchDir(`${aName}-${STAMP}`);
  roots.push(vRoot);
  put(join(vRoot, 'Directory.Build.props'), '<Project />\n');
  put(join(vRoot, 'nuget.config'), '<?xml version="1.0" encoding="utf-8"?>\n<configuration><packageSources><clear /></packageSources></configuration>\n');
  put(join(vRoot, `${aName}.csproj`), EXE(aTfm));
  for (const [vFile, vText] of Object.entries(aFiles)) put(join(vRoot, vFile), vText);
  return vRoot;
}

const open = (aRoot: string) => openFolder(page, aRoot);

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

/** Whether a process is still running. */
function isAlive(aPid: number): boolean {
  try {
    process.kill(aPid, 0);
    return true;
  } catch {
    return false;
  }
}

test.beforeAll(async ({ browser }) => {
  page = await browser.newPage();
  await signIn(page, 'Owner');
});
test.afterEach(async () => { await stopIfRunning(page); });
test.afterAll(async () => {
  if (page) await closeOpenProject(page);
  await page?.close();
  for (const vRoot of roots) removeProjectsUnder(vRoot);
});

test('REQ-UI-015 Stop ends the programs the run\'s own program started, children and grandchildren', async () => {
  const vRoot = scratchDir(`StopTree-${STAMP}`);
  const vPids = join(vRoot, 'pids.txt');
  // The program starts a child of its own; on a Mac or Linux that child starts one more.
  const vStart = WINDOWS
    ? 'Process.Start(new ProcessStartInfo("ping", "-n 300 127.0.0.1") { UseShellExecute = false, RedirectStandardOutput = true })!'
    : `Process.Start(new ProcessStartInfo("/bin/sh") { ArgumentList = { "-c", "sleep 300 & echo $! >> '" + pids + "'; wait" }, UseShellExecute = false })!`;
  makeProject('StopTree', 'net10.0', {
    'Program.cs': `using System.Diagnostics;
var pids = @"${vPids}";
var child = ${vStart};
File.AppendAllText(pids, Environment.ProcessId + "\\n" + child.Id + "\\n");
Console.WriteLine("TREE up");
Thread.Sleep(300_000);
`,
  });
  await open(vRoot);
  await page.getByTestId('run').click();
  await expect(page.getByTestId('output')).toContainText('TREE up', { timeout: 120_000 });
  const vExpected = WINDOWS ? 2 : 3;
  const read = () => (existsSync(vPids) ? readFileSync(vPids, 'utf8').split('\n').filter(Boolean).map(Number) : []);
  await expect.poll(() => read().length, { timeout: 20_000 }).toBe(vExpected);
  const vStarted = read();
  expect(vStarted.filter(isAlive)).toHaveLength(vExpected);
  await page.getByTestId('stop').click();
  await expect.poll(() => vStarted.filter(isAlive), { timeout: 20_000 }).toEqual([]);
  await expect(page.getByTestId('output-status')).toHaveText('stopped', { timeout: 20_000 });
});

test('REQ-UI-016 an error in a folder with brackets in its name is listed with file and line, and opening it opens that file', async () => {
  const vRoot = makeProject('Bracketed', 'net10.0', {
    'Program.cs': 'Console.WriteLine("ok");\n',
    'Parts (old)/Broken.cs': 'public static class Broken\n{\n    public static int Value => 1 // BRACKETED marker\n}\n',
  });
  await open(vRoot);
  await page.getByTestId('build').click();
  await expect(page.getByTestId('output-status')).toHaveText('build failed', { timeout: 120_000 });
  const vError = page.getByTestId('output-error');
  await expect(vError).toHaveCount(1, { timeout: 30_000 });
  await expect(vError).toContainText('Parts (old)/Broken.cs:3');
  await vError.click();
  await expect(page.getByTestId('tabs').getByText('Broken.cs', { exact: true })).toBeVisible({ timeout: 20_000 });
  await expect(page.getByTestId('editor').locator('textarea').first()).toHaveValue(/BRACKETED marker/);
});

test('REQ-UI-016 a build with many errors keeps the list in its own scroll and leaves the conversation its room', async () => {
  const vBroken = Object.fromEntries(Array.from({ length: 14 }, (_, i) => [`Broken${i}.cs`, `public static class Broken${i} { public static int Value => 1 }\n`]));
  const vRoot = makeProject('ManyErrors', 'net10.0', { 'Program.cs': 'Console.WriteLine("ok");\n', ...vBroken });
  await open(vRoot);
  await page.getByTestId('build').click();
  await expect(page.getByTestId('output-status')).toHaveText('build failed', { timeout: 120_000 });
  expect(await page.getByTestId('output-error').count()).toBeGreaterThanOrEqual(14);
  const vSize = await page.getByTestId('output-errors').evaluate((el) => ({ drawn: el.clientHeight, whole: el.scrollHeight }));
  expect(vSize.drawn, 'the list is no taller than 8rem').toBeLessThanOrEqual(128);
  expect(vSize.whole, 'the rest is reached by scrolling').toBeGreaterThan(vSize.drawn);
  const vChat = (await page.getByTestId('chat-panel').boundingBox())!;
  const vSend = (await page.getByTestId('send').boundingBox())!;
  expect(vSend.y + vSend.height, 'the Send button is inside the conversation panel').toBeLessThanOrEqual(vChat.y + vChat.height);
  await page.getByTestId('output-error').last().click();
  await expect(page.getByTestId('tabs').getByText(/^Broken\d+\.cs$/).first()).toBeVisible({ timeout: 20_000 });
});

test('REQ-UI-011 a project whose one target framework needs another machine is shown unavailable and Run stays off it', async () => {
  const vRoot = makeProject('Elsewhere', remoteTfm(), { 'Program.cs': 'Console.WriteLine("no");\n' });
  await open(vRoot);
  await openTargets(page);
  const vItems = page.getByTestId('target-pop').getByRole('menuitemradio');
  await expect(vItems).toHaveCount(2);
  for (const vItem of await vItems.all()) {
    await expect(vItem).toContainText('needs another machine');
    await expect(vItem).toHaveAttribute('data-disabled', /.*/);
  }
  await page.keyboard.press('Escape');
  await expect(page.getByTestId('run')).toBeDisabled();
  await expect(page.getByTestId('build')).toBeDisabled();
});
