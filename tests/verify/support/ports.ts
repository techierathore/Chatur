// A free TCP port for a test's own listener, chosen at run time so a spec never collides with a check or a harness already on
// a fixed port (the installed-owner test used 9243 and failed whenever a check was on it). The OS hands out the port when
// asked to bind port 0; it is released at once and returned, so the caller binds it straight away.
import { createServer } from 'net';

/** A port nobody is listening on (127.0.0.1), none of `aAvoid`. */
export async function freePort(aAvoid: number[] = []): Promise<number> {
  for (let vTry = 0; vTry < 20; vTry++) {
    const vPort = await new Promise<number>((resolve, reject) => {
      const vServer = createServer();
      vServer.once('error', reject);
      vServer.listen(0, '127.0.0.1', () => {
        const vAddress = vServer.address();
        vServer.close(() => (vAddress && typeof vAddress === 'object' ? resolve(vAddress.port) : reject(new Error('no port'))));
      });
    });
    if (!aAvoid.includes(vPort)) return vPort;
  }
  throw new Error('no free port found');
}
