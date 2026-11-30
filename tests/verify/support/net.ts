// A web address on this machine that is guaranteed to refuse a connection at once, the same way on macOS and
// Windows. 127.0.0.2 is not used: only 127.0.0.1 is on the loopback of a Mac, so a connection to 127.0.0.2 hangs
// there instead of being refused. A port is taken from the system (bind to port 0), then released, so nothing
// listens on it and 127.0.0.1 answers "refused" immediately.
import { createServer } from 'net';

/** Returns http://127.0.0.1:<port> for a port that nothing listens on. */
export async function closedAddress(): Promise<string> {
  const vPort = await new Promise<number>((resolve, reject) => {
    const vServer = createServer();
    vServer.once('error', reject);
    vServer.listen(0, '127.0.0.1', () => {
      const vAddress = vServer.address();
      const vFound = typeof vAddress === 'object' && vAddress ? vAddress.port : 0;
      vServer.close(() => resolve(vFound));
    });
  });
  return `http://127.0.0.1:${vPort}`;
}
