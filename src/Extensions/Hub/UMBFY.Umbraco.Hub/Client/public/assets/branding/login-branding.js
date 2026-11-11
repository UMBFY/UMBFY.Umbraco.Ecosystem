// UMBFY backoffice branding for the Umbraco login screen. Registered (public, login page only) by the Hub only when
// UMBFY:Hub:Branding:Enabled is true. Uses only Umbraco's supported --umb-login-* custom properties, which inherit
// into the login layout's shadow DOM, so it keeps working across Umbraco upgrades. A site's own values win.
const STYLE = {
  "--umb-login-curves-display": "none",
  "--umb-login-image-border-radius": "16px",
  "--umb-login-background": "#ffffff",
  "--umb-login-primary-color": "#0b2d5b",
  "--umb-login-text-color": "#0f172a",
  "--umb-login-button-border-radius": "8px",
  "--umb-login-header-font-size": "2.25rem",
  "--umb-login-header-font-size-large": "2.75rem",
};

export const onInit = () => {
  const root = document.documentElement;
  const current = getComputedStyle(root);
  for (const [name, value] of Object.entries(STYLE)) {
    if (!current.getPropertyValue(name).trim()) root.style.setProperty(name, value);
  }
};
