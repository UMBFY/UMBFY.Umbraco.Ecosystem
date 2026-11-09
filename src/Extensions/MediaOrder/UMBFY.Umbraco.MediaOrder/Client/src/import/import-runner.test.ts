import { describe, expect, it, vi } from "vitest";
import type { MediaImportPlanDto, MediaImportPlanRequestDto } from "../api/media-order-api.js";
import { buildSelection } from "./folder-selection.js";
import { buildImportTree } from "./import-tree.js";
import { ImportRunner, type ImportRunnerDeps } from "./import-runner.js";

function file(name: string, size = 10) {
  return new File([new Uint8Array(size)], name);
}

function setup(paths: string[]) {
  const selection = buildSelection(paths.map((p) => ({ relativePath: p, file: file(p.split("/").pop()!) })));
  const plan: MediaImportPlanDto = {
    operationKey: "op",
    folders: [],
    files: selection.files.map((f) => ({
      clientItemId: f.clientItemId,
      path: f.relativePath,
      name: f.relativePath,
      finalName: f.relativePath,
      action: f.relativePath.endsWith(".exe") ? "reject" : "create",
      sizeBytes: f.file.size,
    })),
    summary: { foldersToCreate: 0, foldersReused: 0, foldersSkipped: 0, filesToUpload: 0, filesRenamed: 0, filesSkipped: 0, filesRejected: 0, bytesToUpload: 0 },
    warnings: [],
  };
  const request: MediaImportPlanRequestDto = {
    operationKey: "op",
    includeRoot: true,
    folderConflict: "merge",
    fileConflict: "rename",
    files: selection.files.map((f) => ({ clientItemId: f.clientItemId, relativePath: f.relativePath, sizeBytes: f.file.size })),
  };
  return { selection, plan, request };
}

function deps(plan: MediaImportPlanDto, overrides: Partial<ImportRunnerDeps> = {}): ImportRunnerDeps {
  return {
    start: vi.fn(async () => plan),
    createFolders: vi.fn(async () => []),
    upload: vi.fn(async (f: File) => `tmp-${f.name}`),
    importFile: vi.fn(async (_op: string, id: string) => ({ clientItemId: id, status: "Created", mediaKey: `m-${id}` })),
    complete: vi.fn(async (_op: string, failures: unknown[]) => ({
      operationKey: "op",
      status: failures.length ? "CompletedWithErrors" : "Completed",
      startedUtc: "",
      totalFiles: 0,
      totalFolders: 0,
      totalBytes: 0,
      created: 0,
      reused: 0,
      skipped: 0,
      failed: failures.length,
      pending: 0,
      cancelRequested: false,
      items: [],
    })),
    cancel: vi.fn(async () => ({}) as never),
    ...overrides,
  };
}

