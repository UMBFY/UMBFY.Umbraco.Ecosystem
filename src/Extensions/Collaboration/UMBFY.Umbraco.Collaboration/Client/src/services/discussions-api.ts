import type { PropertyDiscussionView } from "./property-discussion.model.js";

import type { EditorialTask } from "./editorial-task.model.js";

export type ResourceKind = "content" | "media";

export interface DiscussionThread {
  threadKey: string;
  authorName: string;
  body: string;
  resolved: boolean;
  deleted: boolean;
  version: number;
  createdUtc: string;
  updatedUtc: string;
  isAuthor: boolean;
  property?: PropertyDiscussionView | null;
  resourceCulture?: string | null;
  task?: EditorialTask | null;
}

export interface DiscussionReply {
  replyKey: string;
  authorName: string;
  body: string;
  deleted: boolean;
  version: number;
  createdUtc: string;
  updatedUtc: string;
  isAuthor: boolean;
  activityType?: string | null;
}

export interface DiscussionPage<T> {
  items: T[];
  total: number;
}

interface ApiConfiguration {
  base?: string;
  token: () => Promise<string | undefined>;
  credentials?: RequestCredentials;
}

export class DiscussionApiError extends Error {
  constructor(readonly status: number) {
    super("Discussion request failed.");
  }
}

export function resourcePath(kind: ResourceKind, key: string): string {
  return "umbfy/collaboration/discussions/" + kind + "/" + encodeURIComponent(key);
}

export async function requestDiscussion<T>(
  config: ApiConfiguration,
  path: string,
  method: "GET" | "POST" | "PUT" | "DELETE" = "GET",
  body?: unknown,
  signal?: AbortSignal,
): Promise<T> {
  const token = await config.token();
  if (!token) throw new DiscussionApiError(401);
  const headers: Record<string, string> = {
    Accept: "application/json",
    Authorization: "Bearer " + token,
  };
  if (body !== undefined) headers["Content-Type"] = "application/json";
  const base = (config.base ?? "").replace(/\/+$/, "");
  const response = await fetch(base + "/umbraco/management/api/v1/" + path, {
    method,
    headers,
    credentials: config.credentials ?? "include",
    body: body === undefined ? undefined : JSON.stringify(body),
    signal,
    cache: "no-store",
  });
  if (!response.ok) throw new DiscussionApiError(response.status);
  if (response.status === 204) return undefined as T;
  return (await response.json()) as T;
}
