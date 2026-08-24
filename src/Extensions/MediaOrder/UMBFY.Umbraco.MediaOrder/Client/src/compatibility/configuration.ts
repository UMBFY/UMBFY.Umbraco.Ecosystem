import type { MediaOrderConfiguration } from "../sorting/media-sort.model.js";
import {
  DEFAULT_SORT_DIRECTION,
  DEFAULT_SORT_FIELD,
  DEFAULT_SORT_OPTIONS,
} from "../sorting/media-sort.defaults.js";

export function createMediaOrderConfiguration(): MediaOrderConfiguration {
  return {
    defaultSortField: DEFAULT_SORT_FIELD,
    defaultSortDirection: DEFAULT_SORT_DIRECTION,
    rememberUserChoice: true,
    sortOptions: DEFAULT_SORT_OPTIONS.map((option) => ({ ...option })),
  };
}

export async function loadMediaOrderConfiguration(): Promise<MediaOrderConfiguration> {
  return createMediaOrderConfiguration();
}
