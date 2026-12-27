import { expect, test } from '@playwright/test';
import { go, ROUTES, signIn, unexplained } from './support.ts';

const VIEWS = ['quality', 'speed', 'use', 'weigh', 'side'].map((v) => `/analytics/leaderboard?view=${v}`);

for (const route of [...ROUTES, ...VIEWS]) {
  test(`everything explains itself on ${route}`, async ({ page }) => {
    await signIn(page);
    await go(page, route);
    expect(await unexplained(page), route).toEqual([]);
  });
}
