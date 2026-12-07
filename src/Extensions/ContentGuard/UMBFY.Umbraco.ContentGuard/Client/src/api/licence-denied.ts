/**
 * A paid Content Guard capability refused by the server.
 *
 * The server answers 403 with the capability, the edition it decided against and
 * where to manage the subscription, so the UI can offer an upgrade instead of
 * reporting "unable to load" — a licensing boundary is not a failure.
 */
export interface ContentGuardLicenceDenied {
  readonly capability?: string;
  readonly edition?: string;
  readonly manageSubscriptionUrl?: string | null;
  readonly title?: string;
  readonly detail?: string;
}

export type ContentGuardRequestError = Error & {
  status?: number;
  /** Set when the server refused on licensing grounds rather than failing. */
  licence?: ContentGuardLicenceDenied;
};

/** True when this error is a licensing refusal, not a fault. */
export function isLicenceDenied(error: unknown): error is ContentGuardRequestError {
  return (
    error instanceof Error &&
    (error as ContentGuardRequestError).status === 403 &&
    (error as ContentGuardRequestError).licence !== undefined
  );
}

/**
 * Attaches the licence payload to the error when the server refused on licensing
 * grounds. Tolerates a body that is absent or not JSON: the error is still thrown,
 * just without the extra detail.
 */
export async function attachLicenceDenial(
  error: ContentGuardRequestError,
  response: Response,
): Promise<ContentGuardRequestError> {
  if (response.status !== 403) {
    return error;
  }

  try {
    const body = (await response.clone().json()) as (ContentGuardLicenceDenied & { unauthorized?: boolean }) | null;
    if (body && (body.capability !== undefined || body.unauthorized === true)) {
      error.licence = {
        capability: body.capability,
        edition: body.edition,
        manageSubscriptionUrl: body.manageSubscriptionUrl ?? null,
        title: body.title,
        detail: body.detail,
      };
    }
  } catch {
    // Not a licence payload; leave the error as a plain 403.
  }

  return error;
}
