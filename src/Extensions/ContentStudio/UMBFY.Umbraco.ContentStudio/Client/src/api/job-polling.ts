import {
  fetchGenerationJob,
  isTerminalJobState,
  type GenerationJobView,
} from "./content-studio-jobs.api.js";
import type { ContentStudioAuthConfig } from "./content-studio-http.js";

export interface JobPollingOptions {
  /** Initial delay before the first poll (ms). */
  initialDelayMs?: number;
  /** Maximum delay between polls (ms). */
  maxDelayMs?: number;
  /** Hard stop after this many polls (bounded; no fake %). */
  maxAttempts?: number;
  signal?: AbortSignal;
  onUpdate?: (job: GenerationJobView) => void;
}

/**
 * Bounded exponential backoff polling for a generation job. Stops on terminal state, abort, or attempt budget.
 * Never invents a percentage complete.
 */
export async function pollGenerationJobUntilTerminal(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  jobId: string,
  options: JobPollingOptions = {},
  fetchImpl: typeof fetch = fetch,
): Promise<GenerationJobView> {
  const initialDelayMs = options.initialDelayMs ?? 1000;
  const maxDelayMs = options.maxDelayMs ?? 8000;
  const maxAttempts = options.maxAttempts ?? 60;
  let delay = initialDelayMs;
  let last: GenerationJobView | undefined;

  for (let attempt = 0; attempt < maxAttempts; attempt++) {
    if (options.signal?.aborted) {
      throw new DOMException("Aborted", "AbortError");
    }

    last = await fetchGenerationJob(getConfig, jobId, options.signal, fetchImpl);
    options.onUpdate?.(last);
    if (isTerminalJobState(last.state)) {
      return last;
    }

    await sleep(delay, options.signal);
    delay = Math.min(maxDelayMs, Math.round(delay * 1.5));
  }

  if (!last) {
    throw new Error("Job polling produced no result.");
  }
  return last;
}

function sleep(ms: number, signal?: AbortSignal): Promise<void> {
  return new Promise((resolve, reject) => {
    if (signal?.aborted) {
      reject(new DOMException("Aborted", "AbortError"));
      return;
    }
    const timer = setTimeout(() => {
      signal?.removeEventListener("abort", onAbort);
      resolve();
    }, ms);
    const onAbort = () => {
      clearTimeout(timer);
      reject(new DOMException("Aborted", "AbortError"));
    };
    signal?.addEventListener("abort", onAbort, { once: true });
  });
}
