// Verify-phase acceptance tests for Prerequisites (Doctor): REQ-FN-011, REQ-UI-017, REQ-UI-018,
// REQ-FN-012, REQ-FN-013. Black-box: the page is driven through the real signed-in UI only.
import { REPO_ROOT, baseUrl, verifyPort } from './support/verify-settings';
import { test, expect, Page } from '@playwright/test';
import { execFileSync, spawn } from 'child_process';
import { cpSync, existsSync, mkdirSync, openSync, readFileSync, realpathSync, rmSync, writeFileSync } from 'fs';
import { createServer, Server } from 'http';
import * as path from 'path';
import { credentials } from './support/auth';
import { openFoldersDialog } from './support/start';

const REPO = REPO_ROOT;

// REQ-UI-017: a project whose files make Doctor require tools a machine may lack. A .csproj with
// <UseMaui>true</UseMaui> makes Doctor probe the MAUI workload (and Xcode on a Mac); a Dockerfile makes it
// probe Docker, which the build Mac does not have.
const FIXTURE_ROOT = path.resolve('tests/.artifacts/verify/fixtures/prerequisites/root');
const FIXTURE_PROJECT = path.join(FIXTURE_ROOT, 'MauiFixture');

// REQ-FN-013: a local stand-in for GitHub's releases API. The app under test must have been started with
// Chatur__Releases__ApiBaseAddress=http://localhost:<STUB_PORT>/ (the app's own configuration setting).
const RELEASE_STUB_PORT = verifyPort('ReleaseStub', 18952);

// The sign-in form can be submitted natively before Blazor has made it interactive (empty fields,
// URL "/sign-in?"), so wait for the circuit and retry once instead of trusting one click.
async function signInWhenReady(aPage: Page): Promise<void> {
  const { email, password } = credentials('Owner');
  for (let vTry = 0; vTry < 3; vTry++) {
    await aPage.goto('/sign-in', { waitUntil: 'networkidle' });
    await aPage.waitForTimeout(2000);
    await aPage.getByTestId('input-email').fill(email);
    await aPage.getByTestId('input-password').fill(password);
    await aPage.locator('[data-testid=signin-form] button[type=submit]').first().click();
    try {
      await expect(aPage).not.toHaveURL(/\/sign-in/, { timeout: 12_000 });
      return;
    } catch { /* retry */ }
  }
  throw new Error('Could not sign in as Owner after 3 attempts');
}

async function openPrerequisites(aPage: Page): Promise<void> {
  await signInWhenReady(aPage);
  await aPage.goto('/prerequisites', { waitUntil: 'networkidle' });
  await expect(aPage.getByTestId('page-heading')).toBeVisible({ timeout: 30_000 });
  // The probe runs on open; wait until it has either listed tools or shown its honest empty state.
  await expect(aPage.getByText('Checking', { exact: true })).toHaveCount(0, { timeout: 30_000 });
}

async function openFixtureAsProject(aPage: Page): Promise<void> {
  rmSync(FIXTURE_ROOT, { recursive: true, force: true });
  mkdirSync(FIXTURE_PROJECT, { recursive: true });
  writeFileSync(path.join(FIXTURE_PROJECT, 'MauiFixture.csproj'),
    '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><UseMaui>true</UseMaui></PropertyGroup></Project>\n');
  writeFileSync(path.join(FIXTURE_PROJECT, 'Dockerfile'), 'FROM scratch\n');
  // Start is reached on purpose with ?all=1 even while a project is selected (bare /start forwards, REQ-FN-006).
  await aPage.goto('/start?all=1', { waitUntil: 'networkidle' });
  // An account that has opened nothing yet gets Start with no recent list; its button opens the same dialog.
  const vButton = aPage.getByTestId('manage-folders').or(aPage.getByTestId('name-a-folder')).first();
  await expect(vButton).toBeVisible();
  const vDialog = await openFoldersDialog(aPage, (await vButton.getAttribute('data-testid'))!);
  if ((await vDialog.getByText(FIXTURE_ROOT, { exact: true }).count()) === 0) {
    await vDialog.getByTestId('new-folder-path').fill(FIXTURE_ROOT);
    await vDialog.getByTestId('add-folder').click();
    await expect(vDialog.getByText(FIXTURE_ROOT, { exact: true })).toBeVisible();
  }
  await vDialog.getByTestId('folders-dialog-close').click();
  await expect(vDialog).toBeHidden();
  const vRow = aPage.getByTestId(/^project-\d+-name$/).filter({ hasText: /^MauiFixture$/ });
  await expect(vRow).toBeVisible();
  await vRow.click();
  await expect(aPage).not.toHaveURL(/\/start/);
}

