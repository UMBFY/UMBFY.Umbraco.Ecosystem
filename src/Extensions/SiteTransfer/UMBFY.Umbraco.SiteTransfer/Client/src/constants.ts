export const UMBFY_SITE_TRANSFER_SECTION_ALIAS = "UMBFY.SiteTransfer.Section";

/** Package icon served from App_Plugins after Vite publicDir copy. */
export const UMBFY_EM_ICON_SRC = "/App_Plugins/UMBFY.SiteTransfer/assets/site-transfer-icon.png";

/** Display version for Overview header (keep aligned with package Version). */
export const UMBFY_EM_PACKAGE_VERSION = "1.0.0-rc.1";

export const UMBFY_EM_SECTION_PATH = "section/site-transfer";

/** What a user group can be allowed to do. The server checks the same verbs (SiteTransferPermissions). */
export const UMBFY_EM_PERMISSIONS = [
  "ManageEnvironments",
  "ExecutePromotion",
  "ApprovePromotion",
  "VerifyPromotion",
  "RecoverPromotion",
] as const;

/** Section views shown in the primary tab strip (exactly four operational destinations). */
export const UMBFY_EM_PRIMARY_NAV_ALIASES = [
  "UMBFY.SiteTransfer.SectionView.Overview",
  "UMBFY.SiteTransfer.SectionView.Environments",
  "UMBFY.SiteTransfer.SectionView.SyncDeploy",
  "UMBFY.SiteTransfer.SectionView.Activity",
] as const;

/** Legacy pathnames kept for bookmarks; routed but hidden from primary tabs. */
export const UMBFY_EM_LEGACY_REDIRECTS: Record<string, string> = {
  compare: "sync-deploy",
  deployments: "activity",
  verification: "activity",
  recovery: "activity",
  setup: "settings",
  bootstrap: "settings",
  licensing: "settings",
};
