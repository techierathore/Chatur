// Fixtures for run-browser-choice.spec.ts (BRD-299 to BRD-302): a solution with one tiny web app and one console app, made
// by hand under this test project's bin folder (no template, nothing to download), and what this computer really has
// installed, found independently of Chatur's own discovery so the two can be compared.
import { execFileSync } from 'child_process';
import { existsSync, mkdirSync, readdirSync, writeFileSync } from 'fs';
import { createServer } from 'net';
import { homedir } from 'os';
import { join } from 'path';
import { scratchDir } from './cleanup';

export interface BrowserFixture {
  root: string;
  solution: string;
  /** The address the web app listens on, as its launch settings name it. */
  address: string;
}

/** A port nothing is listening on right now. */
export function freePort(): Promise<number> {
  return new Promise((resolve, reject) => {
    const vServer = createServer();
    vServer.once('error', reject);
    vServer.listen(0, '127.0.0.1', () => {
      const vPort = (vServer.address() as { port: number }).port;
      vServer.close(() => resolve(vPort));
    });
  });
}

/** Makes the solution: BrowserWeb (Microsoft.NET.Sdk.Web, one line of Program.cs) and BrowserConsole. */
export async function makeBrowserFixture(aStamp: number | string): Promise<BrowserFixture> {
  const vRoot = scratchDir(`run-browser-${aStamp}`);
  const vPort = await freePort();
  const vAddress = `http://localhost:${vPort}`;
  // Chatur's own Directory.Build.props and nuget.config sit above this folder; the fixture projects must not inherit them.
  writeFileSync(join(vRoot, 'Directory.Build.props'), '<Project />\n');
  writeFileSync(join(vRoot, 'Directory.Build.targets'), '<Project />\n');
  writeFileSync(join(vRoot, 'nuget.config'), '<?xml version="1.0" encoding="utf-8"?>\n<configuration><packageSources><clear /></packageSources></configuration>\n');
  mkdirSync(join(vRoot, 'BrowserWeb', 'Properties'), { recursive: true });
  mkdirSync(join(vRoot, 'BrowserConsole'), { recursive: true });
  writeFileSync(join(vRoot, 'BrowserWeb', 'BrowserWeb.csproj'),
    '<Project Sdk="Microsoft.NET.Sdk.Web"><PropertyGroup><TargetFramework>net10.0</TargetFramework><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup></Project>\n');
  writeFileSync(join(vRoot, 'BrowserWeb', 'Program.cs'),
    'var app = WebApplication.CreateBuilder(args).Build();\napp.MapGet("/", () => "browser choice fixture");\napp.Run();\n');
  writeFileSync(join(vRoot, 'BrowserWeb', 'Properties', 'launchSettings.json'),
    JSON.stringify({ profiles: { http: { commandName: 'Project', launchBrowser: true, applicationUrl: vAddress } } }, null, 2));
  writeFileSync(join(vRoot, 'BrowserConsole', 'BrowserConsole.csproj'),
    '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup></Project>\n');
  writeFileSync(join(vRoot, 'BrowserConsole', 'Program.cs'), 'Console.WriteLine("console fixture");\n');
  const vSolution = join(vRoot, 'BrowserApps.sln');
  writeFileSync(vSolution, [
    'Microsoft Visual Studio Solution File, Format Version 12.00',
    'Project("{9A19103F-16F7-4668-BE54-9A1E7A4F7556}") = "BrowserWeb", "BrowserWeb\\BrowserWeb.csproj", "{11111111-1111-1111-1111-111111111111}"',
    'EndProject',
    'Project("{9A19103F-16F7-4668-BE54-9A1E7A4F7556}") = "BrowserConsole", "BrowserConsole\\BrowserConsole.csproj", "{22222222-2222-2222-2222-222222222222}"',
    'EndProject',
    '',
  ].join('\n'));
  return { root: vRoot, solution: vSolution, address: vAddress };
}

/**
 * The names of the browsers this Mac has, found without Chatur's code: each .app in /Applications and ~/Applications whose
 * Info.plist lists http and https among its URL schemes and HTML among its document types, read with the system's own plutil.
 */
export function macBrowserNames(): string[] {
  const vNames = new Set<string>();
  for (const vFolder of ['/Applications', join(homedir(), 'Applications')]) {
    if (!existsSync(vFolder)) continue;
    for (const vEntry of readdirSync(vFolder)) {
      if (!vEntry.endsWith('.app')) continue;
      const vPlist = join(vFolder, vEntry, 'Contents', 'Info.plist');
      if (!existsSync(vPlist)) continue;
      try {
        const vJson = JSON.parse(execFileSync('/usr/bin/plutil', ['-convert', 'json', '-o', '-', '--', vPlist], { encoding: 'utf8' })) as Record<string, unknown>;
        const vTypes = (vJson.CFBundleURLTypes ?? []) as { CFBundleURLSchemes?: string[] }[];
        const vSchemes = vTypes.flatMap((t) => (t.CFBundleURLSchemes ?? []).map((x) => x.toLowerCase()));
        const vDocs = (vJson.CFBundleDocumentTypes ?? []) as { LSItemContentTypes?: string[]; CFBundleTypeExtensions?: string[] }[];
        const vHtml = vDocs.some((d) => (d.LSItemContentTypes ?? []).includes('public.html') || (d.CFBundleTypeExtensions ?? []).map((e) => e.toLowerCase()).includes('html'));
        // The rule macOS uses to offer a default browser: http and https addresses, and HTML documents.
        const vWeb = vSchemes.includes('http') && vSchemes.includes('https') && vHtml;
        if (vWeb) vNames.add(String(vJson.CFBundleDisplayName || vJson.CFBundleName || vEntry.replace(/\.app$/, '')));
      } catch {
        /* an unreadable plist is not a browser */
      }
    }
  }
  return [...vNames].sort();
}

/**
 * The names the Start menu internet keys give on this Windows computer, found with the system's reg.exe, for tonight's
 * Windows run. HKLM (both views) and HKCU, as Chatur reads them.
 */
export function windowsBrowserNames(): string[] {
  const vNames = new Set<string>();
  for (const vRoot of ['HKLM\\SOFTWARE\\Clients\\StartMenuInternet', 'HKLM\\SOFTWARE\\WOW6432Node\\Clients\\StartMenuInternet', 'HKCU\\SOFTWARE\\Clients\\StartMenuInternet']) {
    let vOut = '';
    try {
      vOut = execFileSync('reg.exe', ['query', vRoot], { encoding: 'utf8' });
    } catch {
      continue;
    }
    for (const vKey of vOut.split(/\r?\n/).map((l) => l.trim()).filter((l) => l.toUpperCase().startsWith('HKEY_') && l.split('\\').length > 5)) {
      try {
        const vName = /\(Default\)\s+REG_SZ\s+(.+)/.exec(execFileSync('reg.exe', ['query', vKey, '/ve'], { encoding: 'utf8' }));
        if (vName) vNames.add(vName[1].trim());
      } catch {
        /* a key with no name */
      }
    }
  }
  return [...vNames].sort();
}