type ReleaseStub = { hits: () => number; setRelease: (aTag: string | null) => void; close: () => Promise<void> };

async function startReleaseStub(): Promise<ReleaseStub> {
  let vTag: string | null = null;
  let vHits = 0;
  const vBase = `http://localhost:${RELEASE_STUB_PORT}`;
  const vServer: Server = createServer((aReq, aRes) => {
    if (!/\/releases(\?.*)?$/.test(aReq.url ?? '')) { aRes.writeHead(404); aRes.end(); return; }
    vHits++;
    aRes.writeHead(200, { 'content-type': 'application/json' });
    aRes.end(JSON.stringify(vTag === null ? [] : [{
      tag_name: vTag,
      target_commitish: 'abcdef0123456789abcdef0123456789abcdef01',
      published_at: new Date().toISOString(),
      assets: [
        { name: 'Chatur-mac-arm64.zip', browser_download_url: `${vBase}/download/Chatur-mac-arm64.zip` },
        { name: 'Chatur-win-x64.zip', browser_download_url: `${vBase}/download/Chatur-win-x64.zip` },
      ],
    }]));
  });
  await new Promise<void>((resolve) => vServer.listen(RELEASE_STUB_PORT, resolve));
  return {
    hits: () => vHits,
    setRelease: (aTag) => { vTag = aTag; },
    close: () => new Promise<void>((resolve) => vServer.close(() => resolve())),
  };
}

type SecondCopy = { url: string; stop: () => Promise<void> };

// A second copy of the very build under test, started the way a test needs it: its own port, its own empty data
// folder and only the environment given here. The app under test is left as it is.
async function startSecondCopy(aEnv: Record<string, string>): Promise<SecondCopy> {
  const vPort = Number(new URL(baseUrl('http://localhost:5099')!).port);
  const vVerify = `${REPO}/tests/.artifacts/verify`;
  const vState = [`${vVerify}/boot-${vPort}.json`, `${vVerify}/boot.json`].find((aFile) => existsSync(aFile));
  expect(vState, 'the app under test was started by tf-verify-boot.sh, so there is a published copy to start again').toBeTruthy();
  const vBoot = JSON.parse(readFileSync(vState!, 'utf8')) as { run_dir: string; env?: Record<string, string> };
  const vDir = `${vVerify}/second-${vPort}`;
  rmSync(vDir, { recursive: true, force: true });
  cpSync(path.resolve(REPO, vBoot.run_dir), vDir, { recursive: true, filter: (aFile) => path.basename(aFile) !== 'harness-data' });

  // The app's own launcher only needs to be told where .NET is; that folder is not put on its PATH.
  const vExe = process.platform === 'win32' ? '.exe' : '';
  const vDotnet = (process.env.PATH ?? '').split(path.delimiter)
    .map((aFolder) => path.join(aFolder, `dotnet${vExe}`)).find((aFile) => existsSync(aFile));
  const vDotnetRoot = process.env.DOTNET_ROOT ?? (vDotnet ? path.dirname(realpathSync(vDotnet)) : '');

  const vUrl = `http://localhost:${vPort + 10_000}`;
  const vLog = openSync(`${vVerify}/second-${vPort}.log`, 'w');
  const vChild = spawn(
    path.join(vDir, `Chatur.WebHarness${vExe}`),
    ['--urls', vUrl, '--contentRoot', `${REPO}/src/Chatur.WebHarness`, '--webroot', path.join(vDir, 'wwwroot')],
    {
      cwd: REPO,
      stdio: ['ignore', vLog, vLog],
      env: {
        ...(process.platform === 'win32' ? process.env : {}),
        HOME: process.env.HOME ?? '',
        PATH: process.env.PATH ?? '',
        DOTNET_ROOT: vDotnetRoot,
        ASPNETCORE_ENVIRONMENT: 'Development',
        ...(vBoot.env ?? {}),
        ...aEnv,
      },
    });
  const vStop = async (): Promise<void> => {
    if (vChild.exitCode !== null || vChild.signalCode !== null) return;
    const vGone = new Promise<void>((resolve) => vChild.once('exit', () => resolve()));
    vChild.kill('SIGTERM');
    await vGone;
  };
  for (let i = 0; i < 120; i++) {
    try {
      await fetch(`${vUrl}/healthz`, { signal: AbortSignal.timeout(2_000) });
      return { url: vUrl, stop: vStop };
    } catch {
      await new Promise((r) => setTimeout(r, 500));
    }
  }
  await vStop();
  throw new Error(`the second copy did not answer on ${vUrl}: see tests/.artifacts/verify/second-${vPort}.log`);
}

