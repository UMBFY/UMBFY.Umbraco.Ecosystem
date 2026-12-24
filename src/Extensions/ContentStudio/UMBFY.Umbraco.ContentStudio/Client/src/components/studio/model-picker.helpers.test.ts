import { describe, expect, it } from "vitest";
import type { AiModelOption } from "../../api/content-studio-ai-connections.api.js";
import {
  formatModelPrice,
  modelIsLimited,
  modelMatchesPrice,
  modelSuits,
  onlySuitableModel,
  searchModels,
} from "./model-picker.helpers.js";

const model = (modelId: string, more: Partial<AiModelOption> = {}): AiModelOption => ({
  modelId,
  displayName: modelId,
  capabilityTags: [],
  billing: "Unknown",
  ...more,
});

describe("model picker", () => {
  it("offers a model for the work it can do", () => {
    expect(modelSuits(model("a", { capabilityTags: ["structured"] }), "text")).toBe(true);
    expect(modelSuits(model("a"), "text")).toBe(true);
    expect(modelSuits(model("a", { capabilityTags: ["image"] }), "text")).toBe(false);
    expect(modelSuits(model("a", { capabilityTags: ["other"] }), "text")).toBe(false);
    expect(modelSuits(model("a", { capabilityTags: ["text", "image"] }), "image")).toBe(true);
    expect(modelSuits(model("a"), "image")).toBe(false);
  });

  it("warns only when the service says that structured answers are missing", () => {
    expect(modelIsLimited(model("a", { capabilityTags: ["text"] }), "text")).toBe(true);
    expect(modelIsLimited(model("a", { capabilityTags: ["text", "structured"] }), "text")).toBe(false);
    expect(modelIsLimited(model("a"), "text")).toBe(false);
    expect(modelIsLimited(model("a", { capabilityTags: ["image"] }), "image")).toBe(false);
  });

  it("counts a model on the own server as free, and an unknown price as neither", () => {
    expect(modelMatchesPrice(model("a", { billing: "Free" }), "free")).toBe(true);
    expect(modelMatchesPrice(model("a", { billing: "OwnServer" }), "free")).toBe(true);
    expect(modelMatchesPrice(model("a"), "free")).toBe(false);
    expect(modelMatchesPrice(model("a"), "paid")).toBe(false);
    expect(modelMatchesPrice(model("a"), "all")).toBe(true);
  });

  it("finds every word in the name or the id, and sorts numbers as numbers", () => {
    const models = [model("writer-10"), model("writer-2"), model("painter", { displayName: "Big Painter" })];
    expect(searchModels(models, "").map((m) => m.modelId)).toEqual(["painter", "writer-2", "writer-10"]);
    expect(searchModels(models, "", ["writer-10"])[0].modelId).toBe("writer-10");
    expect(searchModels(models, "BIG paint").map((m) => m.modelId)).toEqual(["painter"]);
    expect(searchModels(models, "big writer")).toEqual([]);
  });

  it("chooses by itself only when there is one suitable model", () => {
    expect(onlySuitableModel([model("p", { capabilityTags: ["image"] }), model("t")])).toBe("t");
    expect(onlySuitableModel([model("a"), model("b")])).toBe("");
    expect(onlySuitableModel([])).toBe("");
  });

  it("keeps the digits of a small price", () => {
    expect(formatModelPrice(0.075, "USD", "en-US")).toBe("$0.075");
    expect(formatModelPrice(3, "USD", "en-US")).toBe("$3.00");
    expect(formatModelPrice(3, "?", "en-US")).toBe("3 ?");
  });
});
