import { describe, expect, it } from "vitest";
import { parseChoices, setChoice } from "./choices.js";
import { FOOTER_CHOICES, footerDefault } from "./footer-design.js";

describe("footer design", () => {
  it("matches the server's choices", () => {
    // Keep in sync with SiteBuilder/Footers/FooterDesign.cs (FooterDesignTests checks the server side).
    expect(Object.fromEntries(Object.entries(FOOTER_CHOICES).map(([k, v]) => [k, v.map(([id]) => id)]))).toEqual({
      columns: ["2", "3", "4", "5"],
      columnGap: ["tight", "standard", "loose"],
      width: ["standard", "wide", "full"],
      spacing: ["compact", "standard", "spacious"],
      background: ["dark", "light", "subtle", "brand"],
      text: ["soft", "standard", "strong"],
      divider: ["none", "line", "thick", "dashed"],
      border: ["none", "line", "accent"],
      shape: ["square", "rounded", "floating"],
      headings: ["caps", "plain", "large"],
      cta: ["band", "card", "brand", "inline"],
      social: ["outline", "filled", "text"],
      stacking: ["stack", "two", "center"],
      logo: ["original", "white"],
    });
  });

  it("drops unknown options and values", () => {
    expect(parseChoices('{"columns":"4","background":"neon","bogus":"x"}', FOOTER_CHOICES, [])).toEqual({ columns: "4" });
    expect(setChoice({ columns: "4" }, "columns", null)).toEqual({});
  });

  it("describes every Default", () => {
    for (const option of Object.keys(FOOTER_CHOICES)) expect(footerDefault(option)).not.toBe("Default");
  });
});
