/**
 * Playwright fixtures for driving the Umbraco backoffice against a running host.
 *
 * Two things here are not obvious and are the reason this file exists:
 *
 * 1. Umbraco 17 and 18 keep the backoffice access token in memory, not in localStorage or
 *    sessionStorage, so a test cannot read it out and call the Management API itself.
 *    An init script wraps `window.fetch` and captures the Authorization header the
 *    backoffice already sends, and `api()` reuses it from inside the page.
 * 2. Every property is rendered inside an open shadow root, so `document.querySelectorAll`
 *    finds nothing. `DEEP_QUERY` walks shadow roots as well as children.
 *
 * Credentials come from the environment. They are never written to a file, a screenshot
 * name or the console.
 */
import { test as base, expect, type Page } from "@playwright/test";

export interface ApiResult<T = unknown> {
  readonly status: number;
  readonly body: T;
}

export interface Backoffice {
  readonly page: Page;
  /** Calls the Management API from inside the page, with the backoffice's own token. */
  api<T = unknown>(path: string, init?: { method?: string; body?: unknown }): Promise<ApiResult<T>>;
  /** Console errors seen since the page opened, with Umbraco's own auth noise filtered out. */
  consoleErrors(): readonly string[];
}

const CAPTURE_TOKEN = () => {
  const original = window.fetch;
  window.fetch = function patched(this: unknown, ...args: Parameters<typeof fetch>) {
    try {
      const [input, init] = args;
      const header =
        new Headers(init?.headers ?? undefined).get("Authorization") ??
        (input instanceof Request ? input.headers.get("Authorization") : null);
      if (header) {
        (window as unknown as Record<string, unknown>).__umbfyAuthHeader = header;
      }
    } catch {
      /* not ours */
    }
    return original.apply(this as never, args);
  };
};

/** Walks open shadow roots. Inlined into page.evaluate, which cannot see imports. */
export const DEEP_QUERY = `
  function deepQueryAll(selector, root = document) {
    const found = [...root.querySelectorAll(selector)];
    if (root.shadowRoot) found.push(...deepQueryAll(selector, root.shadowRoot));
    for (const element of root.querySelectorAll('*')) {
      if (element.shadowRoot) found.push(...deepQueryAll(selector, element.shadowRoot));
    }
    return [...new Set(found)];
  }
`;

function credentials(): { email: string; password: string } {
  const email = process.env.UMBFY_QA_EMAIL;
  const password = process.env.UMBFY_QA_PASSWORD;
  if (!email || !password) {
    throw new Error(
      "UMBFY_QA_EMAIL and UMBFY_QA_PASSWORD must be set. This suite never carries credentials of its own.",
    );
  }
  return { email, password };
}

export const test = base.extend<{ backoffice: Backoffice }>({
  backoffice: async ({ page }, use) => {
    const errors: string[] = [];
    page.on("console", (message) => {
      if (message.type() === "error") errors.push(message.text().slice(0, 300));
    });
    // The stack is kept because it is the only way to tell an error thrown inside this
    // package's bundle from one thrown by Umbraco's own code on the same page.
    page.on("pageerror", (error) =>
      errors.push(
        `pageerror: ${String(error).slice(0, 200)} @ ${(error.stack ?? "").slice(0, 600)}`,
      ),
    );

    await page.addInitScript(CAPTURE_TOKEN);

    const { email, password } = credentials();

    // The backoffice bundle is large and the first paint after a cold start can take a
    // while, so the login form is waited for with one reload rather than a single long
    // wait that fails the whole spec.
    await page.goto("/umbraco", { waitUntil: "load" });
    try {
      await page.waitForSelector('input[type="password"]', { timeout: 60_000 });
    } catch {
      await page.reload({ waitUntil: "load" });
      await page.waitForSelector('input[type="password"]', { timeout: 90_000 });
    }
    await page.locator("input").nth(0).fill(email);
    await page.locator('input[type="password"]').fill(password);
    await page.keyboard.press("Enter");
    await page.waitForFunction(() => !location.pathname.endsWith("/login"), undefined, {
      timeout: 60_000,
    });
    await page.waitForTimeout(6_000);

    await use({
      page,
      async api<T>(path: string, init: { method?: string; body?: unknown } = {}) {
        return page.evaluate(
          async ([requestPath, request]) => {
            const header = (window as unknown as Record<string, string | undefined>)
              .__umbfyAuthHeader;
            const typed = request as { method?: string; body?: unknown };
            const response = await fetch(requestPath as string, {
              method: typed.method ?? "GET",
              headers: {
                ...(header ? { Authorization: header } : {}),
                ...(typed.body === undefined ? {} : { "Content-Type": "application/json" }),
              },
              body: typed.body === undefined ? undefined : JSON.stringify(typed.body),
            });
            const text = await response.text();
            let body: unknown;
            try {
              body = text === "" ? null : JSON.parse(text);
            } catch {
              body = text.slice(0, 400);
            }
            return { status: response.status, body };
          },
          [path, init] as const,
        ) as Promise<ApiResult<T>>;
      },
      consoleErrors: () =>
        errors.filter((error) => !/401|400|UmbAuthClient|Failed to load resource/.test(error)),
    });
  },
});

export { expect };

/** The aliases of every property the editor is currently rendering, in document order. */
export async function visibleProperties(page: Page): Promise<string[]> {
  return page.evaluate(`(() => { ${DEEP_QUERY}
    return deepQueryAll('umb-property').map((p) => p.alias ?? p.getAttribute('alias'));
  })()`) as Promise<string[]>;
}

