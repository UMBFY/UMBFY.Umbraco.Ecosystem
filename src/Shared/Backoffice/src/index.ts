export function requireNonEmptyString(value: string | null | undefined, name: string): string {
  if (typeof value !== "string" || value.trim().length === 0) {
    throw new Error(`${name} must be a non-empty string.`);
  }

  return value;
}

export function umbracoAppPluginsPath(packageFolder: string): string {
  const folder = requireNonEmptyString(packageFolder, "packageFolder");
  return `/App_Plugins/${folder}/`;
}
