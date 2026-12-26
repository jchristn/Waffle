import { lazy, Suspense, useEffect, useState, type ComponentType, type LazyExoticComponent } from 'react';
import { createBrowserRouter, Navigate, Route, RouterProvider, Routes, useNavigate } from 'react-router-dom';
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

type View = LazyExoticComponent<ComponentType>;
const page = (load: () => Promise<{ default: ComponentType }>): View => lazy(load);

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
  ['/suites/:id?', page(() => import('./views/Suites.tsx')), 'viewer'],
  ['/packs/:id?', page(() => import('./views/Packs.tsx')), 'viewer'],
  ['/runners', page(() => import('./views/Runners.tsx')), 'viewer'],
  ['/analytics/quality', page(() => import('./views/analytics/Quality.tsx')), 'viewer'],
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
          {PAGES.map(([path, View, role]) => <Route key={path} path={path} element={<RequireRole role={role}><Suspense fallback={<Loading />}><View /></Suspense></RequireRole>} />)}
          <Route path="*" element={<Suspense fallback={<Loading />}><NotFound /></Suspense>} />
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
        </SessionProvider>
      </FeedbackProvider>
    </ThemeProvider>
  );
}
