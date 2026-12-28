import type { AiModelOption } from "../../api/content-studio-ai-connections.api.js";

export type ModelPurpose = "text" | "image";
export type ModelPriceFilter = "all" | "free" | "paid";

/** The setting in which a provider package keeps the model for pictures. */
export const IMAGE_MODEL_FIELD = "imageModel";

const has = (model: AiModelOption, ...tags: string[]) =>
  model.capabilityTags.some((tag) => tags.includes(tag.toLowerCase()));

/** A model without tags is offered for text, because most services do not say what a model can do. */
export function modelSuits(model: AiModelOption, purpose: ModelPurpose): boolean {
  if (purpose === "image") return has(model, "image");
  return model.capabilityTags.length === 0 || has(model, "text", "structured", "json", "json_schema", "structured_output");
}

/** Text only: the service says what the model can do, and structured answers are not among it. */
export function modelIsLimited(model: AiModelOption, purpose: ModelPurpose): boolean {
  return (
    purpose === "text" &&
    model.capabilityTags.length > 0 &&
    !has(model, "structured", "json", "json_schema", "structured_output")
  );
}

export function modelMatchesPrice(model: AiModelOption, filter: ModelPriceFilter): boolean {
  if (filter === "free") return model.billing === "Free" || model.billing === "OwnServer";
  if (filter === "paid") return model.billing === "Paid";
  return true;
}

/** By name, with the current models first, so that it is in view when the list opens. */
export function searchModels(models: AiModelOption[], search: string, current: readonly string[] = []): AiModelOption[] {
  const words = search.toLowerCase().split(/\s+/).filter(Boolean);
  return models
    .filter((model) => {
      const text = `${model.displayName} ${model.modelId}`.toLowerCase();
      return words.every((word) => text.includes(word));
    })
    .sort(
      (a, b) =>
        Number(current.includes(b.modelId)) - Number(current.includes(a.modelId)) ||
        a.displayName.localeCompare(b.displayName, undefined, { numeric: true }),
    );
}

/** The only suitable model, so that nobody has to choose where there is no choice. */
export function onlySuitableModel(models: AiModelOption[]): string {
  const suitable = models.filter((model) => modelSuits(model, "text"));
  return suitable.length === 1 ? suitable[0].modelId : "";
}

/** Small amounts keep their digits: a price of 0.075 must not read as 0.08. */
export function formatModelPrice(amount: number, currency: string, locale?: string): string {
  try {
    return new Intl.NumberFormat(locale, {
      style: "currency",
      currency,
      minimumFractionDigits: 2,
      maximumFractionDigits: 4,
    }).format(amount);
  } catch {
    return `${amount} ${currency}`;
  }
}
