// The INSTALLED Windows Chatur, driven the way the owner meets it: started from its Start menu entry on a test data folder
// under this test project's bin folder (CHATUR_TEST_DATA, the guard of REQ-NFR-010), its web views reached over a DevTools
// port behind a relay, both picked free at run time (support/ports.ts). The owner's data, sign-in and projects are never
// opened. Shared by installed-browser-choice.spec.ts and installed-zip.spec.ts (Windows run, 30 Nov 2026).
import { expect, chromium, Browser, Page } from '@playwright/test';
import { execFileSync, spawn, ChildProcess } from 'child_process';
import { mkdirSync, rmSync, writeFileSync } from 'fs';
import * as path from 'path';
import { credentials } from './auth';
import { freePort } from './ports';
import { scratchDir } from './cleanup';
import { windowsPath } from './run-proof';

/** Runs one PowerShell command and returns what it printed. */
export function ps(aCommand: string): string {
  try {
    return execFileSync('powershell.exe', ['-NoProfile', '-Command', aCommand], { encoding: 'utf8', timeout: 60_000 }).trim();
  } catch (aError) {
    return String((aError as { stdout?: string }).stdout ?? '').trim();
  }
}

export class InstalledChatur {
  readonly root: string;
  readonly data: string;
  readonly work: string;
  private objBrowser: Browser | undefined;
  private objRelay: ChildProcess | undefined;
  private objMine: string[] = [];
  private objRelayPort = 0;

  /** Makes the run's folders: data, and a work folder that shadows Chatur's own build settings and is not a repository. */
  constructor(aName: string) {
    this.root = scratchDir(aName);
    this.data = path.join(this.root, 'data');
    this.work = path.join(this.root, 'work');
    mkdirSync(this.data, { recursive: true });
    mkdirSync(this.work, { recursive: true });
    writeFileSync(path.join(this.work, 'Directory.Build.props'), '<Project />\n');
    writeFileSync(path.join(this.work, 'Directory.Build.targets'), '<Project />\n');
    writeFileSync(path.join(this.work, '.git'), 'gitdir: ./no-repository-here\n');
    writeFileSync(path.join(this.work, 'nuget.config'), '<?xml version="1.0" encoding="utf-8"?>\n<configuration><packageSources><clear /><add key="nuget.org" value="https://api.nuget.org/v3/index.json" /></packageSources></configuration>\n');
  }

  /** Every web view of the running app. */
  views(): Page[] {
    return this.objBrowser ? this.objBrowser.contexts().flatMap((aContext) => aContext.pages()) : [];
  }

  /** The web view whose path matches, once it is there. */
  async viewOn(aPath: RegExp, aTimeout = 90_000): Promise<Page> {
    let vFound: Page | undefined;
    await expect.poll(() => {
      vFound = this.views().find((aPage) => aPath.test(new URL(aPage.url()).pathname));
      return vFound ? 'there' : this.views().map((p) => new URL(p.url()).pathname).join(',');
    }, { timeout: aTimeout }).toBe('there');
    return vFound!;
  }

  mainWindow(): Promise<Page> {
    return this.viewOn(/^\/$/);
  }

