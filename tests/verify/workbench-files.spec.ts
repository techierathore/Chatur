// Verification of the Workbench project/files/editor/conversation-start rows (verify-phase step 4).
// Black-box: drives the running web harness only; one signed-in page is shared by the tests in this file.
import { baseUrl } from './support/verify-settings';
import { Page, expect } from '@playwright/test';
import { readFileSync, rmSync, writeFileSync } from 'fs';
import { join } from 'path';
import { signIn } from './support/auth';
import {
  test, NAME, MULTI, PROJECT, NOTES, resetFixture, openProject, switchTo, openTargetMenu, openFile, setFolder,
  projectName, tree, tabs, editorText, remoteLabel,
} from './support/workbench-a';
import { freshDir, put, openByDialog, pick } from './support/workbench-b';
import { removeProjectsUnder } from './support/cleanup';

let page: Page;

test.beforeAll(async ({ browser }) => {
  page = await browser.newPage({ baseURL: baseUrl() });
  await signIn(page, 'Yolo');
});
test.afterAll(async () => { await page.close(); });
test.beforeEach(async () => {
  test.setTimeout(90_000);
  resetFixture();
});

test('REQ-FN-007 selected project named in the top bar with its branch, files listed on the left', async () => {
  await openProject(page);
  await expect(projectName(page)).toHaveText(NAME);
  const vTree = page.getByTestId('file-tree');
  await expect(vTree.getByText('Program.cs', { exact: true })).toBeVisible({ timeout: 20_000 });
  await expect(vTree.getByText(`${NAME}.csproj`, { exact: true })).toBeVisible();
  // BRD-222: the branch is named once, at the foot of Files; the toolbar has no branch picker.
  const vBranch = page.getByTestId('files-panel').getByTestId('branch');
  await expect(vBranch).toBeVisible();
  await expect(vBranch).not.toHaveText(/^\s*—\s*$/, { timeout: 20_000 });
  await expect(vBranch).toHaveText(/\S/);
  await expect(page.getByTestId('branch')).toHaveCount(1);
  await expect(page.getByTestId('branch-name')).toHaveText('main');
  const vToolbar = page.getByTestId('toolbar');
  await expect(vToolbar).toBeVisible();
  await expect(vToolbar.locator('[data-testid=branch-pick]')).toHaveCount(0);
  await expect(vToolbar.locator('[data-testid=repo]')).toHaveCount(0);
  await expect(vToolbar.locator('[data-testid=branch]')).toHaveCount(0);
  await expect(vToolbar).not.toContainText('main');
});

test('REQ-FN-008 a project opens straight onto a conversation with a role already chosen', async () => {
  await openProject(page);
  await expect(page.getByTestId('conversation-thread')).toBeVisible({ timeout: 20_000 });
  const vPick = page.getByTestId('agent-pick');
  await expect(vPick).toBeEnabled();
  await expect(vPick).not.toHaveText(/No agent/);
  await expect(vPick).toHaveText(/\S/);
  await expect(page.getByTestId('ask-input')).toBeEnabled();
});

test('REQ-UI-010 picking another project in the top bar makes the Workbench and other screens show it', async () => {
  await openProject(page);
  await openProject(page, MULTI); // make sure the second project is known, then come back to the first
  await openProject(page, NAME);
  await switchTo(page, MULTI);
  const vTree = page.getByTestId('file-tree');
  await expect(vTree.getByText('Multi.cs', { exact: true })).toBeVisible({ timeout: 20_000 });
  await expect(vTree.getByText('Program.cs', { exact: true })).toHaveCount(0);
  await page.goto('/prerequisites');
  await expect(page.getByText(MULTI).first()).toBeVisible({ timeout: 20_000 });
  await page.goto('/repository');
  await expect(page.getByText(MULTI).first()).toBeVisible({ timeout: 20_000 });
  await page.goto('/');
  await expect(projectName(page)).toHaveText(MULTI, { timeout: 20_000 });
});

test('REQ-UI-011 only targets this machine can build are choosable; one needing another machine is shown unavailable', async () => {
  await openProject(page, MULTI);
  await openTargetMenu(page);
  const vPop = page.getByTestId('target-pop');
  const vRemote = vPop.getByRole('menuitemradio').filter({ hasText: remoteLabel() });
  const vBuildable = vPop.getByRole('menuitemradio').filter({ hasText: 'net10.0 ·' });
  await expect(vRemote.first()).toBeVisible();
  await expect(vRemote.first()).toContainText('needs another machine');
  await expect(vRemote.first()).toHaveAttribute('data-disabled', /.*/);
  await expect(vBuildable.first()).toBeVisible();
  await expect(vBuildable.first()).not.toHaveAttribute('data-disabled', /.*/);
  const vBefore = (await page.getByTestId('target').innerText()).trim();
  await vRemote.first().click({ force: true });
  await page.keyboard.press('Escape');
  await expect(page.getByTestId('target')).toHaveText(vBefore);
  await expect(page.getByTestId('target')).not.toContainText(remoteLabel());
});

