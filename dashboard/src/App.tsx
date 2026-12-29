import { lazy, Suspense, useEffect, useState, type ComponentType } from 'react';
import { createBrowserRouter, Navigate, Route, RouterProvider, Routes, useNavigate } from 'react-router-dom';
import Hints from './components/Hints.tsx';
import Layout from './components/Layout.tsx';
import RequireRole from './components/RequireRole.tsx';
import SignInAgain from './components/SignInAgain.tsx';
import { Loading } from './components/States.tsx';
import UnsavedGuard from './components/UnsavedGuard.tsx';
import { FeedbackProvider } from './context/FeedbackContext.tsx';
import { SessionProvider, useSession } from './context/SessionContext.tsx';
import { ThemeProvider } from './context/ThemeContext.tsx';
import type { Role } from './api/types.ts';
import Login from './views/Login.tsx';

/** A page whose code is read when it is first needed, or before that by `load`. */
interface View { Show: ComponentType; load: () => Promise<void> }

function page(read: () => Promise<{ default: ComponentType }>): View {
  let ready: ComponentType | null = null;
  const load = () => read().then((m) => { ready = m.default; return m; });
  const Later = lazy(load);
  // A page that is there already is drawn at once, without the sign for loading.
  const Show = () => { const [Page] = useState<ComponentType>(() => ready ?? Later); return <Page />; };
  return { Show, load: () => load().then(() => undefined) };
}

const PAGES: readonly (readonly [string, View, Role])[] = [
  ['/home', page(() => import('./views/Home.tsx')), 'viewer'],
  ['/runs', page(() => import('./views/Runs.tsx')), 'viewer'],
  ['/runs/new', page(() => import('./views/NewRun.tsx')), 'tenantAdministrator'],
  ['/runs/:id/trials/:trialId', page(() => import('./views/TrialPage.tsx')), 'viewer'],
  ['/runs/:id/:tab?', page(() => import('./views/run/RunPage.tsx')), 'viewer'],
  ['/compare/:id/case', page(() => import('./views/compare/ComparedCase.tsx')), 'viewer'],
  ['/compare/:id?', page(() => import('./views/Compare.tsx')), 'viewer'],
  ['/baselines', page(() => import('./views/Baselines.tsx')), 'viewer'],
  ['/subjects', page(() => import('./views/Subjects.tsx')), 'viewer'],
  ['/judges', page(() => import('./views/Judges.tsx')), 'viewer'],
  ['/secrets', page(() => import('./views/Secrets.tsx')), 'tenantAdministrator'],
  ['/profiles', page(() => import('./views/Profiles.tsx')), 'viewer'],
  ['/profiles/:id', page(() => import('./views/ProfileEditor.tsx')), 'viewer'],
  ['/tests', page(() => import('./views/Tests.tsx')), 'viewer'],
  ['/tests/new', page(() => import('./views/tests/editor/NewTest.tsx')), 'tenantAdministrator'],
  ['/tests/:suiteId/:testId', page(() => import('./views/tests/TestPage.tsx')), 'viewer'],
  ['/tests/:suiteId/:testId/cases/new', page(() => import('./views/tests/editor/CaseEditor.tsx')), 'tenantAdministrator'],
  ['/tests/:suiteId/:testId/cases/:key/edit', page(() => import('./views/tests/editor/CaseEditor.tsx')), 'tenantAdministrator'],
  ['/tests/:suiteId/:testId/edit', page(() => import('./views/tests/editor/EditTest.tsx')), 'tenantAdministrator'],
  ['/suites/:id?', page(() => import('./views/Suites.tsx')), 'viewer'],
  ['/packs/:id?', page(() => import('./views/Packs.tsx')), 'viewer'],
  ['/packs/:id/edit', page(() => import('./views/packs/editor/PackEditor.tsx')), 'tenantAdministrator'],
  ['/packs/:id/tasks/new', page(() => import('./views/packs/editor/TaskEditor.tsx')), 'tenantAdministrator'],
  ['/packs/:id/tasks/:taskId', page(() => import('./views/packs/TaskPage.tsx')), 'viewer'],
  ['/packs/:id/tasks/:taskId/edit', page(() => import('./views/packs/editor/TaskEditor.tsx')), 'tenantAdministrator'],
  ['/runners', page(() => import('./views/Runners.tsx')), 'viewer'],
  ['/analytics/leaderboard', page(() => import('./views/analytics/Leaderboard.tsx')), 'viewer'],
  ['/analytics/quality', page(() => import('./views/analytics/Quality.tsx')), 'viewer'],
  ['/analytics/tests', page(() => import('./views/analytics/TestQuality.tsx')), 'viewer'],
  ['/analytics/performance', page(() => import('./views/analytics/Latency.tsx')), 'viewer'],
  ['/analytics/usage', page(() => import('./views/analytics/Usage.tsx')), 'viewer'],
  ['/analytics/errors', page(() => import('./views/analytics/Errors.tsx')), 'viewer'],
  ['/telemetry/:kind?', page(() => import('./views/Telemetry.tsx')), 'viewer'],
  ['/request-history', page(() => import('./views/RequestHistory.tsx')), 'tenantAdministrator'],
  ['/api-explorer', page(() => import('./views/ApiExplorer.tsx')), 'viewer'],
  ['/mcp-explorer', page(() => import('./views/McpExplorer.tsx')), 'viewer'],
  ['/jobs', page(() => import('./views/Jobs.tsx')), 'viewer'],
  ['/settings', page(() => import('./views/Settings.tsx')), 'viewer'],
  ['/server', page(() => import('./views/Server.tsx')), 'viewer'],
  ['/tenants', page(() => import('./views/Tenants.tsx')), 'systemAdministrator'],
  ['/users', page(() => import('./views/Users.tsx')), 'tenantAdministrator'],
  ['/credentials', page(() => import('./views/Credentials.tsx')), 'tenantAdministrator'],
  ['/audit', page(() => import('./views/Audit.tsx')), 'tenantAdministrator'],
];
/** After this pause the code of the other pages is read, so that a slow connection does not hold up a click. */
const QUIET_MS = 1500;

