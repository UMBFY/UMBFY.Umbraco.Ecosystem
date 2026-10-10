import {
  starterKitFetch,
  serverErrorMessage,
  starterKitFetchRaw,
  type StarterKitAuthConfigProvider,
} from "./starter-kit.api.js";

export interface StarterSiteSummary {
  id: string;
  name: string;
  tagline: string;
  description: string;
  category: string;
  defaultThemeId: string;
  defaultSiteName: string;
  pageCount: number;
  pages: string[];
  features: string[];
}

export interface StarterSiteTheme {
  id: string;
  name: string;
  description: string;
  primary: string;
  accent: string;
  surface: string;
  surfaceAlt: string;
  inverse: string;
  text: string;
}

export interface StarterSiteCatalog {
  kits: StarterSiteSummary[];
  themes: StarterSiteTheme[];
  canCreate: boolean;
}

export interface StarterSiteImportResponse {
  success: boolean;
  homeKey?: string | null;
  pagesCreated: number;
  mediaCreated: number;
  warnings: string[];
  error?: string | null;
}

export interface FormSubmission {
  key: string;
  createdUtc: string;
  formName: string;
  name: string;
  email: string;
  phone?: string | null;
  company?: string | null;
  subject?: string | null;
  message: string;
  consent: boolean;
  deliveryStatus: string;
}

export interface FormSubmissionList {
  total: number;
  items: FormSubmission[];
}

export const fetchStarterSites = (getConfig: StarterKitAuthConfigProvider, signal?: AbortSignal) =>
  starterKitFetch<StarterSiteCatalog>(getConfig, "starter-sites", { signal });

/** Themed wireframe preview as a data: URL (rendered in an <img>, so SVG scripts can never run). */
export async function fetchStarterSitePreview(
  getConfig: StarterKitAuthConfigProvider,
  kitId: string,
  themeId: string,
  signal?: AbortSignal,
): Promise<string> {
  const response = await starterKitFetchRaw(
    getConfig,
    `starter-sites/${encodeURIComponent(kitId)}/preview?themeId=${encodeURIComponent(themeId)}`,
    { signal },
  );
  return "data:image/svg+xml;charset=utf-8," + encodeURIComponent(await response.text());
}

export async function createStarterSite(
  getConfig: StarterKitAuthConfigProvider,
  request: { kitId: string; themeId: string; siteName: string; hostname?: string },
): Promise<StarterSiteImportResponse> {
  try {
    return await starterKitFetch<StarterSiteImportResponse>(getConfig, "starter-sites", {
      method: "POST",
      body: JSON.stringify(request),
    });
  } catch (error) {
    const status = (error as { status?: number }).status;
    return {
      success: false,
      pagesCreated: 0,
      mediaCreated: 0,
      warnings: [],
      error:
        status === 403
          ? "Only administrators can create websites."
          : (serverErrorMessage(error) ??
            (status === 400
              ? "The website could not be created. Check the site name and host name and try again."
              : "Something went wrong while creating the website. Please try again.")),
    };
  }
}

export const fetchSubmissions = (getConfig: StarterKitAuthConfigProvider, skip: number, take: number, signal?: AbortSignal) =>
  starterKitFetch<FormSubmissionList>(getConfig, `starter-sites/submissions?skip=${skip}&take=${take}`, { signal });

export const deleteSubmission = (getConfig: StarterKitAuthConfigProvider, key: string) =>
  starterKitFetchRaw(getConfig, `starter-sites/submissions/${encodeURIComponent(key)}`, { method: "DELETE" });

export async function downloadSubmissionsCsv(getConfig: StarterKitAuthConfigProvider): Promise<void> {
  const response = await starterKitFetchRaw(getConfig, "starter-sites/submissions/export");
  const url = URL.createObjectURL(await response.blob());
  const a = document.createElement("a");
  a.href = url;
  a.download = "form-submissions.csv";
  a.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
