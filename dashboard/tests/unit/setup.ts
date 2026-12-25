import { cleanup } from '@testing-library/react';
import { afterEach, beforeAll, beforeEach, vi } from 'vitest';
import { setActiveLocale, startI18n } from '../../src/i18n/index.ts';

// jsdom has no layout, so the parts of the page that measure themselves get fixed answers.
class Observer { observe(): void {} unobserve(): void {} disconnect(): void {} }
vi.stubGlobal('ResizeObserver', Observer);
vi.stubGlobal('matchMedia', (query: string) => ({ matches: false, media: query, addEventListener: () => undefined, removeEventListener: () => undefined }));
Element.prototype.scrollIntoView = () => undefined;

beforeAll(() => startI18n('en'));
beforeEach(async () => { localStorage.clear(); await setActiveLocale('en'); });
afterEach(cleanup);
