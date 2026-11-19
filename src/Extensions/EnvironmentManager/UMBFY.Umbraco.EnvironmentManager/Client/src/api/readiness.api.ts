import { API_ROOT, requestJson, type GetConfig } from "./request.js";

export type ReadinessStatus = "Skipped" | "Pass" | "Warn" | "Fail";

export type ReadinessCheckDto = {
  id: string;
  category: string;
  title: string;
  status: ReadinessStatus;
  detail: string;
  fixHint?: string | null;
  /** In-app path that resolves the finding, e.g. `view/settings`. */
  fixPath?: string | null;
  docsPath?: string | null;
  isBlocking: boolean;
};

export type ReadinessReportDto = {
  isReady: boolean;
  headline: string;
  worstStatus: ReadinessStatus;
  passCount: number;
  warnCount: number;
  failCount: number;
  generatedUtc: string;
  checks: ReadinessCheckDto[];
};

export function fetchReadiness(
  getConfig: GetConfig,
  signal?: AbortSignal,
): Promise<ReadinessReportDto> {
  return requestJson<ReadinessReportDto>(getConfig, `${API_ROOT}/setup/readiness`, undefined, signal);
}

/** Groups checks for display while keeping server order inside each group. */
export function groupByCategory(report: ReadinessReportDto | undefined): Array<{
  category: string;
  checks: ReadinessCheckDto[];
}> {
  const groups = new Map<string, ReadinessCheckDto[]>();
  for (const check of report?.checks ?? []) {
    const existing = groups.get(check.category);
    if (existing) {
      existing.push(check);
    } else {
      groups.set(check.category, [check]);
    }
  }

  return [...groups.entries()].map(([category, checks]) => ({ category, checks }));
}

/** Blocking failures first, then failures, warnings, passes — the order to act in. */
export function byActionPriority(a: ReadinessCheckDto, b: ReadinessCheckDto): number {
  const weight = (check: ReadinessCheckDto): number => {
    if (check.status === "Fail") {
      return check.isBlocking ? 0 : 1;
    }

    return check.status === "Warn" ? 2 : check.status === "Pass" ? 3 : 4;
  };

  return weight(a) - weight(b);
}

export const READINESS_DOCS_ROOT = "https://docs.umbfy.com/environment-manager/";
