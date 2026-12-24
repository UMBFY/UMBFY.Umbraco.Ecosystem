// Where the browser the QA scripts drive actually lives.
//
// PLAYWRIGHT_CHROMIUM_PATH wins, so a host with its own browser can say so. Otherwise, if the
// container's pre-installed Chromium is on disk, use it: Playwright's own default looks for a
// versioned directory that this image does not have, and a gate that only passes when whoever runs
// it remembers to export a variable is not a gate. Falling back to undefined lets a normal
// `npx playwright install` host work unchanged.
import { existsSync } from "node:fs";

const CONTAINER_CHROMIUM = "/opt/pw-browsers/chromium";

export function chromiumExecutablePath() {
  const fromEnv = process.env.PLAYWRIGHT_CHROMIUM_PATH;
  if (fromEnv) { return fromEnv; }
  return existsSync(CONTAINER_CHROMIUM) ? CONTAINER_CHROMIUM : undefined;
}
