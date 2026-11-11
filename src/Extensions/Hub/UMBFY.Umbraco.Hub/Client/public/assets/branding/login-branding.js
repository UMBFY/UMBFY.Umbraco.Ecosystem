// UMBFY backoffice branding for the Umbraco login screen. Registered (public, login page only) by the Hub only when
// UMBFY:Hub:Branding:Enabled is true. Uses Umbraco's documented --umb-login-* custom properties, which inherit into the
// login layout's shadow DOM.
const STYLE = {
  "--umb-login-curves-display": "none",
  "--umb-login-image-border-radius": "20px",
};

export const onInit = () => {
  const root = document.documentElement;
  for (const [name, value] of Object.entries(STYLE)) {
    if (!root.style.getPropertyValue(name)) root.style.setProperty(name, value);
  }
};
