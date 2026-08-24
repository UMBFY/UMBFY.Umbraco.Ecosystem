export function formatMediaBytes(value: unknown): string {
  if (value === null || value === undefined || value === "") {
    return "—";
  }

  const parsed =
    typeof value === "number"
      ? value
      : typeof value === "string"
        ? Number(value.trim())
        : Number.NaN;

  if (!Number.isFinite(parsed) || parsed < 0) {
    return "—";
  }

  if (parsed < 1024) {
    return `${Math.round(parsed)} B`;
  }

  const kilobytes = parsed / 1024;
  if (parsed < 1024 ** 2) {
    return `${formatUnit(kilobytes)} KB`;
  }

  const megabytes = parsed / 1024 ** 2;
  if (parsed < 1024 ** 3) {
    return `${formatUnit(megabytes)} MB`;
  }

  const gigabytes = parsed / 1024 ** 3;
  return `${formatUnit(gigabytes)} GB`;
}

function formatUnit(value: number): string {
  const rounded = Math.round(value * 10) / 10;
  return Number.isInteger(rounded) ? String(rounded) : rounded.toFixed(1);
}