/** Clicks the toggle of a True/False property, wherever in the shadow tree it lives. */
export async function toggleProperty(page: Page, alias: string): Promise<string> {
  return page.evaluate(`(() => { ${DEEP_QUERY}
    const property = deepQueryAll('umb-property').find((p) => (p.alias ?? '') === '${alias}');
    if (!property) return 'no property';
    const toggle = deepQueryAll('uui-toggle', property);
    if (toggle.length === 0) return 'no toggle';
    toggle[0].click();
    return 'clicked';
  })()`) as Promise<string>;
}

/** Properties of the innermost open block workspace, with its nesting depth. */
export async function innermostBlock(
  page: Page,
): Promise<{ depth: number; properties: string[] }> {
  return page.evaluate(`(() => { ${DEEP_QUERY}
    const views = deepQueryAll('umb-block-workspace-view-edit')
      .filter((v) => deepQueryAll('umb-property', v).length > 0);
    const view = views[views.length - 1];
    if (!view) return { depth: 0, properties: [] };
    return {
      depth: views.length,
      properties: deepQueryAll('umb-property', view).map((p) => p.alias ?? p.getAttribute('alias')),
    };
  })()`) as Promise<{ depth: number; properties: string[] }>;
}

/** Clicks the toggle inside the innermost open block workspace. */
export async function toggleInBlock(page: Page, alias: string): Promise<string> {
  return page.evaluate(`(() => { ${DEEP_QUERY}
    const views = deepQueryAll('umb-block-workspace-view-edit')
      .filter((v) => deepQueryAll('umb-property', v).length > 0);
    const view = views[views.length - 1];
    if (!view) return 'no view';
    const property = deepQueryAll('umb-property', view).find((p) => (p.alias ?? '') === '${alias}');
    if (!property) return 'no property';
    const toggle = deepQueryAll('uui-toggle', property);
    if (toggle.length === 0) return 'no toggle';
    toggle[0].click();
    return 'clicked';
  })()`) as Promise<string>;
}

/** Types into a textarea or text input property, in the innermost workspace that has it. */
export async function typeInProperty(page: Page, alias: string, value: string): Promise<string> {
  return page.evaluate(`(() => { ${DEEP_QUERY}
    const property = deepQueryAll('umb-property').find((p) => (p.alias ?? '') === '${alias}');
    if (!property) return 'no property';
    const field = deepQueryAll('uui-textarea, uui-input', property)[0];
    if (!field) return 'no field';
    field.value = ${JSON.stringify(value)};
    field.dispatchEvent(new Event('input', { bubbles: true, composed: true }));
    field.dispatchEvent(new Event('change', { bubbles: true, composed: true }));
    return 'typed';
  })()`) as Promise<string>;
}

/** Reads back a property's current editor value. */
export async function readProperty(page: Page, alias: string): Promise<string | null> {
  return page.evaluate(`(() => { ${DEEP_QUERY}
    const property = deepQueryAll('umb-property').find((p) => (p.alias ?? '') === '${alias}');
    if (!property) return null;
    const field = deepQueryAll('uui-textarea, uui-input', property)[0];
    return field ? String(field.value ?? '') : null;
  })()`) as Promise<string | null>;
}

export const CONTENT_URL = (id: string) =>
  `/umbraco/section/content/workspace/document/edit/${id}`;

/* Inline block editing. An inline block renders its properties on the page instead of in a
 * modal workspace, so several instances of the same Element Type are mounted at once —
 * which is exactly the case per-instance rule state has to get right. Both editors render
 * collapsed and expand from a `uui-symbol-expand` in the block's own header. */

export const INLINE_LIST_BLOCK = "umb-inline-list-block";
/** Block Grid inline mode renders one configured property per block, by design. */
export const INLINE_GRID_BLOCK = "umb-block-grid-block-inline";

/** Expands every inline block on the page, so each one renders its properties. */
export async function expandInlineBlocks(page: Page, selector = INLINE_LIST_BLOCK): Promise<number> {
  const expanded = (await page.evaluate(`(() => { ${DEEP_QUERY}
    let count = 0;
    for (const block of deepQueryAll('${selector}')) {
      const expander = deepQueryAll('uui-symbol-expand', block)[0];
      if (!expander) continue;
      if (expander.getAttribute('open') === null) { expander.click(); count++; }
    }
    return count;
  })()`)) as number;
  await page.waitForTimeout(3_000);
  return expanded;
}

/** The property aliases each inline block is rendering, one entry per block instance. */
export async function inlineBlockProperties(
  page: Page,
  selector = INLINE_LIST_BLOCK,
): Promise<string[][]> {
  return page.evaluate(`(() => { ${DEEP_QUERY}
    return deepQueryAll('${selector}')
      .map((block) => deepQueryAll('umb-property', block)
        .map((p) => p.alias ?? p.getAttribute('alias')));
  })()`) as Promise<string[][]>;
}

/** Clicks a True/False toggle inside one inline block, addressed by position. */
export async function toggleInInlineBlock(
  page: Page,
  index: number,
  alias: string,
  selector = INLINE_LIST_BLOCK,
): Promise<string> {
  const result = (await page.evaluate(`(() => { ${DEEP_QUERY}
    const block = deepQueryAll('${selector}')[${index}];
    if (!block) return 'no block';
    const property = deepQueryAll('umb-property', block).find((p) => (p.alias ?? '') === '${alias}');
    if (!property) return 'no property';
    const toggle = deepQueryAll('uui-toggle', property)[0];
    if (!toggle) return 'no toggle';
    toggle.click();
    return 'clicked';
  })()`)) as string;
  await page.waitForTimeout(3_000);
  return result;
}
