// A second copy of the published web harness, signed in against its own local App Manager stand-in
// (appmanager-standin.py), for the rows whose acceptance is about what Chatur SENDS to App Manager
// (REQ-FN-001, REQ-FN-002): a browser never sees that request, the stand-in does. The copy under test is the
// one already published for BASE_URL (tests/.artifacts/verify/run-<port>), started again on a free port with
// an empty data folder of its own, so it works the same when the verify's main copy talks to the real App
// Manager. Both processes are stopped by their own process id. Only made-up accounts and passwords are used.
import { ChildProcess, spawn } from 'child_process';
import { generateKeyPairSync, KeyObject } from 'crypto';
import { closeSync, existsSync, mkdirSync, openSync, rmSync, writeFileSync } from 'fs';
import * as path from 'path';
import { freePort } from './ports';
import { REPO_ROOT, baseUrl } from './verify-settings';

/** One request the stand-in received, as it arrived. */
export interface Received {
  method: string;
  path: string;
  headers: [string, string][];
  body: string;
}

export interface StandInApp {
  /** The copy's own address. */
  url: string;
  /** The copy's install database (where the installation's device id is kept). */
  installDb: string;
  /** The private half of the key the stand-in hands out; only it opens the password Chatur sends. */
  privateKey: KeyObject;
  /** Everything the stand-in has received so far, oldest first. */
  received(): Promise<Received[]>;
  /** Stops the app and starts the same copy again on the same data. */
  restart(): Promise<void>;
  /** Stops both processes and removes the data folder. */
  stop(): Promise<void>;
}

async function waitFor(aUrl: string, aChild: ChildProcess, aWhat: string): Promise<void> {
  for (let i = 0; i < 240; i++) {
    if (aChild.exitCode !== null) throw new Error(`${aWhat} exited with code ${aChild.exitCode}`);
    try {
      if ((await fetch(aUrl, { signal: AbortSignal.timeout(2_000) })).ok) return;
    } catch {
      // not listening yet
    }
    await new Promise((r) => setTimeout(r, 500));
  }
  throw new Error(`${aWhat} did not answer at ${aUrl}`);
}

async function end(aChild: ChildProcess | undefined): Promise<void> {
  if (!aChild || aChild.exitCode !== null || aChild.signalCode !== null) return;
  const vGone = new Promise<void>((r) => aChild.once('exit', () => r()));
  aChild.kill('SIGTERM');
  const vForce = setTimeout(() => aChild.kill('SIGKILL'), 15_000);
  await vGone;
  clearTimeout(vForce);
}

/** Starts the stand-in and the app copy; resolves once both answer. */
export async function startStandInApp(): Promise<StandInApp> {
  const vBase = baseUrl();
  if (!vBase) throw new Error('BASE_URL is not set: start the harness with tf-verify-boot.sh first.');
  const vPublished = path.join(REPO_ROOT, 'tests', '.artifacts', 'verify', `run-${new URL(vBase).port}`);
  const vDll = path.join(vPublished, 'Chatur.WebHarness.dll');
  if (!existsSync(vDll)) throw new Error(`no published harness at ${vPublished}`);

  const vStandInPort = await freePort();
  const vAppPort = await freePort([vStandInPort]);
  const vDir = path.join(REPO_ROOT, 'tests', '.artifacts', 'verify', `standin-app-${vAppPort}`);
  const vData = path.join(vDir, 'data');
  rmSync(vDir, { recursive: true, force: true });
  mkdirSync(vData, { recursive: true });

  const vKeys = generateKeyPairSync('rsa', { modulusLength: 2048 });
  const vPublicPem = path.join(vDir, 'public.pem');
  writeFileSync(vPublicPem, vKeys.publicKey.export({ type: 'spki', format: 'pem' }));
  // The harness's own test-settings file for this copy: no test user signs in to it, no licence, no provider.
  const vSettings = path.join(vDir, 'settings.json');
  writeFileSync(vSettings, JSON.stringify({ testUsers: {} }));

  const vLog = openSync(path.join(vDir, 'output.log'), 'a');
  const vStandInUrl = `http://127.0.0.1:${vStandInPort}/`;
  const vUrl = `http://localhost:${vAppPort}`;
  let vStandIn: ChildProcess | undefined;
  let vApp: ChildProcess | undefined;

  const startApp = async (): Promise<void> => {
    vApp = spawn(
      'dotnet',
      [
        vDll,
        '--urls', vUrl,
        '--contentRoot', path.join(REPO_ROOT, 'src', 'Chatur.WebHarness'),
        '--webroot', path.join(vPublished, 'wwwroot'),
        `--AppManager:BaseUrl=${vStandInUrl}`,
        // A real key from this machine's user secrets has no business on a stand-in.
        '--AppManager:ApiKey=',
        '--AppManager:ApiSecret=',
        `--Chatur:TestSettingsPath=${vSettings}`,
      ],
      { env: { ...process.env, ASPNETCORE_ENVIRONMENT: 'Development', CHATUR_TEST_DATA: vData }, stdio: ['ignore', vLog, vLog] },
    );
    await waitFor(`${vUrl}/healthz`, vApp, 'the harness copy');
  };

  const stop = async (): Promise<void> => {
    await end(vApp);
    await end(vStandIn);
    closeSync(vLog);
    rmSync(vDir, { recursive: true, force: true });
  };

  try {
    vStandIn = spawn(
      'python3',
      ['-I', path.join(__dirname, 'appmanager-standin.py'), String(vStandInPort), vPublicPem, path.join(vDir, 'requests.log')],
      { stdio: ['ignore', vLog, vLog] },
    );
    await waitFor(`${vStandInUrl}healthz`, vStandIn, 'the App Manager stand-in');
    await startApp();
  } catch (aError) {
    await stop();
    throw aError;
  }

  return {
    url: vUrl,
    installDb: path.join(vData, 'chatur.db'),
    privateKey: vKeys.privateKey,
    received: async () => ((await (await fetch(`${vStandInUrl}_received`)).json()) as { data: Received[] }).data,
    restart: async () => {
      await end(vApp);
      await startApp();
    },
    stop,
  };
}