// Sign in on a second copy as the second test user. Nothing is seeded for that user, so no project is open and
// Doctor lists its own base set: the .NET SDK, the source tool, Node and npm.
async function openPrerequisitesOn(aPage: Page, aUrl: string): Promise<void> {
  const { email, password } = credentials('Second');
  await aPage.goto(`${aUrl}/sign-in`, { waitUntil: 'networkidle' });
  await aPage.waitForTimeout(2000);
  await aPage.getByTestId('input-email').fill(email);
  await aPage.getByTestId('input-password').fill(password);
  await aPage.locator('[data-testid=signin-form] button[type=submit]').first().click();
  await expect(aPage).not.toHaveURL(/\/sign-in/, { timeout: 30_000 });
  await aPage.goto(`${aUrl}/prerequisites`, { waitUntil: 'networkidle' });
  await expect(aPage.getByTestId('page-heading')).toBeVisible({ timeout: 30_000 });
  await expect(aPage.getByText('Checking', { exact: true })).toHaveCount(0, { timeout: 30_000 });
}

function toolRows(aPage: Page) {
  return aPage.getByTestId('tools-table').locator('tbody tr');
}

test.describe('Prerequisites', () => {
  test.setTimeout(120_000);
  test('REQ-FN-011 every tool listed with the version found or not found', async ({ page }) => {
    await openPrerequisites(page);
    const vRows = toolRows(page);
    await expect(vRows.first()).toBeVisible({ timeout: 30_000 });
    const vCount = await vRows.count();
    expect(vCount).toBeGreaterThan(0);
    const vNames: string[] = [];
    for (let i = 0; i < vCount; i++) {
      const vCells = vRows.nth(i).locator('td');
      const vName = (await vCells.nth(0).innerText()).trim();
      const vFound = (await vCells.nth(2).innerText()).trim();
      vNames.push(vName);
      expect(vName, `row ${i} names its tool`).not.toBe('');
      expect(vFound, `${vName} shows a version or "not found"`).toMatch(/^(not found|\d+(\.\d+)+\S*)$/);
    }
    // The source tool is always probed (REQ-FN-011 remarks); the stat tile counts every listed tool.
    expect(vNames.map(n => n.toLowerCase())).toContain('git');
    await expect(page.getByTestId('req-tiles')).toContainText(String(vCount));
    await page.screenshot({ path: 'tests/.artifacts/verify/screens/prerequisites-fn011.png' });
  });

  test('REQ-UI-017 a missing tool shows the command that installs it, ready to copy', async ({ page, context }) => {
    await context.grantPermissions(['clipboard-read', 'clipboard-write']).catch(() => undefined);
    await signInWhenReady(page);
    await openFixtureAsProject(page);
    await page.goto('/prerequisites', { waitUntil: 'networkidle' });
    await expect(page.getByTestId('page-heading')).toContainText('MauiFixture');
    await expect(page.getByText('Checking', { exact: true })).toHaveCount(0, { timeout: 30_000 });

    const vRows = toolRows(page);
    await expect(vRows.first()).toBeVisible({ timeout: 30_000 });

    // The MAUI project always adds the MAUI workload row. On some hosts that workload is installed,
    // so the requirement is verified against any tool that is actually missing on this machine.
    const vMaui = vRows.filter({ has: page.getByText('MAUI workload', { exact: true }) });
    await expect(vMaui, 'the MAUI project makes Doctor list the MAUI workload').toHaveCount(1, { timeout: 30_000 });

    const vMissing: { name: string; row: ReturnType<typeof toolRows> }[] = [];
    const vCount = await vRows.count();
    for (let i = 0; i < vCount; i++) {
      const vRow = vRows.nth(i);
      const vCells = vRow.locator('td');
      const vName = (await vCells.nth(0).innerText()).trim();
      const vFound = (await vCells.nth(2).innerText()).trim();
      if (vFound === 'not found') {
        vMissing.push({ name: vName, row: vRow });
      }
    }

    if (vMissing.length === 0) {
      test.skip(true, 'Every tool Doctor probes is installed on this machine; the missing-tool path cannot be exercised here');
      return;
    }

    const vTarget = vMissing[0];
    // The cell's innerText starts with the Copy button's label on its own line; the command is what must be shown.
    const vFixText = (await vTarget.row.locator('td').nth(4).innerText()).trim().replace(/^Copy\s*/, '');
    expect(vFixText, `${vTarget.name} has an install command`).not.toBe('');

    const vSlug = vTarget.name.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '');
    const vFix = page.getByTestId(`copy-fix-${vSlug}`);
    await expect(vFix).toBeVisible();
    await expect(vFix).toContainText(vFixText);
    const vCopy = vFix.locator('button');
    await expect(vCopy).toBeVisible();
    await vCopy.click();
    await expect.poll(() => page.evaluate(() => navigator.clipboard.readText()).catch(() => 'clipboard unreadable'), { timeout: 10_000 })
      .toContain(vFixText);

    // Tools the machine does have show no fix command.
    for (let i = 0; i < vCount; i++) {
      const vC = vRows.nth(i).locator('td');
      if ((await vC.nth(2).innerText()).trim() !== 'not found') {
        expect((await vC.nth(4).innerText()).trim(), 'a ready tool has no fix command').toBe('');
      }
    }
    await page.screenshot({ path: 'tests/.artifacts/verify/screens/prerequisites-ui017.png' });
  });

  test('REQ-UI-018 Doctor shows Chatur own version and the commit the build came from', async ({ page }) => {
    await openPrerequisites(page);
    await expect(page.getByTestId('this-chatur')).toBeVisible();
    const vVersion = (await page.getByTestId('chatur-version').innerText()).trim();
    const vCommit = (await page.getByTestId('chatur-commit').innerText()).trim();

    // Version must match what the build stamps: VersionPrefix in Directory.Build.props.
    const vProps = readFileSync(`${REPO}/Directory.Build.props`, 'utf8');
    const vPrefix = /<VersionPrefix[^>]*>([^<]+)</.exec(vProps)?.[1]?.trim();
    expect(vPrefix, 'Directory.Build.props defines a VersionPrefix').toBeTruthy();
    expect(vVersion).toMatch(/^\d+\.\d+\.\d+/);
    expect(vVersion.startsWith(vPrefix!), `version "${vVersion}" starts with stamped ${vPrefix}`).toBe(true);

    // Commit: short hex sha that is the start of the repository's current commit (read from the ref files).
    expect(vCommit).toMatch(/^[0-9a-f]{7}$/);
    const vHead = readFileSync(`${REPO}/.git/HEAD`, 'utf8').trim();
    const vSha = vHead.startsWith('ref: ')
      ? readFileSync(`${REPO}/.git/${vHead.slice(5).trim()}`, 'utf8').trim()
      : vHead;
    expect(vSha.startsWith(vCommit), `commit ${vCommit} is the build's HEAD ${vSha.slice(0, 7)}`).toBe(true);
    await page.screenshot({ path: 'tests/.artifacts/verify/screens/prerequisites-ui018.png' });
  });

  // REQ-FN-012, the (Mac) test. Chatur started from Finder has no Homebrew on its PATH; the repair of that PATH is proved by
  // HomebrewPathTests (unit, runs on both systems). Here the page is read on this Mac: a tool that Homebrew installed is
  // listed as found with its version. Homebrew exists only on a Mac, so on Windows this test names itself as skipped.
  test('REQ-FN-012 (Mac) a tool installed by Homebrew is listed as found with its version', async ({ page }) => {
    test.skip(process.platform !== 'darwin', 'Homebrew exists only on a Mac: this is the (Mac) test of REQ-FN-012');
    const vBrewBins = ['/opt/homebrew/bin', '/usr/local/bin'];
    const vCandidates = [{ row: '.NET SDK', file: 'dotnet' }, { row: 'git', file: 'git' }];
    const vTool = vCandidates.find((aTool) => vBrewBins.some((aBin) => existsSync(path.join(aBin, aTool.file))));
    expect(vTool, 'dotnet or git is installed under Homebrew on this Mac, so there is a Homebrew tool to find').toBeTruthy();
    await openPrerequisites(page);
    const vRow = toolRows(page).filter({ has: page.getByText(vTool!.row, { exact: true }) }).first();
    await expect(vRow).toBeVisible({ timeout: 30_000 });
    await expect(vRow.locator('td').nth(2)).toHaveText(/^\d+(\.\d+)+\S*$/);
  });

  // REQ-FN-012, (Mac): the app itself started with the PATH Finder gives an app. Node and npm live only in Homebrew's
  // folders here, so the page can list them with their versions only if Doctor looks there.
  test('REQ-FN-012 (Mac) started with the bare Finder PATH, Doctor still finds the tools Homebrew installed', async ({ page }) => {
    test.skip(process.platform !== 'darwin', 'Homebrew exists only on a Mac: this is a (Mac) test of REQ-FN-012');
    const vFinderPath = ['/usr/bin', '/bin', '/usr/sbin', '/sbin'];
    const vBrewBin = ['/opt/homebrew/bin', '/usr/local/bin'].find((aBin) => existsSync(path.join(aBin, 'node')));
    expect(vBrewBin, 'Node is installed under Homebrew on this Mac').toBeTruthy();
    expect(vFinderPath.some((aBin) => existsSync(path.join(aBin, 'node'))), "Finder's PATH alone has no Node").toBe(false);
    const vNode = execFileSync(path.join(vBrewBin!, 'node'), ['--version'], { encoding: 'utf8' }).trim().replace(/^v/, '');

    const vCopy = await startSecondCopy({ PATH: vFinderPath.join(':') });
    try {
      await openPrerequisitesOn(page, vCopy.url);
      const vRow = (aName: string) => toolRows(page).filter({ has: page.getByText(aName, { exact: true }) });
      await expect(vRow('Node').locator('td').nth(2)).toHaveText(vNode);
      await expect(vRow('Node')).toContainText('ready');
      await expect(vRow('npm').locator('td').nth(2)).toHaveText(/^\d+(\.\d+)+$/);
      await page.screenshot({ path: 'tests/.artifacts/verify/screens/prerequisites-fn012.png' });
    } finally {
      await vCopy.stop();
    }
  });

  test('REQ-FN-013 a newer nightly is offered with a download link for this machine', async ({ page }) => {
    const vStub = await startReleaseStub();
    let vCopy: SecondCopy | undefined;
    try {
      // An older release: no offer. Doubles as the check that the app reads the stub.
      vStub.setRelease('v0.0.1-nightly');
      await openPrerequisites(page);
      await expect(page.getByTestId('chatur-version')).toBeVisible();
      // An app under test that was not started with the stub as its release feed never asks it: then a second copy of
      // the same build is started that way, and the rest is read on it.
      await page.waitForTimeout(1500);
      if (vStub.hits() === 0) {
        vCopy = await startSecondCopy({ Chatur__Releases__ApiBaseAddress: `http://localhost:${RELEASE_STUB_PORT}/` });
        await openPrerequisitesOn(page, vCopy.url);
      }
      await expect.poll(() => vStub.hits(), { message: 'the app asked the stub feed' }).toBeGreaterThan(0);
      await expect(page.getByTestId('newer-build')).toHaveCount(0);
      await expect(page.getByTestId('download-build')).toHaveCount(0);

      // A newer release with an asset per machine: Doctor says so and links the asset for this machine.
      vStub.setRelease('v99.0.0-nightly');
      await page.getByTestId('check-again').click();
      const vBanner = page.getByTestId('newer-build');
      await expect(vBanner).toBeVisible({ timeout: 30_000 });
      await expect(vBanner).toContainText('99.0.0');
      await expect(vBanner).toContainText('abcdef0');
      const vOnMac = process.platform === 'darwin'; // the app under test runs on this machine
      await expect(page.getByTestId('download-build'))
        .toHaveAttribute('href', `http://localhost:${RELEASE_STUB_PORT}/download/${vOnMac ? 'Chatur-mac-arm64.zip' : 'Chatur-win-x64.zip'}`);
      await page.getByTestId('download-build').scrollIntoViewIfNeeded(); // the window scrolls inside itself
      await page.screenshot({ path: 'tests/.artifacts/verify/screens/prerequisites-fn013.png' });
      await page.setViewportSize({ width: 390, height: 844 });
      await page.getByTestId('download-build').scrollIntoViewIfNeeded();
      await page.screenshot({ path: 'tests/.artifacts/verify/screens/prerequisites-fn013-390.png' });
    } finally {
      await vCopy?.stop();
      await vStub.close();
    }
  });
});
