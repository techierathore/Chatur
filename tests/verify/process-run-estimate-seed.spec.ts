// The Process run screen's "So far, against the estimate" panel (REQ-UI-087; mockups/process-run.html, `run-against-estimate`)
// needs a run that kept an estimate. No run in the test data did, so the panel could not be seen. tests/verify/seed/process-run.sh
// now writes run 9087 (verify-phase, 34 rows, the mockup's figures) with its kept estimate; this spec runs that seed against the
// app under test and checks the panel shows the figures. Black-box, web harness.
import { baseUrl } from './support/verify-settings';
import { execFileSync } from 'child_process';
import { join } from 'path';
import { expect, test } from '@playwright/test';
import { signIn } from './support/auth';

const SEED_RUN = 9087;

/**
 * REQ-UI-087 the seeded run that kept an estimate shows its panel: output tokens so far beside the estimate's low, middle and
 * high, and the time so far beside the estimate's, uncombined, with the model and tier the estimate was made for.
 */
test('REQ-UI-087 a run that kept an estimate shows the so-far panel with its figures', async ({ page }) => {
  await signIn(page, 'Owner');
  const vBase = baseUrl('http://localhost:5280');
  execFileSync('bash', [join(__dirname, 'seed/process-run.sh')], { env: { ...process.env, TF_BASE: vBase }, stdio: 'pipe' });
  await page.goto(`${vBase}/processes/${SEED_RUN}/run`, { waitUntil: 'domcontentloaded' });
  await expect(page.getByTestId('run-against-estimate')).toBeVisible({ timeout: 60_000 });
  await expect(page.getByTestId('so-far-tokens')).toHaveText('9,800');
  await expect(page.getByTestId('estimate-tokens')).toHaveText(/7,000.*11,000.*16,000/);
  await expect(page.getByTestId('so-far-time')).toHaveText('6 m');
  await expect(page.getByTestId('estimate-time')).toContainText('14 m');
  await expect(page.getByTestId('run-against-model')).toContainText('tier 2');
  await expect(page.getByTestId('run-against-note')).toContainText('34 rows');
});