async function loadAhead(stopped: () => boolean): Promise<void> {
  for (const [, view] of PAGES) {
    if (stopped() || !navigator.onLine) return;
    try { await view.load(); } catch { return; }
  }
}

const NotFound = page(() => import('./views/NotFound.tsx'));

function Pages() {
  const { identity, restoring, restoreError, expired, person } = useSession();
  const navigate = useNavigate();
  // The pages of the person before are taken away first. Only then does the address change, so nothing is read for it.
  const [shown, setShown] = useState(person);
  useEffect(() => {
    if (shown === person) return;
    void navigate('/home', { replace: true });
    setShown(person);
  }, [shown, person, navigate]);
  const signedIn = identity !== null && !restoreError;
  useEffect(() => {
    if (!signedIn) return undefined;
    let stop = false;
    const timer = setTimeout(() => void loadAhead(() => stop), QUIET_MS);
    return () => { stop = true; clearTimeout(timer); };
  }, [signedIn]);
  if (restoring || shown !== person) return <main className="login"><Loading /></main>;
  if (!identity || restoreError) return <Login />;
  return (
    <>
      <UnsavedGuard />
      {expired && <SignInAgain />}
      <Routes>
        <Route element={<Layout />}>
          <Route path="/" element={<Navigate to="/home" replace />} />
          <Route path="/login" element={<Navigate to="/home" replace />} />
          {/* With a boundary of its own, a page that is not there yet shows at once that it loads. The page before would stay otherwise, as if the click did nothing. */}
          {PAGES.map(([path, { Show }, role]) => <Route key={path} path={path} element={<RequireRole role={role}><Suspense key={path} fallback={<Loading />}><Show /></Suspense></RequireRole>} />)}
          <Route path="*" element={<Suspense key="*" fallback={<Loading />}><NotFound.Show /></Suspense>} />
        </Route>
      </Routes>
    </>
  );
}

// A data router, because only that can hold a change of page until input is saved or given up.
const router = createBrowserRouter([{ path: '*', element: <Pages /> }]);

/** The login page keeps the address, so a shared link opens the right page after signing in. */
export default function App() {
  return (
    <ThemeProvider>
      <FeedbackProvider>
        <SessionProvider>
          <RouterProvider router={router} />
          <Hints />
        </SessionProvider>
      </FeedbackProvider>
    </ThemeProvider>
  );
}
