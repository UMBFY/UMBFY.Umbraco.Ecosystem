/** Schema version for all Starter Kit property editor values. */
export const SCHEMA_VERSION = "umbfy.starterkit.property-editor-value/1" as const;

export type StyleValueMode = "inherit" | "preset" | "custom";

export interface TokenStyleValue {
  schemaVersion: typeof SCHEMA_VERSION | string;
  mode: StyleValueMode;
  tokenId?: string;
  customValue?: string;
}

export interface SpacingBox {
  top?: string;
  right?: string;
  bottom?: string;
  left?: string;
  linked?: boolean;
}

export interface SpacingStyleValue {
  schemaVersion: typeof SCHEMA_VERSION | string;
  mode: StyleValueMode;
  preset?: string;
  customBox?: SpacingBox;
}

export interface TypographyStyleValue {
  schemaVersion: typeof SCHEMA_VERSION | string;
  mode: StyleValueMode;
  roleId?: string;
  alignment?: string;
  textTransform?: string;
  /** SK-08.12: HTML element (semantics), independent of the look. */
  element?: string;
  weight?: string;
  lineHeight?: string;
  letterSpacing?: string;
  family?: string;
  colorTokenId?: string;
  responsive?: { tablet?: string; mobile?: string };
}

export interface LayoutStyleValue {
  schemaVersion: typeof SCHEMA_VERSION | string;
  mode: StyleValueMode;
  containerWidth?: string;
  contentAlignment?: string;
  textAlignment?: string;
  gridColumns?: number;
  gridGapTokenId?: string;
  flexDirection?: string;
  mediaPosition?: string;
  contentOrder?: string;
}

export type BackgroundKind = "inherit" | "transparent" | "semantic" | "custom" | "media" | "scheme" | "gradient";

export interface BackgroundGradient {
  type?: "linear" | "radial";
  from?: string;
  to?: string;
  angle?: number;
}

export interface BackgroundStyleValue {
  schemaVersion: typeof SCHEMA_VERSION | string;
  mode: StyleValueMode;
  kind?: BackgroundKind | string;
  colorTokenId?: string;
  customColor?: string;
  mediaKey?: string;
  fit?: string;
  focalPoint?: string;
  overlayTokenId?: string;
  overlayOpacity?: number;
  /** SK-08.12: colour scheme (background + text colours), the gradient, the image position and a phone image. */
  schemeId?: string;
  gradient?: BackgroundGradient;
  position?: string;
  mobileMediaKey?: string;
}

export interface ResponsiveStyleValue {
  schemaVersion: typeof SCHEMA_VERSION | string;
  base?: Record<string, string>;
  responsive?: Record<string, Record<string, string>>;
}

export interface SectionAppearanceStyleValue {
  schemaVersion: typeof SCHEMA_VERSION | string;
  mode: StyleValueMode;
  background?: TokenStyleValue;
  textColor?: TokenStyleValue;
  layout?: LayoutStyleValue;
  spacing?: SpacingStyleValue;
  alignment?: string;
  borderTokenId?: string;
  radiusPreset?: string;
  shadowPreset?: string;
  responsive?: ResponsiveStyleValue;
  sectionId?: string;
  classPreset?: string;
}

export interface ButtonStyleValue {
  schemaVersion: typeof SCHEMA_VERSION | string;
  mode: StyleValueMode;
  variant?: string;
  colorTokenId?: string;
  size?: string;
  radiusPreset?: string;
  iconPosition?: string;
  iconId?: string;
  fullWidthMobile?: boolean;
}

/** THEME-R05: Content Style Picker — stores a stable Content Style id (or inherit). */
export interface ContentStyleValue {
  schemaVersion: typeof SCHEMA_VERSION | string;
  mode: StyleValueMode;
  /** `umbfy-content-default`, `umbfy-cN`, or a legacy slug id. */
  styleId?: string;
}

/** THEME-R07: Section Style Picker — stores a stable Section Style id (or inherit). */
export interface SectionStyleValue {
  schemaVersion: typeof SCHEMA_VERSION | string;
  mode: StyleValueMode;
  /** `umbfy-section-default` or `umbfy-sN`. */
  styleId?: string;
}

export interface ThemeSelectorValue {
  schemaVersion: typeof SCHEMA_VERSION | string;
  mode: StyleValueMode;
  themeId?: string;
}

export interface TrackingSettingsValue {
  schemaVersion: typeof SCHEMA_VERSION | string;
  enabled: boolean;
  eventPresetId?: string;
  eventName?: string;
  eventParameters?: Record<string, string>;
  consentCategory?: string;
  trackingPlacement?: string;
  interactionId?: string;
}

export type StarterKitPropertyValue =
  | TokenStyleValue
  | SpacingStyleValue
  | TypographyStyleValue
  | LayoutStyleValue
  | BackgroundStyleValue
  | ResponsiveStyleValue
  | SectionAppearanceStyleValue
  | ButtonStyleValue
  | ContentStyleValue
  | SectionStyleValue
  | ThemeSelectorValue
  | TrackingSettingsValue;
