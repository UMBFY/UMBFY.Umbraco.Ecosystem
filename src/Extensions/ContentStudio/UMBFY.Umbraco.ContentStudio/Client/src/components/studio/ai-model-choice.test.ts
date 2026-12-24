import { describe, expect, it } from "vitest";
import type { AiChoices, AiJobModel } from "../../api/content-studio-ai-models.api.js";
import { changeOrder, continuesWith, defaultModel, groupByConnection, modelsFor, namesWithHost } from "./ai-model-choice.js";

const model = (connectionId: string, modelId: string, more: Partial<AiJobModel> = {}): AiJobModel => ({
  connectionId,
  modelId,
  connectionName: connectionId.toUpperCase(),
  host: `${connectionId}.test`,
  picture: false,
  shared: true,
  ...more,
});
const a = model("one", "a");
const b = model("one", "b");
const c = model("two", "c");
const mine = model("own", "d", { shared: false });
const picture = model("one", "p", { picture: true });
const pick = ({ connectionId, modelId }: AiJobModel) => ({ connectionId, modelId });

const choices: AiChoices = {
  options: [a, b, c, mine, picture],
  tasks: { page: [pick(b), pick(c)], improve: [], translate: [], picture: [] },
  defaults: { page: pick(b), improve: pick(a), translate: null, picture: pick(picture) },
  revision: 1,
};

describe("AI model choice", () => {
  it("keeps text and picture models apart", () => {
    expect(modelsFor(choices, "page")).toEqual([a, b, c, mine]);
    expect(modelsFor(choices, "picture")).toEqual([picture]);
    expect(modelsFor(undefined, "page")).toEqual([]);
  });

  it("starts with the default of the work", () => {
    expect(defaultModel(choices, "page")).toBe(b);
    expect(defaultModel(choices, "translate")).toBeUndefined();
  });

  it("tells which models continue, without the chosen one and without what cannot be used", () => {
    const models = modelsFor(choices, "page");
    expect(continuesWith(models, choices.tasks.page, b)).toEqual([c]);
    expect(continuesWith(models, choices.tasks.page, a)).toEqual([b, c]);
    expect(continuesWith(models, [pick(b), { connectionId: "gone", modelId: "x" }, pick(mine)], b)).toEqual([]);
    expect(namesWithHost([c])).toBe("TWO · c (two.test)");
  });

  it("groups the models by connection", () => {
    expect(groupByConnection([a, c, b]).map((g) => [g.name, g.models.length])).toEqual([
      ["ONE", 2],
      ["TWO", 1],
    ]);
  });

  it("writes the automatic model down before one that continues", () => {
    expect(changeOrder([], a, 1, c)).toEqual([pick(a), pick(c)]);
    expect(changeOrder([], a, 0, c)).toEqual([pick(c)]);
  });

  it("never lists a model twice and can go back to automatic", () => {
    expect(changeOrder([pick(a), pick(c)], a, 0, c)).toEqual([pick(c)]);
    expect(changeOrder([pick(a), pick(b), pick(c)], a, 1)).toEqual([pick(a), pick(c)]);
    expect(changeOrder([pick(a), pick(c)], a, 0)).toEqual([]);
  });
});
