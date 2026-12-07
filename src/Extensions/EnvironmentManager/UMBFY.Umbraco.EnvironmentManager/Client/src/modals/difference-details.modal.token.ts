import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { ComparisonDifferenceDto } from "../api/comparisons.api.js";
import type {
  DependencyCycleDto,
  DependencyEdgeDto,
  MissingDependencyDto,
} from "../api/dependencies.api.js";
import type { ImpactFindingDto } from "../api/impact.api.js";

export type DifferenceDetailsModalData = {
  difference: ComparisonDifferenceDto;
  finding?: ImpactFindingDto;
  missing: MissingDependencyDto[];
  ambiguous: DependencyEdgeDto[];
  cycles: DependencyCycleDto[];
};

export type DifferenceDetailsModalValue = { closed: boolean };

export const UMBFY_EM_DIFFERENCE_DETAILS_MODAL_ALIAS = "UMBFY.EnvironmentManager.Modal.DifferenceDetails";

/**
 * Field-level detail for one difference.
 *
 * This lived in a pane pinned beside the list, which meant the list was squeezed into half the
 * width and the other half sat empty until something was picked — which is most of the time. The
 * backoffice already has a place for "tell me more about this row": a sidebar.
 */
export const UMBFY_EM_DIFFERENCE_DETAILS_MODAL = new UmbModalToken<
  DifferenceDetailsModalData,
  DifferenceDetailsModalValue
>(UMBFY_EM_DIFFERENCE_DETAILS_MODAL_ALIAS, {
  modal: {
    type: "sidebar",
    size: "large",
  },
});
