// Test-fixture access to the harness's own SQLite file (verify-phase step 4). Used only to SEED a state the
// UI cannot produce (a correction row, a refused write) and to RESTORE what a test changed — never to decide a verdict
// on its own; every assertion goes through the UI except where the acceptance line itself is about the database.
import { REPO_ROOT, baseUrl, verifySetting } from './verify-settings';
import { DatabaseSync } from 'node:sqlite';
import { deleteProjects } from './cleanup';
import * as path from 'path';
import { existsSync, readFileSync } from 'fs';

const REPO = REPO_ROOT;

// Follows the booted instance: CHATUR_DB wins, otherwise the signed-in account's own file under
// run-<port of BASE_URL>/harness-data. Each account has its own database (BRD-210); the harness keeps
// harness-data/accounts/current.txt naming the folder of whoever signed in last. Before anyone has signed
// in, it is the install's own harness-data/chatur.db, which no account is ever shown (BRD-214).
const PORT = (() => {
  try {
    return new URL(baseUrl('http://localhost:5280')).port || '5280';
  } catch {
    return '5280';
  }
})();
export const HARNESS_DATA = path.resolve(REPO, `tests/.artifacts/verify/run-${PORT}/harness-data`);

/** The install's own database file: what was kept before accounts, and the device id. */
export const INSTALL_DB = path.join(HARNESS_DATA, 'chatur.db');

/** The database file of whoever signed in last, or the install's when nobody has yet. */
export function dbPath(): string {
  const vOverride = verifySetting('HarnessDatabaseFile');
  if (vOverride) return vOverride;
  const vPointer = path.join(HARNESS_DATA, 'accounts', 'current.txt');
  if (existsSync(vPointer)) {
    const vFolder = readFileSync(vPointer, 'utf8').trim();
    if (vFolder.length > 0) return path.join(HARNESS_DATA, 'accounts', vFolder, 'chatur.db');
  }
  return INSTALL_DB;
}

export type Row = Record<string, string | number | null>;

export function open(): DatabaseSync {
  const vDb = new DatabaseSync(dbPath());
  vDb.exec('PRAGMA busy_timeout=10000');
  vDb.exec('PRAGMA foreign_keys=OFF');
  return vDb;
}

export function query(aSql: string, ...aArgs: (string | number | null)[]): Row[] {
  const vDb = open();
  try {
    return vDb.prepare(aSql).all(...aArgs) as Row[];
  } finally {
    vDb.close();
  }
}

export function run(aSql: string, ...aArgs: (string | number | null)[]): number {
  const vDb = open();
  try {
    const vResult = vDb.prepare(aSql).run(...aArgs);
    return Number(vResult.lastInsertRowid);
  } finally {
    vDb.close();
  }
}

export type Snapshot = Record<string, Row[]>;

/** Copies whole tables so a test can put them back exactly as they were. */
export function snapshot(aTables: string[]): Snapshot {
  const vSnap: Snapshot = {};
  for (const vTable of aTables) vSnap[vTable] = query(`SELECT * FROM "${vTable}"`);
  return vSnap;
}

export function restore(aSnap: Snapshot): void {
  const vDb = open();
  try {
    // A project the test made is not in the snapshot and goes when Project is put back. Its own rows (run targets,
    // sessions, …) must go with it, or SQLite hands its reused id, and those rows, to the next project opened
    // (verify of 10 Dec 2026: WbAFilesApp inherited WaySolution's run target and built WaySolution.sln).
    if (aSnap.Project) {
      const vKept = new Set(aSnap.Project.map((r) => Number(r.ProjectId)));
      const vNow = (vDb.prepare('SELECT ProjectId FROM Project').all() as { ProjectId: number }[]).map((r) => Number(r.ProjectId));
      deleteProjects(vDb, vNow.filter((i) => !vKept.has(i)));
    }
    vDb.exec('BEGIN');
    for (const [vTable, vRows] of Object.entries(aSnap)) {
      vDb.exec(`DELETE FROM "${vTable}"`);
      for (const vRow of vRows) {
        const vCols = Object.keys(vRow);
        vDb
          .prepare(`INSERT INTO "${vTable}" (${vCols.map((c) => `"${c}"`).join(',')}) VALUES (${vCols.map(() => '?').join(',')})`)
          .run(...(vCols.map((c) => vRow[c]) as (string | number | null)[]));
      }
    }
    vDb.exec('COMMIT');
  } finally {
    vDb.close();
  }
}

export const ROLE_TABLES = ['Role', 'RoleCommand', 'RoleRight', 'Rule', 'RoleVersionHistory'];
