import type { AiChoices, AiJobModel, AiModelChoice, AiTask } from "../../api/content-studio-ai-models.api.js";

/** One default and three that can continue, as on the server. */
export const MAX_TASK_MODELS = 4;

export const choiceKey = (choice: AiModelChoice) => `${choice.connectionId}|${choice.modelId}`;

const same = (a: AiModelChoice, b: AiModelChoice) => choiceKey(a) === choiceKey(b);

export const modelsFor = (choices: AiChoices | undefined, task: AiTask): AiJobModel[] =>
  choices?.options.filter((model) => model.picture === (task === "picture")) ?? [];

export const defaultModel = (choices: AiChoices | undefined, task: AiTask): AiJobModel | undefined => {
  const chosen = choices?.defaults[task];
  return chosen ? modelsFor(choices, task).find((model) => same(model, chosen)) : undefined;
};

export const modelName = (model: AiJobModel) => [model.connectionName, model.modelId].filter(Boolean).join(" · ");

/** The models that take over, in order, when the chosen one reaches a limit. Only an administrator adds to this list. */
export function continuesWith(models: AiJobModel[], order: AiModelChoice[], chosen?: AiModelChoice): AiJobModel[] {
  return order
    .filter((next) => !chosen || !same(next, chosen))
    .flatMap((next) => models.find((model) => model.shared && same(model, next)) ?? []);
}

/** The services behind the models, so that a person sees where the text can go. */
export const namesWithHost = (models: AiJobModel[]) =>
  models.map((model) => `${modelName(model)} (${model.host})`).join(", ");

export function groupByConnection(models: AiJobModel[]): { id: string; name: string; models: AiJobModel[] }[] {
  const groups = new Map<string, { id: string; name: string; models: AiJobModel[] }>();
  for (const model of models) {
    const group = groups.get(model.connectionId) ?? { id: model.connectionId, name: model.connectionName, models: [] };
    group.models.push(model);
    groups.set(model.connectionId, group);
  }
  return [...groups.values()];
}

/**
 * The order after one change. Position 0 is the default; nothing chosen there means automatic. A model to continue with
 * needs a fixed one before it, so the automatic one is written down first.
 */
export function changeOrder(
  order: AiModelChoice[],
  automatic: AiModelChoice | null | undefined,
  position: number,
  picked?: AiModelChoice,
): AiModelChoice[] {
  if (position === 0 && !picked) return [];
  const next = order.length || position === 0 || !automatic ? [...order] : [automatic];
  if (picked) next[position] = picked;
  else next.splice(position, 1);
  return next
    .map(({ connectionId, modelId }) => ({ connectionId, modelId }))
    .filter((choice, index, all) => index === all.findIndex((other) => same(other, choice)))
    .slice(0, MAX_TASK_MODELS);
}

/** Why nobody can start: there is no connection, or nobody agreed yet that text may go to the service. */
export const noModelTerm = (choices: AiChoices | undefined) =>
  choices?.blocked === "consent" ? "contentStudio_aiNoConsent" : "contentStudio_requestNoConnection";
