import type { MediaImportPlanDto, MediaImportPlanFileDto, MediaImportPlanFolderDto } from "../api/media-order-api.js";

export interface ImportTreeNode {
  id: string;
  name: string;
  finalName: string;
  action: string;
  reason?: string | null;
  kind: "folder" | "file";
  mediaTypeName?: string | null;
  sizeBytes?: number;
  children: ImportTreeNode[];
  fileCount: number;
  existingCopies?: number;
}

/** Nests the plan's flat folder and file lists into a tree for the preview. */
export function buildImportTree(plan: MediaImportPlanDto): ImportTreeNode[] {
  const folders = new Map<string, ImportTreeNode>();
  const roots: ImportTreeNode[] = [];

  const folderNode = (folder: MediaImportPlanFolderDto): ImportTreeNode => ({
    id: folder.clientItemId,
    name: folder.name,
    finalName: folder.finalName,
    action: folder.action,
    reason: folder.reason,
    kind: "folder",
    children: [],
    fileCount: 0,
  });

  for (const folder of [...plan.folders].sort((a, b) => a.depth - b.depth)) {
    const node = folderNode(folder);
    folders.set(folder.clientItemId, node);
    const parent = folder.parentClientItemId ? folders.get(folder.parentClientItemId) : undefined;
    (parent ? parent.children : roots).push(node);
  }

  const fileNode = (file: MediaImportPlanFileDto): ImportTreeNode => ({
    id: file.clientItemId,
    name: file.path.split("/").pop() ?? file.name,
    finalName: file.finalName,
    action: file.action,
    reason: file.reason,
    kind: "file",
    mediaTypeName: file.mediaTypeName,
    sizeBytes: file.sizeBytes,
    existingCopies: file.existingCopies ?? 0,
    children: [],
    fileCount: 0,
  });

  for (const file of plan.files) {
    const parent = file.parentClientItemId ? folders.get(file.parentClientItemId) : undefined;
    (parent ? parent.children : roots).push(fileNode(file));
  }

  const count = (node: ImportTreeNode): number => {
    if (node.kind === "file") return 1;
    node.fileCount = node.children.reduce((sum, child) => sum + count(child), 0);
    return node.fileCount;
  };
  roots.forEach(count);

  const sort = (nodes: ImportTreeNode[]) => {
    nodes.sort((a, b) =>
      a.kind === b.kind ? a.name.localeCompare(b.name, undefined, { numeric: true }) : a.kind === "folder" ? -1 : 1,
    );
    nodes.forEach((n) => sort(n.children));
  };
  sort(roots);
  return roots;
}

export const ACTION_LABELS: Record<string, { label: string; color: "default" | "positive" | "warning" | "danger" }> = {
  create: { label: "New", color: "positive" },
  reuse: { label: "Merge", color: "default" },
  rename: { label: "Renamed", color: "warning" },
  keepBoth: { label: "Keep both", color: "warning" },
  skip: { label: "Skipped", color: "default" },
  reject: { label: "Not allowed", color: "danger" },
};