test('REQ-UI-039 the files card shows the solution and folders, and a folder opens and closes', async () => {
  await openProject(page);
  const vTree = page.getByTestId('file-tree');
  await expect(vTree.getByText(`${NAME}.csproj`, { exact: true })).toBeVisible({ timeout: 20_000 });
  await expect(tree(page, 'Notes')).toBeVisible();
  await setFolder(page, 'Notes', false);
  await expect(tree(page, 'Notes/notes.txt')).toBeHidden();
  await setFolder(page, 'Notes', true);
  await expect(tree(page, 'Notes/notes.txt')).toBeVisible();
  await setFolder(page, 'Notes', false);
  await expect(tree(page, 'Notes/notes.txt')).toBeHidden();
});

test('REQ-UI-039 Refresh in the files header shows a file made on disk outside Chatur', async () => {
  await openProject(page);
  const vTree = page.getByTestId('file-tree');
  await expect(vTree.getByText('Program.cs', { exact: true })).toBeVisible({ timeout: 20_000 });
  const vName = `made-outside-${Date.now()}.txt`;
  const vPath = join(PROJECT, vName);
  writeFileSync(vPath, 'made outside Chatur\n');
  try {
    await expect(vTree.getByText(vName, { exact: true })).toHaveCount(0);
    const vRefresh = page.getByTestId('files-refresh');
    await expect(vRefresh).toHaveAttribute('aria-label', /\S/);
    await expect(vRefresh).toHaveAttribute('title', /\S/);
    await expect(async () => {
      await vRefresh.click();
      await expect(vTree.getByText(vName, { exact: true })).toBeVisible({ timeout: 2_500 });
    }).toPass({ timeout: 30_000 });
  } finally {
    rmSync(vPath, { force: true });
  }
});

test('REQ-UI-040 opening a file from the tree shows its text in a new tab named after the file', async () => {
  await openProject(page);
  await openFile(page, 'Program.cs');
  await expect(tabs(page).getByText('Program.cs', { exact: true })).toBeVisible({ timeout: 20_000 });
  await expect(editorText(page)).toHaveValue(/WBA starting/);
  await expect(editorText(page)).toHaveValue(/WBA tick/);
});

test('REQ-FN-044 changing the text and saving writes the new text to the file on disk', async () => {
  const vFile = join(PROJECT, 'Notes', 'notes.txt');
  await openProject(page);
  await openFile(page, 'Notes/notes.txt');
  await expect(editorText(page)).toHaveValue(NOTES);
  const vNew = 'beta replaced by the test\n';
  await editorText(page).fill(vNew);
  await expect(page.getByTestId('save-file')).toBeEnabled({ timeout: 20_000 });
  await page.getByTestId('save-file').click();
  await expect.poll(() => readFileSync(vFile, 'utf8'), { timeout: 20_000 }).toBe(vNew);
});

test('REQ-UI-041 an unsaved tab is marked, and closing it asks before the change is lost', async () => {
  const vFile = join(PROJECT, 'Notes', 'notes.txt');
  await openProject(page);
  await openFile(page, 'Notes/notes.txt');
  await expect(editorText(page)).toHaveValue(NOTES);
  await expect(tabs(page).locator('[data-dirty="true"]')).toHaveCount(0);
  await editorText(page).fill('typed but never saved\n');
  await expect(tabs(page).locator('[data-dirty="true"]').first()).toBeAttached({ timeout: 20_000 });
  const vClose = tabs(page).getByRole('button', { name: /^Close notes\.txt/ });
  await vClose.click();
  await expect(page.getByTestId('close-unsaved-dialog')).toBeVisible({ timeout: 20_000 });
  await page.getByTestId('close-unsaved-cancel').click();
  await expect(page.getByTestId('close-unsaved-dialog')).toBeHidden();
  await expect(tabs(page).getByText('notes.txt').first()).toBeVisible();
  await expect(editorText(page)).toHaveValue('typed but never saved\n');
  await vClose.click();
  await page.getByTestId('close-unsaved-discard').click();
  await expect(tabs(page).getByText('notes.txt')).toHaveCount(0);
  expect(readFileSync(vFile, 'utf8')).toBe(NOTES);
});

