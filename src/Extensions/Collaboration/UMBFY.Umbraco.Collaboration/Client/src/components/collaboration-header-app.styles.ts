/** Header App trigger only — must not style nested Team Pulse action buttons. */
export const COLLABORATION_HEADER_TRIGGER_CLASS = "header-trigger";

/**
 * Regression helper: Header App button CSS must target the trigger class,
 * never every nested `uui-button` (Team Pulse "Review latest" / Dismiss).
 */
export function headerAppButtonStylesTargetTriggerOnly(cssText: string): boolean {
  const hasScopedTrigger =
    cssText.includes(`.${COLLABORATION_HEADER_TRIGGER_CLASS}`) &&
    cssText.includes("--uui-button-background-color");
  const hasGlobalButtonOverride =
    /(?:^|})\s*uui-button\s*\{[^}]*--uui-button-background-color/s.test(cssText);
  return hasScopedTrigger && !hasGlobalButtonOverride;
}
