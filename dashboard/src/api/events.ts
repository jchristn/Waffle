import type { Role } from './types.ts';

export interface ServerEvent {
  type: string;
  sequence: number;
  timestampUtc: string;
  tenantId: string | null;
  runId: string | null;
  data: Record<string, unknown>;
}

export interface RunProgress {
  phase: string;
  totalTrials: number;
  completedTrials: number;
  activeTrials: number;
  errors: number;
  inputTokens: number;
  outputTokens: number;
  requests: number;
  retries: number;
  estimatedCostUsd: number | null;
  /** Requests of the performance step. An older server does not send them. */
  measurements?: number;
  totalMeasurements?: number;
  /** Trials of task packs. An older server does not send them. */
  packTrials?: number;
  completedPackTrials?: number;
  passedPackTrials?: number;
  elapsedMs: number;
  message: string | null;
}

export type LinkState = 'connecting' | 'live' | 'offline';

export interface EventHandlers {
  /** Events in order, at most four times a second. */
  onEvents: (events: ServerEvent[]) => void;
  /** Events were lost. Everything on screen has to be read again. */
  onResync: () => void;
  onState: (state: LinkState) => void;
  /** The session is no longer valid. */
  onRejected: () => void;
}

interface Frame { type: string; sequence?: number; instanceId?: string; heartbeatSeconds?: number; role?: Role; code?: string }

const FLUSH_MS = 250;
const FIRST_RETRY_MS = 1000;
const MAX_RETRY_MS = 30000;

/** The live link. After a dropped connection it asks for what it missed, starting at the last sequence number it saw. */
export class EventStream {
  private socket: WebSocket | null = null;
  private stopped = false;
  private retryMs = FIRST_RETRY_MS;
  private instanceId: string | null = null;
  private sequence = 0;
  private pending: ServerEvent[] = [];
  private flushTimer: ReturnType<typeof setTimeout> | undefined;
  private retryTimer: ReturnType<typeof setTimeout> | undefined;
  private silence: ReturnType<typeof setTimeout> | undefined;
  private heartbeatMs = 15000;
  private readonly url: string;
  private readonly token: string;
  private readonly handlers: EventHandlers;

  constructor(url: string, token: string, handlers: EventHandlers) {
    this.url = url;
    this.token = token;
    this.handlers = handlers;
  }

  start(): void {
    if (this.stopped) return;
    this.handlers.onState('connecting');
    const socket = new WebSocket(this.url);
    this.socket = socket;
    // The token travels in the first message. Addresses end up in logs.
    socket.onopen = () => socket.send(JSON.stringify({ type: 'authenticate', token: this.token }));
    socket.onmessage = (e) => { if (typeof e.data === 'string') this.receive(e.data); };
    socket.onclose = (e) => {
      if (this.socket === socket) this.socket = null;
      clearTimeout(this.silence);
      if (this.stopped) return;
      this.handlers.onState('offline');
      if (e.code === 4401) { this.stop(); this.handlers.onRejected(); return; }
      if (e.code === 4403) { this.stop(); return; }
      this.retryTimer = setTimeout(() => this.start(), this.retryMs);
      this.retryMs = Math.min(MAX_RETRY_MS, this.retryMs * 2);
    };
  }

  stop(): void {
    this.stopped = true;
    clearTimeout(this.retryTimer);
    clearTimeout(this.flushTimer);
    clearTimeout(this.silence);
    this.socket?.close(1000);
    this.socket = null;
  }

  private watch(): void {
    clearTimeout(this.silence);
    this.silence = setTimeout(() => this.socket?.close(4000), this.heartbeatMs * 2.5);
  }

  private receive(text: string): void {
    let frame: Frame;
    try { frame = JSON.parse(text) as Frame; } catch { return; }
    if (frame === null || typeof frame !== 'object' || typeof frame.type !== 'string') return;
    this.watch();
    switch (frame.type) {
      case 'welcome': {
        this.retryMs = FIRST_RETRY_MS;
        this.heartbeatMs = Math.max(1, frame.heartbeatSeconds ?? 15) * 1000;
        this.watch();
        const returning = this.instanceId !== null;
        this.socket?.send(JSON.stringify({ type: 'subscribe', runIds: [], types: [], ...(returning ? { afterSequence: this.sequence, instanceId: this.instanceId } : {}) }));
        this.instanceId = frame.instanceId ?? null;
        if (!returning) this.sequence = frame.sequence ?? 0;
        this.handlers.onState('live');
        return;
      }
      case 'resync':
        this.sequence = frame.sequence ?? this.sequence;
        this.pending = [];
        this.handlers.onResync();
        return;
      case 'subscribed': case 'heartbeat': case 'pong': case 'error':
        return;
      default: {
        const event = frame as ServerEvent;
        if (typeof event.sequence !== 'number' || event.sequence <= this.sequence) return;
        this.sequence = event.sequence;
        this.pending.push({ ...event, data: event.data ?? {} });
        this.flushTimer ??= setTimeout(() => {
          this.flushTimer = undefined;
          const batch = this.pending;
          this.pending = [];
          if (batch.length > 0) this.handlers.onEvents(batch);
        }, FLUSH_MS);
      }
    }
  }
}

export function eventsUrl(location: { protocol: string; host: string }): string {
  return `${location.protocol === 'https:' ? 'wss' : 'ws'}://${location.host}/api/v1/events`;
}