test('REQ-FN-024 opening a project shows the agent Chatur chose and says beside the box why', async () => {
  await openProject(page);
  const vPick = page.getByTestId('agent-pick');
  await expect(vPick).toBeEnabled({ timeout: 20_000 });
  await expect(vPick).not.toHaveText(/No agent/);
  await expect(vPick).toHaveText(/\S/);
  const vWhy = page.getByTestId('agent-why');
  await expect(vWhy).toBeVisible();
  await expect(vWhy).toHaveText(/\S{3,}/);
});

// The rows below look at the clauses the tests above leave open (build of 23 Dec 2026). Each makes its own project.

/** A solution with a project two folders down, opened as a solution. */
async function openNestedSolution(aPage: Page) {
  const vDir = freshDir('nested');
  put(join(vDir, 'src', 'DeepApp', 'DeepApp.csproj'), '<Project Sdk="Microsoft.NET.Sdk">\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n');
  put(join(vDir, 'src', 'DeepApp', 'Inner', 'Deeper', 'leaf.txt'), 'leaf\n');
  const vHead = 'Microsoft Visual Studio Solution File, Format Version 12.00\n';
  const vProject = 'Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "DeepApp", "src\\DeepApp\\DeepApp.csproj", "{11111111-1111-1111-1111-111111111111}"\nEndProject\n';
  put(join(vDir, 'ZedSolution.sln'), `${vHead}${vProject}Global\nEndGlobal\n`);
  // A second solution beside it that sorts first: the tree is rooted in the one that was opened.
  put(join(vDir, 'Another.sln'), `${vHead}Global\nEndGlobal\n`);
  await openByDialog(aPage, 'open-solution', join(vDir, 'ZedSolution.sln'), 'ZedSolution');
  return { dir: vDir, cleanup: () => { removeProjectsUnder(vDir); } };
}

test('REQ-UI-039 the opened solution is the root, nested folders open and close, and stay filled after Refresh', async () => {
  const vFix = await openNestedSolution(page);
  try {
    await expect(tree(page, 'ZedSolution.sln')).toHaveAttribute('data-kind', 'solution', { timeout: 20_000 });
    await expect(page.getByTestId('file-tree').locator('[data-kind=solution]')).toHaveCount(1);
    await setFolder(page, 'src', true);
    await expect(tree(page, 'src/DeepApp')).toHaveAttribute('data-kind', 'project');
    await setFolder(page, 'src/DeepApp', true);
    await setFolder(page, 'src/DeepApp/Inner', true);
    await setFolder(page, 'src/DeepApp/Inner/Deeper', true);
    const vLeaf = tree(page, 'src/DeepApp/Inner/Deeper/leaf.txt');
    await expect(vLeaf).toBeVisible();
    await setFolder(page, 'src/DeepApp/Inner', false);
    await expect(vLeaf).toBeHidden();
    await setFolder(page, 'src/DeepApp/Inner', true);
    await setFolder(page, 'src/DeepApp/Inner/Deeper', true);
    await expect(vLeaf).toBeVisible();
    put(join(vFix.dir, 'src', 'DeepApp', 'Inner', 'Deeper', 'late.txt'), 'late\n');
    await page.getByTestId('files-refresh').click();
    await expect(tree(page, 'src/DeepApp/Inner/Deeper/late.txt')).toBeVisible({ timeout: 20_000 });
    await expect(vLeaf).toBeVisible();
  } finally {
    vFix.cleanup();
  }
});

test('REQ-UI-040 a file whose tab was closed opens again from its row in the tree', async () => {
  await openProject(page);
  await openFile(page, 'Program.cs');
  await tabs(page).getByRole('button', { name: /^Close Program\.cs/ }).click();
  await expect(tabs(page).getByText('Program.cs', { exact: true })).toHaveCount(0);
  await tree(page, 'Program.cs').locator('[data-slot=tree-item-row]').first().click();
  await expect(tabs(page).getByText('Program.cs', { exact: true })).toBeVisible({ timeout: 10_000 });
  await expect(editorText(page)).toHaveValue(/WBA starting/);
  // and after the whole view was closed, the same row brings it back
  await page.getByTestId('close-file-view').click();
  await expect(page.getByTestId('files-area')).toHaveCount(0);
  await tree(page, 'Program.cs').locator('[data-slot=tree-item-row]').first().click();
  await expect(editorText(page)).toHaveValue(/WBA starting/, { timeout: 10_000 });
});

