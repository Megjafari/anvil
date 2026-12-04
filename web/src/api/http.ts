export type ValidationErrors = Readonly<Record<string, readonly string[]>>;

interface ProblemDetails {
  readonly title?: string;
  readonly detail?: string;
  readonly errors?: Record<string, string[]>;
}

export class ApiError extends Error {
  readonly status: number;
  readonly validationErrors: ValidationErrors;

  constructor(status: number, message: string, validationErrors: ValidationErrors = {}) {
    super(message);
    this.name = "ApiError";
    this.status = status;
    this.validationErrors = validationErrors;
  }

  get isNotFound(): boolean {
    return this.status === 404;
  }

  static async fromResponse(response: Response): Promise<ApiError> {
    const fallback = `The request failed with status ${String(response.status)}.`;
    const body = await readBody(response);

    if (typeof body === "string") {
      return new ApiError(response.status, body || fallback);
    }

    return new ApiError(
      response.status,
      body?.detail ?? body?.title ?? fallback,
      camelCaseKeys(body?.errors ?? {}),
    );
  }
}

export async function requestJson<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await send(path, init);
  return (await response.json()) as T;
}

export async function requestWithoutContent(path: string, init?: RequestInit): Promise<void> {
  await send(path, init);
}

export function postJson(body?: unknown): RequestInit {
  return body === undefined
    ? { method: "POST" }
    : { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) };
}

async function send(path: string, init?: RequestInit): Promise<Response> {
  const headers = new Headers(init?.headers);
  headers.set("Accept", "application/json");
  const response = await fetch(path, { ...init, headers });
  if (!response.ok) {
    throw await ApiError.fromResponse(response);
  }

  return response;
}

async function readBody(response: Response): Promise<ProblemDetails | string | null> {
  const text = await response.text();
  if (!text) {
    return null;
  }

  try {
    return JSON.parse(text) as ProblemDetails | string;
  } catch {
    return text;
  }
}

function camelCaseKeys(errors: Record<string, string[]>): ValidationErrors {
  return Object.fromEntries(
    Object.entries(errors).map(([field, messages]) => [field.charAt(0).toLowerCase() + field.slice(1), messages]),
  );
}
