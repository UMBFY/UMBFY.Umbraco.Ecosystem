import { afterEach, describe, expect, it, vi } from "vitest";
import { PALETTE_TTL_MS, clearDesignPalettes, loadDesignPalette } from "./design.api.js";

const config = async () => ({ base: "", token: async () => "t" });

describe("design palette cache", () => {
  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
    clearDesignPalettes();
  });

  it("shares one request between pickers, then asks again so a saved theme shows", async () => {
    vi.useFakeTimers();
    let calls = 0;
    vi.stubGlobal("fetch", vi.fn(async () => {
      calls++;
      return new Response(JSON.stringify({ call: calls }), { status: 200 });
    }));

    const a = await loadDesignPalette(config as never, "k");
    const b = await loadDesignPalette(config as never, "k");
    expect(calls).toBe(1);
    expect(b).toBe(a);

    vi.advanceTimersByTime(PALETTE_TTL_MS + 1);
    const c = (await loadDesignPalette(config as never, "k")) as unknown as { call: number };
    expect(calls).toBe(2);
    expect(c.call).toBe(2);
  });
});
