// Starts the mock API and the Vite development server that proxies to it. Development only.
import { spawn } from 'node:child_process';

const port = process.env.WAFFLE_MOCK_PORT ?? '18840';
const env = { ...process.env, WAFFLE_MOCK_PORT: port, WAFFLE_API_URL: `http://127.0.0.1:${port}` };
const children = [
  spawn(process.execPath, ['mock/server.ts'], { env, stdio: 'inherit' }),
  spawn('npx', ['vite', '--port', '8841'], { env, stdio: 'inherit' }),
];
const stop = () => children.forEach((c) => c.kill());
process.on('SIGINT', stop);
process.on('SIGTERM', stop);
children.forEach((c) => c.on('exit', stop));
