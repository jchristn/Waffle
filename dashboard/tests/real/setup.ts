import { spawn, type ChildProcess } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { preview } from 'vite';

const root = path.resolve(import.meta.dirname, '../../..');
const exe = process.platform === 'win32' ? '.exe' : '';
const programs = {
  tests: path.join(root, `src/Test.Automated/bin/Debug/net10.0/Test.Automated${exe}`),
  server: path.join(root, 'src/Waffle.Server/bin/Debug/net10.0/Waffle.Server.dll'),
  cli: path.join(root, `src/Waffle.Cli/bin/Debug/net10.0/Waffle.Cli${exe}`),
};

/** Start a program and wait for the first match in its output. */
async function start(started: ChildProcess[], file: string, args: string[], cwd: string, env: Record<string, string>, pattern: RegExp): Promise<RegExpExecArray> {
  const child = spawn(file, args, { cwd, env: { ...process.env, ...env }, stdio: ['pipe', 'pipe', 'pipe'] });
  started.push(child);
  let output = '';
  return new Promise((resolve, reject) => {
    const fail = (why: string) => reject(new Error(`${path.basename(file)} ${why}\n${output}`));
    const timer = setTimeout(() => fail('did not start in 60 seconds.'), 60000);
    const read = (chunk: Buffer) => {
      output = (output + chunk.toString()).slice(-20000);
      const match = pattern.exec(output);
      if (match) { clearTimeout(timer); resolve(match); }
    };
    child.stdout.on('data', read);
    child.stderr.on('data', read);
    child.on('error', (e) => { clearTimeout(timer); fail(e.message); });
    child.on('exit', (code) => { clearTimeout(timer); fail(`ended with the code ${code}.`); });
  });
}

/** End the processes that this run started, and only those. */
async function stop(started: ChildProcess[]): Promise<void> {
  for (const child of started.reverse()) {
    if (child.exitCode !== null || child.signalCode !== null) continue;
    const ended = new Promise((done) => child.once('exit', done));
    child.stdin?.end();
    child.kill();
    const timer = setTimeout(() => child.kill('SIGKILL'), 10000);
    await ended;
    clearTimeout(timer);
  }
}

export default async function setup(): Promise<() => Promise<void>> {
  for (const file of [...Object.values(programs), path.join(root, 'dashboard/dist/index.html')]) {
    if (!fs.existsSync(file)) throw new Error(`${file} is missing. Run \`dotnet build src/Waffle.sln\` and \`npm run build\` first.`);
  }
  // Everything is in this folder, also the configuration of the runner, so nothing of the user is read or changed.
  const work = fs.mkdtempSync(path.join(os.tmpdir(), 'waffle-real-'));
  const started: ChildProcess[] = [];
  let closeWeb = async (): Promise<void> => undefined;
  const teardown = async () => {
    await closeWeb();
    await stop(started);
    fs.rmSync(work, { recursive: true, force: true });
  };
  try {
    const model = await start(started, programs.tests, ['--example-model', work], work, {}, /(http:\/\/\S+) (\S+)\r?\n/);
    // The server does not start with a settings file that was named and is missing.
    fs.writeFileSync(path.join(work, 'waffle.json'), '{}');
    const server = await start(started, 'dotnet', [programs.server], work, {
      WAFFLE_REST_PORT: '0', WAFFLE_LOGGING_CONSOLE: 'false', WAFFLE_DATABASE_TYPE: 'sqlite', WAFFLE_DATABASE_FILENAME: path.join(work, 'waffle.db'),
      WAFFLE_CONTENT_DIRECTORY: path.join(work, 'content'), WAFFLE_SETTINGS: path.join(work, 'waffle.json'),
    }, /http:\/\/[\w.:]+/);
    process.env.WAFFLE_API_URL = server[0];
    const web = await preview({ root: path.join(root, 'dashboard'), logLevel: 'error', preview: { port: 20000 + (process.pid % 20000), strictPort: false } });
    closeWeb = () => new Promise((done) => { web.httpServer.close(() => done()); if ('closeAllConnections' in web.httpServer) web.httpServer.closeAllConnections(); });
    // The tests read these in their own process.
    Object.assign(process.env, { WAFFLE_REAL_URL: web.resolvedUrls!.local[0]!.replace(/\/$/, ''), WAFFLE_REAL_MODEL: model[1], WAFFLE_REAL_KEY: model[2], WAFFLE_REAL_CLI: programs.cli, WAFFLE_REAL_CONFIG: path.join(work, 'config') });
    return teardown;
  } catch (e) {
    await teardown();
    throw e;
  }
}
