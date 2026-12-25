export interface FieldProblem {
  field: string;
  code: string;
  message: string;
  parameters: Record<string, string | number>;
}

/** Every failed call becomes one of these. `status` is 0 when the server could not be reached. */
export class ApiError extends Error {
  readonly status: number;
  readonly code: string;
  readonly parameters: Record<string, string | number>;
  readonly fields: readonly FieldProblem[];
  readonly requestId: string | null;

  constructor(status: number, code: string, message: string, parameters: Record<string, string | number> = {}, fields: readonly FieldProblem[] = [], requestId: string | null = null) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.code = code;
    this.parameters = parameters;
    this.fields = fields;
    this.requestId = requestId;
  }
}

function record(value: unknown): Record<string, unknown> {
  return value !== null && typeof value === 'object' && !Array.isArray(value) ? (value as Record<string, unknown>) : {};
}

function text(value: unknown): string {
  return typeof value === 'string' ? value : '';
}

function params(value: unknown): Record<string, string | number> {
  return Object.fromEntries(
    Object.entries(record(value)).filter((e): e is [string, string | number] => typeof e[1] === 'string' || typeof e[1] === 'number'),
  );
}

function fallbackCode(status: number): string {
  if (status === 401) return 'notAuthenticated';
  if (status === 403) return 'accessDenied';
  if (status === 404) return 'notFound';
  if (status === 409) return 'conflict';
  if (status === 429) return 'tooManyAttempts';
  return status >= 500 ? 'internalError' : 'validationFailed';
}

/** Read the server's error shape. Anything unexpected still gives a usable error. */
export function errorFrom(status: number, body: unknown, requestId: string | null): ApiError {
  const b = record(body);
  const list = Array.isArray(b.fields) ? b.fields : [];
  const fields = list.map((f): FieldProblem => {
    const x = record(f);
    return { field: text(x.field), code: text(x.code), message: text(x.message), parameters: params(x.parameters) };
  });
  return new ApiError(status, text(b.code) || fallbackCode(status), text(b.message), params(b.parameters), fields, text(b.requestId) || requestId);
}

export function toApiError(error: unknown): ApiError {
  if (error instanceof ApiError) return error;
  return new ApiError(0, 'unexpected', error instanceof Error ? error.message : String(error));
}

export function isAbort(error: unknown): boolean {
  return error instanceof DOMException && error.name === 'AbortError';
}
