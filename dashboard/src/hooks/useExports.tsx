import { useCallback, useState, type ReactNode } from 'react';
import { useNavigate } from 'react-router-dom';
import ExportDialog from '../components/ExportDialog.tsx';
import { ApiError } from '../api/errors.ts';
import type { WaffleApi } from '../api/waffle.ts';
import type { ExportFormat, Job, Run } from '../api/types.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { errorText } from '../utils/errorText.ts';
import { saveBlob } from '../utils/save.ts';
import { useText } from '../i18n/useText.ts';

/** Seconds between questions about a job. The last one repeats. */
const PAUSES = [0.4, 0.8, 1.5, 3] as const;
const LONGEST_MS = 10 * 60000;

/** Wait until a job has ended, or until nobody would still be waiting. */
export async function jobEnd(api: Pick<WaffleApi, 'get'>, id: string, pause = (seconds: number) => new Promise<void>((done) => { setTimeout(done, seconds * 1000); })): Promise<Job> {
  const until = Date.now() + LONGEST_MS;
  for (let i = 0; ; i += 1) {
    const job = await api.get('jobs', id);
    if ((job.state !== 'queued' && job.state !== 'running') || Date.now() > until) return job;
    await pause(PAUSES[Math.min(i, PAUSES.length - 1)]!);
  }
}

/** Load the file of a finished export and offer it for download. */
export async function downloadExport(api: Pick<WaffleApi, 'exportContent'>, job: Pick<Job, 'id' | 'fileName'>): Promise<void> {
  saveBlob(await api.exportContent(job.id), job.fileName ?? `${job.id}.bin`);
}

/**
 * Exports of runs: asks for the format, waits for the file and offers it in a message, so nobody has to leave the page.
 * Render `dialog` once.
 */
export function useExports(): { dialog: ReactNode; exportRuns: (runs: readonly Pick<Run, 'id' | 'name'>[], done?: () => void) => void } {
  const { t } = useText();
  const { api } = useSession();
  const { notify, notifyError, dismiss } = useFeedback();
  const navigate = useNavigate();
  const [asked, setAsked] = useState<{ runs: readonly Pick<Run, 'id' | 'name'>[]; done?: () => void } | null>(null);

  const start = async (runs: readonly Pick<Run, 'id' | 'name'>[], format: ExportFormat, done?: () => void) => {
    try {
      const { id } = await api.exportRuns({ runIds: runs.map((r) => r.id), format });
      done?.();
      const started = notify('info', t('export.started'));
      const job = await jobEnd(api, id);
      dismiss(started);
      if (job.state === 'completed') {
        const message = notify('success', t('export.ready', { name: job.fileName ?? '' }), {
          label: t('common.download'), hint: t('hint.toastDownload'), icon: 'download',
          onSelect: () => void downloadExport(api, job).then(() => dismiss(message), notifyError),
        });
      } else if (job.state === 'failed') notifyError(new ApiError(0, job.errorCode ?? '', job.errorMessage ?? errorText(new ApiError(0, 'unexpected', ''))));
      else {
        const message = notify('info', t(job.state === 'cancelled' ? 'export.cancelled' : 'export.slow'), { label: t('nav.jobs'), hint: t('hint.toastJobs'), icon: 'clock', onSelect: () => { dismiss(message); void navigate('/jobs'); } });
      }
    } catch (e) { notifyError(e); }
  };
  const exportRuns = useCallback((runs: readonly Pick<Run, 'id' | 'name'>[], done?: () => void) => setAsked({ runs, done }), []);
  const one = asked?.runs.length === 1 ? asked.runs[0]!.name : undefined;
  const dialog = asked && (
    <ExportDialog
      title={one === undefined ? t('export.titleRuns', { count: asked.runs.length }) : t('run.action.export')} subtitle={one} count={asked.runs.length}
      onClose={() => setAsked(null)} onExport={(format) => { setAsked(null); void start(asked.runs, format, asked.done); }}
    />
  );
  return { dialog, exportRuns };
}
