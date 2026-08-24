/**
 * Manifests are now registered via the entrypoint (exclude + re-register with
 * the same alias) so that single-alias collection lookups work correctly.
 *
 * This file is kept for test imports and re-exports of constants.
 */
import { UMB_COLLECTION_ALIAS_CONDITION } from "@umbraco-cms/backoffice/collection";
import { UMB_MEDIA_COLLECTION_ALIAS } from "@umbraco-cms/backoffice/media";

export const MEDIA_COLLECTION_ALIAS = UMB_MEDIA_COLLECTION_ALIAS;

export const mediaCollectionCondition = {
  alias: UMB_COLLECTION_ALIAS_CONDITION,
  match: MEDIA_COLLECTION_ALIAS,
} as const;

export const manifests: Array<UmbExtensionManifest> = [];
