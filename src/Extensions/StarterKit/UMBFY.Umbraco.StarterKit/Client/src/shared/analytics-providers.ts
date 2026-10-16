/** Editor metadata for Privacy & Analytics provider cards (labels match AnalyticsProviders.Options). */

export interface AnalyticsProviderInfo {
  /** Stored DropDown.Flexible label. */
  label: string;
  /** Short name on the card. */
  title: string;
  /** One-line help under the title. */
  help: string;
  /** Accent colour for the monogram tile. */
  accent: string;
  /** Whether the tool needs cookie consent before loading. */
  needsConsent: boolean;
  /** Placeholder hint for the Analytics ID field. */
  idHint: string;
}

const PROVIDERS: AnalyticsProviderInfo[] = [
  {
    label: "None",
    title: "None",
    help: "No analytics scripts.",
    accent: "#64748B",
    needsConsent: false,
    idHint: "",
  },
  {
    label: "Google Analytics 4",
    title: "Google Analytics 4",
    help: "Loads after cookie consent.",
    accent: "#E37400",
    needsConsent: true,
    idHint: "G-XXXXXXX",
  },
  {
    label: "Google Tag Manager",
    title: "Google Tag Manager",
    help: "Loads after cookie consent.",
    accent: "#4285F4",
    needsConsent: true,
    idHint: "GTM-XXXXXXX",
  },
  {
    label: "Plausible (cookieless)",
    title: "Plausible",
    help: "Cookieless — loads straight away.",
    accent: "#5850EC",
    needsConsent: false,
    idHint: "your-site.com",
  },
  {
    label: "Matomo",
    title: "Matomo",
    help: "Loads after cookie consent.",
    accent: "#3152A0",
    needsConsent: true,
    idHint: "Site ID number",
  },
];

export function describeAnalyticsProvider(label: string): AnalyticsProviderInfo {
  const found = PROVIDERS.find((p) => p.label === label);
  if (found) return found;
  return {
    label,
    title: label,
    help: "",
    accent: "#64748B",
    needsConsent: false,
    idHint: "",
  };
}

export function analyticsProviderCatalog(items: string[]): AnalyticsProviderInfo[] {
  return items.map(describeAnalyticsProvider);
}
