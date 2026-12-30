export function resolveMediaPickerStartLocation(
  explicitStartUnique: string | undefined,
  rememberedUnique: string | undefined,
  hasMediaRootAccess: boolean,
  mediaStartNodeUniques: readonly string[],
) {
  const startUnique = explicitStartUnique ?? (hasMediaRootAccess ? undefined : mediaStartNodeUniques[0]);

  return {
    startUnique,
    // Picker memory is shared across users; a restricted user must start inside their own folder.
    rememberedUnique: hasMediaRootAccess ? rememberedUnique : undefined,
  };
}