test('REQ-FN-044 the button, the menu and the keyboard each save, keeping the file\'s line endings and byte order mark', async () => {
  const vFile = join(PROJECT, 'Notes', 'windows.txt');
  const vHex = (aText: string) => Buffer.concat([Buffer.from([0xef, 0xbb, 0xbf]), Buffer.from(aText, 'utf8')]).toString('hex');
  writeFileSync(vFile, Buffer.from(vHex('one\r\ntwo\r\n'), 'hex'));
  try {
    await openProject(page);
    await openFile(page, 'Notes/windows.txt');
    await expect(editorText(page)).toHaveValue('one\ntwo\n');
    const vDirty = tabs(page).locator('[data-dirty="true"]');
    const vOnDisk = () => readFileSync(vFile).toString('hex');

    // no waiting between the typing and each save: what was typed is what is written
    await editorText(page).fill('by the button é\ntwo\n');
    await page.getByTestId('save-file').click();
    await expect.poll(vOnDisk, { timeout: 20_000 }).toBe(vHex('by the button é\r\ntwo\r\n'));
    await expect(vDirty).toHaveCount(0);

    await editorText(page).fill('by the menu\ntwo\n');
    await pick(page, 'file', 'save');
    await expect.poll(vOnDisk, { timeout: 20_000 }).toBe(vHex('by the menu\r\ntwo\r\n'));

    for (const vKey of ['Control+s', 'Meta+s']) {
      await editorText(page).fill(`by ${vKey}\ntwo\n`);
      await editorText(page).press(vKey);
      await expect.poll(vOnDisk, { timeout: 20_000 }).toBe(vHex(`by ${vKey}\r\ntwo\r\n`));
      await expect(vDirty).toHaveCount(0);
    }

    // typing and then typing it back leaves nothing unsaved
    await editorText(page).fill('other\n');
    await expect(vDirty).toHaveCount(1);
    await editorText(page).fill('by Meta+s\ntwo\n');
    await expect(vDirty).toHaveCount(0);
  } finally {
    rmSync(vFile, { force: true });
  }
});

test('REQ-UI-041 a change typed just before switching or closing stays with its own file and is asked about', async () => {
  await openProject(page);
  await openFile(page, 'Program.cs');
  await openFile(page, 'Notes/notes.txt');
  const vProgram = readFileSync(join(PROJECT, 'Program.cs'), 'utf8').replace(/\r\n/g, '\n');

  // typed, then the other tab picked at once
  await editorText(page).fill('typed just before switching\n');
  await tabs(page).getByText('Program.cs', { exact: true }).click();
  await expect(editorText(page)).toHaveValue(vProgram);
  await page.waitForTimeout(600);
  await expect(tabs(page).locator('[data-dirty="true"]')).toHaveCount(1);
  await expect(editorText(page)).toHaveValue(vProgram);
  await tabs(page).getByText('notes.txt', { exact: true }).click();
  await expect(editorText(page)).toHaveValue('typed just before switching\n');

  // typed, then closed at once
  await openProject(page);
  await openFile(page, 'Notes/notes.txt');
  await editorText(page).fill('typed just before closing\n');
  await tabs(page).getByRole('button', { name: /^Close notes\.txt/ }).click();
  await expect(page.getByTestId('close-unsaved-dialog')).toBeVisible({ timeout: 10_000 });
  await page.getByTestId('close-unsaved-discard').click();
  expect(readFileSync(join(PROJECT, 'Notes', 'notes.txt'), 'utf8')).toBe(NOTES);
});

test('REQ-FN-044 text typed key by key in the middle of a file is saved as typed', async () => {
  const vFile = join(PROJECT, 'Notes', 'notes.txt');
  await openProject(page);
  await openFile(page, 'Notes/notes.txt');
  await expect(editorText(page)).toHaveValue(NOTES);
  // the cursor goes after "alpha " and stays with what is typed: a cursor thrown to the end would split the words
  await editorText(page).evaluate((aArea: HTMLTextAreaElement) => { aArea.focus(); aArea.setSelectionRange(6, 6); });
  await editorText(page).pressSequentially('typed quickly, one key at a time, before ', { delay: 5 });
  await editorText(page).press('Control+s');
  await expect.poll(() => readFileSync(vFile, 'utf8'), { timeout: 20_000 }).toBe('alpha typed quickly, one key at a time, before notes line\n');
});