  /** Starts the installed Chatur from its Start menu entry on this run's data folder and attaches to its web views. */
  async start(): Promise<void> {
    this.objRelayPort = await freePort();
    const vDevTools = await freePort([this.objRelayPort]);
    const vShortcut = ps("Join-Path ([Environment]::GetFolderPath('Programs')) 'Chatur.lnk'");
    expect(ps(`Test-Path -LiteralPath '${vShortcut}'`), 'the Start menu entry').toBe('True');
    const vBefore = new Set(ps('Get-Process -Name Chatur -ErrorAction SilentlyContinue | ForEach-Object { $_.Id }').split(/\s+/).filter(Boolean));
    const vDataWin = windowsPath(this.data).replace(/'/g, "''");
    spawn('powershell.exe', ['-NoProfile', '-Command',
      `$env:CHATUR_TEST_DATA='${vDataWin}'; $env:WEBVIEW2_USER_DATA_FOLDER='${vDataWin}\\webview'; $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS='--remote-debugging-port=${vDevTools}'; Start-Process -FilePath '${vShortcut.replace(/'/g, "''")}'`],
      { stdio: 'ignore', detached: true }).unref();
    this.objRelay = spawn('powershell.exe', ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', windowsPath(path.resolve('.tfcore/utils/tf-cdp-relay.ps1')), '-ListenPort', String(this.objRelayPort), '-TargetPort', String(vDevTools)], { stdio: 'ignore' });
    await expect.poll(async () => {
      try {
        return (await fetch(`http://localhost:${this.objRelayPort}/json/version`)).ok;
      } catch {
        return false;
      }
    }, { timeout: 150_000, intervals: [2_000] }).toBe(true);
    this.objMine = ps('Get-Process -Name Chatur -ErrorAction SilentlyContinue | ForEach-Object { $_.Id }').split(/\s+/).filter((i) => i && !vBefore.has(i));
    expect(this.objMine.length, 'Chatur started from its Start menu entry').toBeGreaterThan(0);
    expect(ps(`(Get-Process -Id ${this.objMine[0]}).Path`).toLowerCase()).toMatch(/\\programs\\chatur\\chatur\.exe$/);
    this.objBrowser = await chromium.connectOverCDP(`http://localhost:${this.objRelayPort}`);
  }

  /** Quits Chatur as its window's close button does (forced after a minute), then ends the relay. */
  async quit(): Promise<void> {
    try {
      await this.objBrowser?.close();
    } catch {
      /* already gone */
    }
    this.objBrowser = undefined;
    for (const vId of this.objMine) ps(`$p = Get-Process -Id ${vId} -ErrorAction SilentlyContinue; if ($p) { [void]$p.CloseMainWindow() }`);
    await expect.poll(() => this.objMine.filter((i) => ps(`if (Get-Process -Id ${i} -ErrorAction SilentlyContinue) { 'up' } else { 'gone' }`) === 'up').length,
      { timeout: 60_000, intervals: [2_000] }).toBe(0).catch(() => undefined);
    for (const vId of this.objMine) ps(`Stop-Process -Id ${vId} -Force -ErrorAction SilentlyContinue`);
    this.objRelay?.kill();
    if (this.objRelayPort) ps(`Get-CimInstance Win32_Process | Where-Object { $_.CommandLine -and $_.CommandLine.Contains('-ListenPort ${this.objRelayPort}') } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }`);
  }

  /** Quits, ends every program started from the work folder, and deletes the run's folders. */
  async dispose(): Promise<void> {
    await this.quit();
    const vWorkWin = windowsPath(this.work).replace(/'/g, "''");
    ps(`Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith('${vWorkWin}') } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }`);
    rmSync(this.root, { recursive: true, force: true, maxRetries: 10, retryDelay: 1_000 });
  }

  /** Signs in as the Owner test user when the sign-in page shows. */
  async signIn(): Promise<void> {
    const vFirst = await this.viewOn(/^\/(sign-in|start|)$/, 120_000);
    const vEmail = vFirst.getByTestId('input-email');
    if (await vEmail.isVisible({ timeout: 15_000 }).catch(() => false)) {
      const { email, password } = credentials('Owner');
      await vEmail.fill(email);
      await vFirst.getByTestId('input-password').fill(password);
      await vFirst.locator('[data-testid=signin-form] button[type=submit]').first().click();
    }
  }

  /** New project from Start (closing what is open): a solution in its own folder in the work folder, with one project. */
  async newSolution(aSolution: string, aTemplate: string, aProject: string): Promise<Page> {
    const vOpen = this.views().find((p) => new URL(p.url()).pathname === '/');
    if (vOpen) await choose(vOpen, 'file', 'close');
    const vStart = await this.viewOn(/^\/start/, 120_000);
    const vWay = vStart.getByTestId('new-project').or(vStart.getByTestId('way-new-project')).first();
    const vDialog = vStart.getByTestId('new-project-dialog');
    await expect(async () => {
      if (!(await vDialog.isVisible())) await vWay.click();
      await expect(vDialog).toBeVisible({ timeout: 3_000 });
    }).toPass({ timeout: 60_000 });
    await pickTemplate(vStart, aTemplate);
    await vStart.getByTestId('new-project-solution').fill(aSolution);
    await vStart.getByTestId('new-project-name').fill(aProject);
    await vStart.getByTestId('new-project-location').fill(windowsPath(this.work));
    await create(vStart);
    const vMain = await this.mainWindow();
    await expect(vMain.getByTestId('project-switch-name')).toHaveText(aSolution, { timeout: 60_000 });
    return vMain;
  }
}

/** Clicks a menu item of the main window's menu bar; a click before the window is ready is retried. */
export async function choose(aMain: Page, aMenu: string, aItem: string): Promise<void> {
  const vItems = aMain.getByTestId(`menu-${aMenu}-items`);
  await expect(async () => {
    if (!(await vItems.isVisible())) await aMain.getByTestId(`menu-${aMenu}`).click();
    await expect(vItems).toBeVisible({ timeout: 2_500 });
  }).toPass({ timeout: 30_000 });
  await aMain.getByTestId(`menu-${aMenu}-${aItem}`).click();
}

/** Waits for the templates in the open New project dialog and picks one. */
export async function pickTemplate(aPage: Page, aShortName: string): Promise<void> {
  await expect(aPage.getByTestId('template-loading')).toHaveCount(0, { timeout: 180_000 });
  await aPage.getByTestId('template-search').fill(aShortName);
  await aPage.getByTestId(`template-${aShortName}`).dispatchEvent('click');
  await expect(aPage.getByTestId('new-project-framework-button')).toContainText('net10.0', { timeout: 90_000 });
}

/** Presses Create and waits for the dialog to close, failing with dotnet's own words when it could not. */
export async function create(aPage: Page): Promise<void> {
  const vDialog = aPage.getByTestId('new-project-dialog');
  await aPage.getByTestId('new-project-create').click();
  const vState = async () => {
    if (await aPage.getByTestId('new-project-error').isVisible().catch(() => false)) return 'error';
    return (await vDialog.isVisible().catch(() => false)) ? 'open' : 'closed';
  };
  await expect.poll(vState, { timeout: 300_000, intervals: [1_000, 2_000] }).not.toBe('open');
  if ((await vState()) === 'error') throw new Error(`Create failed: ${await aPage.getByTestId('new-project-error').innerText()}`);
}

/** Chooses a run target by name in the toolbar. */
export async function chooseTarget(aMain: Page, aName: string): Promise<void> {
  const vPop = aMain.getByTestId('target-pop');
  await expect(aMain.getByTestId('target').locator('button')).toBeEnabled({ timeout: 60_000 });
  await expect(async () => {
    if (!(await vPop.isVisible())) await aMain.getByTestId('target').locator('button').click();
    await expect(vPop).toBeVisible({ timeout: 2_500 });
  }).toPass({ timeout: 30_000 });
  await vPop.getByText(aName, { exact: true }).click();
  await expect(aMain.getByTestId('target').locator('button')).toContainText(aName);
}

/** Picks a project in the main window's project switcher, as the person does: no path is typed. */
export async function switchProject(aMain: Page, aName: string): Promise<void> {
  if ((await aMain.getByTestId('project-switch-name').innerText()).trim() === aName) return;
  const vPop = aMain.getByTestId('project-switch-pop');
  await expect(async () => {
    if (!(await vPop.isVisible())) await aMain.getByTestId('project-switch').click();
    await expect(vPop).toBeVisible({ timeout: 2_500 });
  }).toPass({ timeout: 30_000 });
  await vPop.getByTestId('project-switch-item-name').filter({ hasText: new RegExp(`^${aName}$`) }).first().click();
  await expect(aMain.getByTestId('project-switch-name')).toHaveText(aName, { timeout: 30_000 });
}
