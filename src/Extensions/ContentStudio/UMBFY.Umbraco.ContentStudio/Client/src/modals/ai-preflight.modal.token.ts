import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import { CONTENT_STUDIO_AI_PREFLIGHT_MODAL_ALIAS } from "../constants.js";

export type AiPreflightModalData = {
  documentName: string;
  culture: string;
  propertyLabels: string[];
  connectionHost: string;
  connectionName: string;
  modelId: string;
  /** The models that take over, in order, when a limit is reached. */
  continuesWith: string[];
  dataCategories: string[];
  estimatedUsage: number;
  requiresConfirmation: boolean;
  businessProfileName?: string;
  generationObjective?: string;
};

export type AiPreflightModalValue = {
  confirmed: boolean;
};

export const CONTENT_STUDIO_AI_PREFLIGHT_MODAL = new UmbModalToken<AiPreflightModalData, AiPreflightModalValue>(
  CONTENT_STUDIO_AI_PREFLIGHT_MODAL_ALIAS,
  {
    modal: {
      type: "dialog",
      size: "small",
    },
  },
);
