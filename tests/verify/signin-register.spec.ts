// Acceptance tests: Sign in and Register (REQ-UI-001..004, REQ-FN-001..005). Black-box, web harness.
import { test, expect, Browser, BrowserContext, Page } from '@playwright/test';
import { constants, privateDecrypt, randomBytes } from 'crypto';
import { DatabaseSync } from 'node:sqlite';
import { credentials } from './support/auth';
import { testUser } from './support/settings';
import { Received, StandInApp, startStandInApp } from './support/standin-app';

// The harness keeps the signed-in session in one server-side store; run with --workers=1 for stable results.
//
// Owner rule, 2026-11-01: a verify test NEVER creates an account on the shared App Manager. No address is
// built at run time; the Register tests type test user 1 (docs/Chatur-UsageGuide.md "Test users", read from
// tests/verify/test-settings.json), and a Register submit happens only after that same address has signed
// in successfully earlier in the same test (provenBySignIn). If the sign-in is refused, the test stops
// without submitting. "Register creates the account" is a hand step in the checklist, not an automated one.

const STRONG = 'Tflens2026!';

async function expectProjects(aPage: Page): Promise<void> {
  // Projects = Start (/start). Start deliberately forwards to the Workbench (/) when a project is already
  // selected (REQ-FN-006), so either is "the Projects screen opened, signed in".
  await expect(aPage).toHaveURL(/^[^?#]*\/(start)?([?#].*)?$/, { timeout: 30_000 });
  await expect(aPage.locator('[data-testid=recent-side], [data-testid=toolbar]').first()).toBeVisible({ timeout: 30_000 });
  await expect(aPage.getByTestId('input-password')).toHaveCount(0);
}

/** Opens a page and waits for the Blazor circuit to attach, so typed values are not wiped by the late re-render. */
async function openInteractive(aPage: Page, aPath: string): Promise<void> {
  const vSocket = aPage.waitForEvent('websocket', { timeout: 30_000 }).catch(() => null);
  await aPage.goto(aPath, { waitUntil: 'networkidle' });
  await vSocket;
  await aPage.waitForTimeout(1000);
}

/** Same steps as support/auth.ts signIn, but waits for the Blazor circuit first (typed values are otherwise flaky). */
async function signIn(aPage: Page, aUser: 'Owner' | 'Second' | 'Yolo'): Promise<void> {
  const { email, password } = credentials(aUser);
  await openInteractive(aPage, '/sign-in');
  await aPage.getByTestId('input-email').fill(email);
  await aPage.getByTestId('input-password').fill(password);
  await aPage.locator('[data-testid=signin-form] button[type=submit]').first().click();
  await expect(aPage).not.toHaveURL(/\/sign-in/, { timeout: 30_000 });
}

/** Signs out through the account menu, so Register opens as it does for a new visitor. */
async function signOut(aPage: Page): Promise<void> {
  await openInteractive(aPage, '/');
  await expect(async () => {
    if (!(await aPage.getByTestId('account-pop').isVisible())) await aPage.getByTestId('account').click();
    await expect(aPage.getByTestId('sign-out')).toBeVisible({ timeout: 2_500 });
  }).toPass({ timeout: 30_000 });
  await aPage.getByTestId('sign-out').click();
  await expect(aPage).toHaveURL(/\/sign-in/, { timeout: 30_000 });
}

/**
 * The guard every Register submit sits behind: signs in as test user 1 through the real Sign in screen and
 * returns that user's address only when the sign-in succeeded (the account exists, so a Register submit with
 * it can never create one). Signs out again afterwards. When App Manager refuses the sign-in it returns null
 * and the caller stops without submitting anything.
 */
async function provenBySignIn(aPage: Page): Promise<string | null> {
  const { email, password } = testUser('Owner');
  await openInteractive(aPage, '/sign-in');
  if (!/\/sign-in/.test(aPage.url())) {
    await signOut(aPage); // a session left by an earlier test is not a sign-in made by this one
    await openInteractive(aPage, '/sign-in');
  }
  await aPage.getByTestId('input-email').fill(email);
  await aPage.getByTestId('input-password').fill(password);
  await aPage.locator('[data-testid=signin-form] button[type=submit]').first().click();
  const vOutcome = await Promise.race([
    aPage.waitForURL((aUrl) => !/\/sign-in/.test(aUrl.pathname), { timeout: 45_000 }).then(() => 'in' as const),
    aPage.getByTestId('signin-error').waitFor({ state: 'visible', timeout: 45_000 }).then(() => 'refused' as const),
  ]).catch(() => 'refused' as const);
  if (vOutcome !== 'in') return null;
  await signOut(aPage);
  return email;
}

/** Runs the guard and stops the test, without submitting anything, when the sign-in was refused. */
async function provenOrStop(aPage: Page): Promise<string> {
  const vEmail = await provenBySignIn(aPage);
  test.skip(
    vEmail === null,
    'Test user 1 could not sign in on the production App Manager, so no Register submit is made (owner rule 2026-11-01).',
  );
  return vEmail!;
}

async function fillRegister(aPage: Page, aEmail: string, aPassword: string, aConfirm = aPassword): Promise<void> {
  await openInteractive(aPage, '/register');
  await aPage.getByTestId('input-first-name').fill('Verify');
  await aPage.getByTestId('input-last-name').fill('Tester');
  await aPage.getByTestId('input-email').fill(aEmail);
  await aPage.getByTestId('input-password').fill(aPassword);
  await aPage.getByTestId('input-confirm').fill(aConfirm);
}

// REQ-FN-001 and REQ-FN-002 are about what Chatur SENDS, which no browser sees: these two run their own copy of
// the published app against a local App Manager stand-in (support/standin-app.ts) and read what it received.
// The account is made up and exists nowhere.
const STANDIN_EMAIL = 'standin-signin@example.invalid';

/** Signs in on the copy through the real Sign in screen with the made-up account. */
async function signInToStandIn(aPage: Page, aPassword: string): Promise<void> {
  await openInteractive(aPage, '/sign-in');
  await aPage.getByTestId('input-email').fill(STANDIN_EMAIL);
  await aPage.getByTestId('input-password').fill(aPassword);
  await aPage.getByTestId('signin-submit').click();
  await expect(aPage).not.toHaveURL(/\/sign-in/, { timeout: 30_000 });
}

/** A new browser on the copy, signed in; hands the page over. */
async function signedInContext(aBrowser: Browser, aApp: StandInApp, aPassword: string): Promise<{ context: BrowserContext; page: Page }> {
  const vContext = await aBrowser.newContext({ baseURL: aApp.url });
  const vPage = await vContext.newPage();
  await signInToStandIn(vPage, aPassword);
  return { context: vContext, page: vPage };
}

const calls = (aReceived: Received[], aPath: string) => aReceived.filter((r) => r.path.toLowerCase() === `/${aPath}`);

/** Every string value anywhere in a JSON body, so an escaped character cannot hide a value. */
function strings(aValue: unknown): string[] {
  if (typeof aValue === 'string') return [aValue];
  if (aValue && typeof aValue === 'object') return Object.entries(aValue).flatMap(([k, v]) => [k, ...strings(v)]);
  return [];
}

/** The device id Settings ▸ Account shows for this installation. */
async function shownDeviceId(aPage: Page): Promise<string> {
  await openInteractive(aPage, '/settings/account');
  await expect(aPage.getByTestId('device-id')).toHaveText(/^[0-9a-f]{32}$/, { timeout: 20_000 });
  return (await aPage.getByTestId('device-id').innerText()).trim();
}

/** The device ids the installation's own database holds. */
function storedDeviceIds(aDbFile: string): string[] {
  const vDb = new DatabaseSync(aDbFile, { readOnly: true });
  try {
    return (vDb.prepare('SELECT DeviceId FROM Installation').all() as { DeviceId: string }[]).map((r) => r.DeviceId);
  } finally {
    vDb.close();
  }
}

test('REQ-UI-001 sign in opens Projects', async ({ page }) => {
  await signIn(page, 'Yolo');
  await expectProjects(page);
});

test('REQ-FN-001 password is sent encrypted and never in plain text', async ({ browser }) => {
  test.setTimeout(240_000);
  const vPassword = `Made-Up-Pw-${randomBytes(8).toString('hex')}!`;
  const vApp = await startStandInApp();
  try {
    const { context } = await signedInContext(browser, vApp, vPassword);
    await context.close();
    const vReceived = await vApp.received();

    const vLogins = calls(vReceived, 'authsvc/device-login');
    expect(vLogins).toHaveLength(1);
    const vBody = JSON.parse(vLogins[0].body) as Record<string, unknown>;
    expect(vBody.email).toBe(STANDIN_EMAIL); // the body really was captured
    expect(vBody).not.toHaveProperty('password');
    // The password field opens, with the stand-in's private key, to exactly what was typed.
    const vOpened = privateDecrypt(
      { key: vApp.privateKey, padding: constants.RSA_PKCS1_OAEP_PADDING, oaepHash: 'sha256' },
      Buffer.from(vBody.encryptedPassword as string, 'base64'),
    ).toString('utf8');
    expect(vOpened).toBe(vPassword);

    // And the typed password is nowhere in anything that was sent: path, headers or body.
    const vForms = [vPassword, encodeURIComponent(vPassword), Buffer.from(vPassword).toString('base64')];
    for (const vRequest of vReceived) {
      const vParts = [
        vRequest.path,
        decodeURIComponent(vRequest.path),
        ...vRequest.headers.flat(),
        vRequest.body,
        ...(vRequest.body ? strings(JSON.parse(vRequest.body)) : []),
      ];
      const vLeaks = vParts.filter((p) => vForms.some((f) => p.includes(f))).length;
      expect(vLeaks, `${vRequest.method} ${vRequest.path} carries the plain password`).toBe(0);
    }
  } finally {
    await vApp.stop();
  }
});

test('REQ-UI-002 wrong password shows the server message and stays on Sign in', async ({ page }) => {
  const { email } = credentials('Yolo');
  await openInteractive(page, '/sign-in');
  await page.getByTestId('input-email').fill(email);
  await page.getByTestId('input-password').fill('Wrong-Password-000!');
  await page.locator('[data-testid=signin-form] button[type=submit]').first().click();
  const vError = page.getByTestId('signin-error');
  await expect(vError).toBeVisible({ timeout: 30_000 });
  const vText = (await vError.innerText()).trim();
  expect(vText.length).toBeGreaterThan(0);
  await expect(page).toHaveURL(/\/sign-in/);
  await page.screenshot({ path: 'tests/.artifacts/verify/signin-register-ui002.png' });
});

test('REQ-FN-002 device identifier is sent and stays the same', async ({ browser }) => {
  test.setTimeout(240_000);
  const vPassword = `Made-Up-Pw-${randomBytes(8).toString('hex')}!`;
  const vApp = await startStandInApp(); // an empty data folder: this is the installation's first run
  try {
    // First run: sign in; the id sent is the one the installation generated and keeps.
    const vFirst = await signedInContext(browser, vApp, vPassword);
    const vDeviceId = await shownDeviceId(vFirst.page);
    expect(storedDeviceIds(vApp.installDb)).toEqual([vDeviceId]);
    // Signing out and in again.
    await signOut(vFirst.page);
    await signInToStandIn(vFirst.page, vPassword);
    await vFirst.context.close();

    // Closing Chatur and opening it again on the same data.
    await vApp.restart();
    const vSecond = await signedInContext(browser, vApp, vPassword);
    expect(await shownDeviceId(vSecond.page)).toBe(vDeviceId);
    await vSecond.context.close();
    expect(storedDeviceIds(vApp.installDb)).toEqual([vDeviceId]);

    const vReceived = await vApp.received();
    const vSent = calls(vReceived, 'authsvc/device-login').map((r) => JSON.parse(r.body).deviceInfo.deviceId as string);
    expect(vSent).toEqual([vDeviceId, vDeviceId, vDeviceId]);
    // Every call to App Manager names the installation the same way.
    const vHeaders = vReceived.map((r) => r.headers.find(([n]) => n.toLowerCase() === 'x-device-id')?.[1]);
    expect(vHeaders.filter((h) => h !== vDeviceId)).toEqual([]);
  } finally {
    await vApp.stop();
  }
});

test('REQ-FN-002 Settings ▸ Account names this installation by a device id that is the same after signing out and in again', async ({ browser }) => {
  // The same id as the screen shows it, on the verify's own copy: one 32-character value that signing out and in
  // again does not change. What is sent is read from the stand-in by the test above.
  const vContext = await browser.newContext();
  const vPage = await vContext.newPage();
  await signIn(vPage, 'Yolo');
  await openInteractive(vPage, '/settings/account');
  await expect(vPage.getByTestId('machine-panel')).not.toContainText('not read yet');
  await expect(vPage.getByTestId('device-id')).toHaveText(/^[0-9a-f]{32}$/, { timeout: 20_000 });
  const vFirst = (await vPage.getByTestId('device-id').innerText()).trim();
  await signOut(vPage);
  await signIn(vPage, 'Yolo');
  await openInteractive(vPage, '/settings/account');
  await expect(vPage.getByTestId('device-id')).toHaveText(/^[0-9a-f]{32}$/, { timeout: 20_000 });
  expect((await vPage.getByTestId('device-id').innerText()).trim()).toBe(vFirst);
  await vContext.close();
});

test('REQ-FN-003 reopening Chatur while signed in opens Projects without a password', async ({ browser }) => {
  const vContext = await browser.newContext();
  const vFirst = await vContext.newPage();
  await signIn(vFirst, 'Yolo');
  await expectProjects(vFirst);
  await vFirst.close(); // "close Chatur"

  const vSecond = await vContext.newPage(); // "open it again"
  await vSecond.goto('/', { waitUntil: 'networkidle' });
  await expect(vSecond.locator('[data-testid=recent-side], [data-testid=toolbar]').first()).toBeVisible({ timeout: 30_000 });
  await expect(vSecond).not.toHaveURL(/\/sign-in/);
  await expect(vSecond.getByTestId('input-password')).toHaveCount(0);
  await vContext.close();
});

test('REQ-FN-004 the Register form checks what is typed and refuses an address that already has an account', async ({ page }) => {
  // The submit that creates a new account is a hand step (checklist REQ-FN-004, 2026-11-04): a test never
  // creates an account on the shared App Manager. This test signs in as test user 1 first, then checks the
  // form's own validation and the "already in use" path with that same, existing address.
  const vEmail = await provenOrStop(page);

  // A weak password is refused on the screen; nothing is sent.
  await fillRegister(page, vEmail, 'weak');
  await page.getByTestId('register-submit').click();
  await expect(page.getByTestId('password-error')).toBeVisible({ timeout: 15_000 });
  await expect(page).toHaveURL(/\/register/);

  // A confirm that does not match is refused on the screen; nothing is sent.
  await fillRegister(page, vEmail, STRONG, `${STRONG}x`);
  await page.getByTestId('register-submit').click();
  await expect(page.getByTestId('register-error')).toContainText('do not match', { timeout: 15_000 });
  await expect(page).toHaveURL(/\/register/);

  // A valid form with an address that already has an account is refused by App Manager: no new account,
  // no Projects screen, the reason under the email field.
  await fillRegister(page, vEmail, STRONG);
  await page.getByTestId('register-submit').click();
  await expect(page.getByTestId('email-error')).toBeVisible({ timeout: 30_000 });
  await expect(page).toHaveURL(/\/register/);
  await expect(page.getByTestId('recent-side')).toHaveCount(0);
  await page.screenshot({ path: 'tests/.artifacts/verify/signin-register-fn004.png' });
});

test('REQ-UI-003 password rule shows which parts are met while typing', async ({ page }) => {
  await openInteractive(page, '/register');
  const vPassword = page.getByTestId('input-password');
  const vRules = ['rule-length', 'rule-capital', 'rule-number', 'rule-special'];
  // Blazor Server re-renders after a round trip per keystroke, so poll until the screen settles.
  const vExpectMet = async (aId: string, aMet: boolean) =>
    expect
      .poll(async () => ((await page.getByTestId(aId).getAttribute('class')) ?? '').includes('text-alert-success'), {
        message: `${aId} met=${aMet}`,
        timeout: 10_000,
      })
      .toBe(aMet);

  await vPassword.pressSequentially('abc');
  for (const vId of vRules) await vExpectMet(vId, false);

  await vPassword.fill('');
  await vPassword.pressSequentially('abcdefgh');
  await vExpectMet('rule-length', true);
  await vExpectMet('rule-capital', false);
  await vExpectMet('rule-number', false);
  await vExpectMet('rule-special', false);
  await expect(page.getByTestId('strength-value')).toContainText('1 of 4');

  await vPassword.fill('');
  await vPassword.pressSequentially(STRONG);
  for (const vId of vRules) await vExpectMet(vId, true);
  await expect(page.getByTestId('strength-value')).toContainText('4 of 4');

  await vPassword.press('Backspace'); // drops the special character
  await vExpectMet('rule-special', false);
  await vExpectMet('rule-length', true);
});

test('REQ-FN-005 weak password is refused and the field is marked', async ({ page }) => {
  // An existing address (test user 1, signed in first) and a weak password: never a valid registration.
  const vEmail = await provenOrStop(page);
  await fillRegister(page, vEmail, 'weak');
  await page.getByTestId('register-submit').click();
  await expect(page.getByTestId('password-error')).toBeVisible({ timeout: 15_000 });
  await expect(page.getByTestId('field-password')).toBeVisible();
  await expect(page).toHaveURL(/\/register/);
  // It was refused before being sent: App Manager never answered, so there is no "already in use" message.
  await expect(page.getByTestId('email-error')).toBeHidden();
  await page.screenshot({ path: 'tests/.artifacts/verify/signin-register-fn005.png' });
});

test('REQ-UI-004 email already in use shows the server message and keeps what was typed', async ({ page }) => {
  // Test user 1 signs in first, so the address is known to exist and the submit cannot create an account.
  const vEmail = await provenOrStop(page);
  await fillRegister(page, vEmail, STRONG);
  await page.getByTestId('register-submit').click();
  const vError = page.getByTestId('email-error');
  await expect(vError).toBeVisible({ timeout: 30_000 });
  expect((await vError.innerText()).trim().length).toBeGreaterThan(0);
  await expect(page).toHaveURL(/\/register/);
  await expect(page.getByTestId('input-first-name')).toHaveValue('Verify');
  await expect(page.getByTestId('input-last-name')).toHaveValue('Tester');
  await expect(page.getByTestId('input-email')).toHaveValue(vEmail);
  await expect(page.getByTestId('input-password')).toHaveValue(STRONG);
  await expect(page.getByTestId('input-confirm')).toHaveValue(STRONG);
  await page.screenshot({ path: 'tests/.artifacts/verify/signin-register-ui004.png' });
});