describe("ImportRunner", () => {
  it("uploads only planned files and completes", async () => {
    const { selection, plan, request } = setup(["S/a.jpg", "S/b.jpg", "S/run.exe"]);
    const d = deps(plan);
    const phases: string[] = [];
    const result = await new ImportRunner(d, 2, (p) => phases.push(p.phase)).run(request, selection.files);

    expect(d.upload).toHaveBeenCalledTimes(2);
    expect(result.phase).toBe("completed");
    expect(result.createdKeys).toHaveLength(2);
    expect(phases).toEqual(expect.arrayContaining(["validating", "creatingFolders", "uploading", "finalizing", "completed"]));
  });

  it("never runs more uploads at once than the concurrency limit", async () => {
    const { selection, plan, request } = setup(Array.from({ length: 9 }, (_, i) => `S/${i}.jpg`));
    let active = 0;
    let peak = 0;
    const d = deps(plan, {
      upload: vi.fn(async (f: File) => {
        active++;
        peak = Math.max(peak, active);
        await new Promise((r) => setTimeout(r, 5));
        active--;
        return `tmp-${f.name}`;
      }),
    });
    await new ImportRunner(d, 3, () => undefined).run(request, selection.files);
    expect(peak).toBeLessThanOrEqual(3);
    expect(d.importFile).toHaveBeenCalledTimes(9);
  });

  it("reports failures and retries only those under the same operation", async () => {
    const { selection, plan, request } = setup(["S/a.jpg", "S/b.jpg"]);
    let failB = true;
    const d = deps(plan, {
      upload: vi.fn(async (f: File) => {
        if (f.name === "b.jpg" && failB) throw Object.assign(new Error("net"), { status: 0 });
        return `tmp-${f.name}`;
      }),
    });
    const runner = new ImportRunner(d, 2, () => undefined);
    const first = await runner.run(request, selection.files);
    expect(first.phase).toBe("completedWithErrors");
    expect(first.failures.map((f) => f.path)).toEqual(["S/b.jpg"]);

    failB = false;
    const second = await runner.retry(selection.files);
    expect(second.phase).toBe("completed");
    expect(d.importFile).toHaveBeenCalledTimes(2); // a once; b only after its upload succeeds on retry
    expect(vi.mocked(d.upload).mock.calls.filter((c) => c[0].name === "a.jpg")).toHaveLength(1);
    expect(vi.mocked(d.importFile).mock.calls.every((c) => c[0] === "op")).toBe(true);
  });

  it("cancels: stops new uploads and tells the server", async () => {
    const { selection, plan, request } = setup(Array.from({ length: 6 }, (_, i) => `S/${i}.jpg`));
    const ref: { runner?: ImportRunner } = {};
    const d = deps(plan, {
      upload: vi.fn(async (f: File, signal: AbortSignal) => {
        if (f.name === "0.jpg") void ref.runner?.cancel();
        await new Promise((r) => setTimeout(r, 2));
        if (signal.aborted) throw Object.assign(new Error("aborted"), { name: "AbortError" });
        return `tmp-${f.name}`;
      }),
    });
    ref.runner = new ImportRunner(d, 1, () => undefined);
    const result = await ref.runner.run(request, selection.files);

    expect(result.phase).toBe("cancelled");
    expect(d.cancel).toHaveBeenCalledWith("op");
    expect(vi.mocked(d.upload).mock.calls.length).toBeLessThan(6);
  });

  it("surfaces a server refusal at start", async () => {
    const { selection, plan, request } = setup(["S/a.jpg"]);
    const d = deps(plan, {
      start: vi.fn(async () => {
        throw Object.assign(new Error("x"), { status: 403, userMessage: "You don't have access to that folder." });
      }),
    });
    const progress: string[] = [];
    const result = await new ImportRunner(d, 2, (p) => p.message && progress.push(p.message)).run(request, selection.files);
    expect(result.phase).toBe("failed");
    expect(progress).toContain("You don't have access to that folder.");
  });
});

describe("selection and preview tree", () => {
  it("keeps relative paths and detects hierarchy", () => {
    const selection = buildSelection([
      { relativePath: "Shoot/b.jpg", file: file("b.jpg", 5) },
      { relativePath: "Shoot/Day 1/a.jpg", file: file("a.jpg", 7) },
    ]);
    expect(selection.hasHierarchy).toBe(true);
    expect(selection.rootNames).toEqual(["Shoot"]);
    expect(selection.totalBytes).toBe(12);
    expect(new Set(selection.files.map((f) => f.clientItemId)).size).toBe(2);
  });

  it("nests plan folders and files with counts", () => {
    const tree = buildImportTree({
      operationKey: "op",
      folders: [
        { clientItemId: "d1", path: "Shoot", name: "Shoot", finalName: "Shoot", action: "create", depth: 0 },
        { clientItemId: "d2", path: "Shoot/Day 1", parentClientItemId: "d1", name: "Day 1", finalName: "Day 1", action: "reuse", depth: 1 },
      ],
      files: [
        { clientItemId: "f1", path: "Shoot/Day 1/a.jpg", parentClientItemId: "d2", name: "a", finalName: "a", action: "create", sizeBytes: 1 },
        { clientItemId: "f2", path: "Shoot/b.jpg", parentClientItemId: "d1", name: "b", finalName: "b (1)", action: "rename", sizeBytes: 1 },
      ],
      summary: { foldersToCreate: 1, foldersReused: 1, foldersSkipped: 0, filesToUpload: 2, filesRenamed: 1, filesSkipped: 0, filesRejected: 0, bytesToUpload: 2 },
      warnings: [],
    });
    expect(tree).toHaveLength(1);
    expect(tree[0].fileCount).toBe(2);
    expect(tree[0].children[0].name).toBe("Day 1");
    expect(tree[0].children[1].finalName).toBe("b (1)");
  });
});
