import { FormsError, type FormErrorKind, type PageResult, type SiteRoot } from "./inqivo-forms.js";
import type { InqivoAuthConfig } from "./inqivo-status.js";

const PATH = "/umbraco/management/api/v1/umbfy/inqivo/analytics";
export const MAX_ANALYTICS_DAYS = 90;
export interface AnalyticsDay { date: string; count: number }
export interface SubmissionAnalytics { total: number; days: AnalyticsDay[] }
export interface LeadAnalytics { new: number; contacted: number; qualified: number; won: number; lost: number; unknown: number; overdue: number }
export interface WorkflowAnalytics { pending: number; running: number; succeeded: number; deadLettered: number; unknown: number }
export interface AnalyticsSnapshot {
  from: string; before: string; asOf: string;
  submissions: SubmissionAnalytics | null; leads: LeadAnalytics | null; workflows: WorkflowAnalytics | null;
}

const dayMs = 86_400_000;
function dateMs(value: string): number {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) return NaN;
  const ms = Date.parse(value + "T00:00:00Z");
  return Number.isFinite(ms) && new Date(ms).toISOString().slice(0, 10) === value ? ms : NaN;
}
export function shiftUtcDate(value: string, days: number): string {
  const ms = dateMs(value);
  return Number.isFinite(ms) ? new Date(ms + days * dayMs).toISOString().slice(0, 10) : "";
}
export function analyticsRange(from: string, through: string, today: string): { from: string; before: string } | null {
  const days = (dateMs(through) - dateMs(from)) / dayMs + 1;
  return Number.isInteger(days) && days >= 1 && days <= MAX_ANALYTICS_DAYS && from >= "2000-01-01" && through <= today
    ? { from, before: shiftUtcDate(through, 1) } : null;
}
const isCount = (value: unknown): value is number => typeof value === "number" && Number.isSafeInteger(value) && value >= 0;
const object = (value: unknown): value is Record<string, unknown> => value !== null && typeof value === "object" && !Array.isArray(value);
function countFields(value: unknown, keys: string[]): boolean {
  return object(value) && keys.every(key => isCount(value[key]));
}
function parseSnapshot(value: unknown, from: string, before: string): AnalyticsSnapshot {
  if (!object(value) || value.from !== from || value.before !== before || typeof value.asOf !== "string" || !Number.isFinite(dateMs(value.asOf)))
    throw new FormsError("failed");
  const submissions = value.submissions ?? null, leads = value.leads ?? null, workflows = value.workflows ?? null;
  const days = (dateMs(before) - dateMs(from)) / dayMs;
  if (!Number.isInteger(days) || days < 1 || days > MAX_ANALYTICS_DAYS || (!submissions && !leads && !workflows))
    throw new FormsError("failed");
  if (submissions !== null) {
    if (!object(submissions) || !isCount(submissions.total) || !Array.isArray(submissions.days) || submissions.days.length !== days
      || !submissions.days.every((entry, i) => object(entry) && entry.date === shiftUtcDate(from, i) && isCount(entry.count))
      || submissions.days.reduce((sum: number, entry: AnalyticsDay) => sum + entry.count, 0) !== submissions.total)
      throw new FormsError("failed");
  }
  if (leads !== null && !countFields(leads, ["new", "contacted", "qualified", "won", "lost", "unknown", "overdue"])) throw new FormsError("failed");
  if (workflows !== null && !countFields(workflows, ["pending", "running", "succeeded", "deadLettered", "unknown"])) throw new FormsError("failed");
  return { from, before, asOf: value.asOf, submissions: submissions as SubmissionAnalytics | null,
    leads: leads as LeadAnalytics | null, workflows: workflows as WorkflowAnalytics | null };
}
export class InqivoAnalyticsApi {
  constructor(private readonly config: InqivoAuthConfig, private readonly fetchImpl: typeof fetch = fetch) {}
  async #request(path: string, signal: AbortSignal): Promise<unknown> {
    const token = await this.config.token(); signal.throwIfAborted();
    if (!token) throw new FormsError("unauthorized");
    const fetchImpl = this.fetchImpl;
    const response = await fetchImpl(`${(this.config.base ?? "").replace(/\/$/, "")}${PATH}${path}`, {
      method: "GET", credentials: this.config.credentials ?? "include",
      headers: { Accept: "application/json", Authorization: `Bearer ${token}` }, signal, cache: "no-store",
    });
    if (!response.ok) {
      const kind: FormErrorKind = response.status === 401 ? "unauthorized" : response.status === 403 ? "forbidden"
        : response.status === 400 ? "invalid" : "failed";
      throw new FormsError(kind);
    }
    return await response.json() as unknown;
  }
  async sites(page: number, pageSize: number, signal: AbortSignal): Promise<PageResult<SiteRoot>> {
    const data = await this.#request(`/sites?page=${page}&pageSize=${pageSize}`, signal);
    if (!object(data) || !isCount(data.total) || !Array.isArray(data.items) || data.items.length > pageSize
      || !data.items.every(item => object(item) && typeof item.key === "string" && typeof item.name === "string")) throw new FormsError("failed");
    return data as unknown as PageResult<SiteRoot>;
  }
  async read(root: string, from: string, before: string, signal: AbortSignal): Promise<AnalyticsSnapshot> {
    const query = new URLSearchParams({ from, before });
    return parseSnapshot(await this.#request(`/${encodeURIComponent(root)}?${query}`, signal), from, before);
  }
}
