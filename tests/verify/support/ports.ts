// A free TCP port for a test's own listener, chosen at run time so a spec never collides with a check or a harness already on
// a fixed port (the installed-owner test used 9243 and failed whenever a check was on it).
//
// On Windows under WSL with mirrored networking, Windows holds WSL's own ephemeral range (/proc/sys/net/ipv4/ip_local_port_range,
// 44620-48715 on the owner's laptop): a port WSL hands out for `listen(0)` comes from that range, and the Windows app can never
// bind it, so its DevTools port stayed shut and every installed-app test waited out its relay (Windows run, 30 Nov 2026). The port
// is therefore picked from a range below that one, and on a Windows host it is proven free on the Windows side (which sees WSL's listeners too) before it is returned.
import { createServer } from 'net';
import { existsSync, readFileSync } from 'fs';
import { execFileSync } from 'child_process';

const ON_WSL = existsSync('/mnt/c/Windows') && process.platform === 'linux';

/** Whether this side can listen on the port (127.0.0.1). */
function freeHere(aPort: number): Promise<boolean> {
  return new Promise((resolve) => {
    const vServer = createServer();
    vServer.once('error', () => resolve(false));
    vServer.listen(aPort, '127.0.0.1', () => vServer.close(() => resolve(true)));
  });
}

/** Whether Windows can listen on the port (WSL only; elsewhere there is no other side). */
function freeOnWindows(aPort: number): boolean {
  if (!ON_WSL) return true;
  try {
    const vOut = execFileSync('powershell.exe', ['-NoProfile', '-Command',
      `try { $l = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, ${aPort}); $l.Start(); $l.Stop(); 'free' } catch { 'taken' }`],
    { encoding: 'utf8', timeout: 30_000 });
    return vOut.trim() === 'free';
  } catch {
    return false;
  }
}

/** The lowest port of this side's ephemeral range: picks stay below it. */
function ephemeralStart(): number {
  try {
    return Number(readFileSync('/proc/sys/net/ipv4/ip_local_port_range', 'utf8').trim().split(/\s+/)[0]) || 32768;
  } catch {
    return 32768;
  }
}

/** A port nobody is listening on (127.0.0.1), on this side and, under WSL, on Windows too; none of `aAvoid`. */
export async function freePort(aAvoid: number[] = []): Promise<number> {
  const vTop = Math.min(ephemeralStart(), 40000) - 1;
  const vBottom = 20000;
  for (let vTry = 0; vTry < 40; vTry++) {
    const vPort = vBottom + Math.floor(Math.random() * (vTop - vBottom));
    if (aAvoid.includes(vPort)) continue;
    // Under WSL the test is made on Windows only: Windows sees WSL's listeners too (mirrored), and a bind made here would
    // keep the port held on Windows for a while after it closes, the very fault this avoids.
    if (ON_WSL ? !freeOnWindows(vPort) : !(await freeHere(vPort))) continue;
    return vPort;
  }
  throw new Error('no free port found');
}
