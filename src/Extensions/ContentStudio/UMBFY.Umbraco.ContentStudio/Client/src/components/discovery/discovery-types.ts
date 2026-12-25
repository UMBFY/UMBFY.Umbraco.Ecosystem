export type BiDiscoveryNotifyKind = "message" | "validation" | "forbidden" | "conflict" | "failed";

export interface BiDiscoveryNotifyDetail {
  kind: BiDiscoveryNotifyKind;
  text?: string;
}
