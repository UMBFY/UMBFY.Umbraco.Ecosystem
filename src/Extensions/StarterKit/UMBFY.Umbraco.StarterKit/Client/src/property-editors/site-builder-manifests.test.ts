import { describe, expect, it } from "vitest";
import { siteBuilderManifests } from "./site-builder-manifests.js";
import { SITE_BUILDER_EDITOR_ALIASES } from "../constants.js";
import { componentFor, describeVariant, layoutFor, registeredVariants } from "../shared/variants.js";
import { UMBFY_ICONS } from "../shared/icons.generated.js";

describe("site builder editors", () => {
  it("registers the variant, icon, theme designer, newsletter, header and menu designer editors on built-in schemas", () => {
    expect(siteBuilderManifests.map((m) => m.alias)).toEqual([...SITE_BUILDER_EDITOR_ALIASES]);
    const schemas = siteBuilderManifests.map(
      (m) => (m as { meta?: { propertyEditorSchemaAlias?: string } }).meta?.propertyEditorSchemaAlias,
    );
    expect(schemas).toEqual([
      "Umbraco.DropDown.Flexible",
      "Umbraco.Plain.String",
      "Umbraco.Plain.Json",
      "Umbraco.Plain.String",
      "Umbraco.Plain.Json",
      "Umbraco.Plain.Json",
      "Umbraco.Plain.Json",
      "Umbraco.Plain.Json",
      "Umbraco.Plain.Json",
      "Umbraco.Plain.Json",
      "Umbraco.Plain.Json",
      "Umbraco.DropDown.Flexible",
      "Umbraco.DropDown.Flexible",
      "Umbraco.DropDown.Flexible",
      "Umbraco.DropDown.Flexible",
      "Umbraco.Plain.String",
      "Umbraco.DropDown.Flexible",
      "Umbraco.DropDown.Flexible",
      "Umbraco.Plain.String",
      "Umbraco.Integer",
    ]);
  });

  it("describes known variants and humanises unknown ones", () => {
    expect(describeVariant("split-left").name).toBe("Split — Text Left");
    expect(describeVariant("my-custom-look").name).toBe("My custom look");
    // #438: a registered layout is namespaced; the editor sees the layout name, with the vendor underneath.
    expect(describeVariant("acme.split-hero").name).toBe("Split hero");
    expect(describeVariant("acme.split-hero").description).toBe("Added by acme");

    // With the names the installer wrote onto the data type, the editor sees what the developer wrote.
    const registered = registeredVariants('[{"id":"acme.split-hero","name":"Split hero","description":"Beside a photo."}]');
    expect(describeVariant("acme.split-hero", undefined, registered).name).toBe("Split hero");
    expect(describeVariant("acme.split-hero", undefined, registered).description).toBe("Beside a photo.");

    // Anything else in that configuration value is ignored rather than trusted.
    expect(registeredVariants("not json")).toEqual([]);
    expect(registeredVariants('[{"id":"x"},{"name":"y"},{"id":"a.b","name":"Ok"}]')).toEqual([{ id: "a.b", name: "Ok" }]);
    expect(describeVariant("acme.split-hero", undefined, registeredVariants("[]")).name).toBe("Split hero");
    expect(layoutFor("split-right")).toBe("split-right");
    expect(layoutFor("background")).toBe("background");
    // SK-08.4.5 footer layouts get their own schematics.
    expect(["corporate", "agency", "minimal", "product", "campaign"].map(layoutFor)).toEqual(["grid", "statement", "compact", "grid", "background"]);
    expect(layoutFor("centered")).toBe("center");
    // 0.79 Hero › Product Showcase: copy above a wide shot.
    expect(layoutFor("showcase")).toBe("showcase");
    expect(describeVariant("showcase").name).toBe("Product Showcase");
    // 0.80 Hero › Split with Form: copy beside a form card.
    expect(layoutFor("split-form")).toBe("form");
    expect(describeVariant("split-form").name).toBe("Split with Form");
  });

  it("uses the component's own wording and thumbnails when the picker's styles identify it (0.81)", () => {
    const cta = componentFor(["centered", "horizontal", "split", "full-background", "compact"]);
    expect(cta).toBe("umbfy.component.cta-banner");
    // "horizontal" and "compact" are shared ids: generic text is empty, the CTA's own text is not.
    expect(describeVariant("compact").description).toBe("");
    expect(describeVariant("compact", cta).description).toContain("No image");
    expect(layoutFor("horizontal", cta)).toBe("strip");
    expect(layoutFor("horizontal")).toBe("split-left");
    expect(layoutFor("split", cta)).toBe("split-left");
    expect(componentFor(["centered", "not-a-style"])).toBeUndefined();
    // 0.82 Feature Grid: its own thumbnails for the styles that differ from the id-based guess.
    const features = componentFor(["icon-top", "icon-left", "bordered", "minimal", "featured-first"]);
    expect(features).toBe("umbfy.component.feature-grid");
    expect(["icon-top", "bordered", "minimal", "featured-first"].map((id) => layoutFor(id, features))).toEqual(["grid", "outlined", "list", "featured"]);
    expect(describeVariant("minimal", features).description).toContain("compact list");
    // 0.83 Content + Media: every style has its own thumbnail and wording.
    const contentMedia = componentFor(["image-right", "image-left", "image-top", "image-bottom", "overlapping", "contained", "split-screen-right", "split-screen-left", "background"]);
    expect(contentMedia).toBe("umbfy.component.content-media");
    expect(["image-right", "image-left", "image-bottom", "overlapping", "split-screen-left", "background"].map((id) => layoutFor(id, contentMedia)))
      .toEqual(["split-left", "split-right", "stack-bottom", "overlap", "edge-left", "background"]);
    expect(describeVariant("background", contentMedia).name).toBe("Image Background");
    // 0.84 Testimonials.
    const testimonials = componentFor(["grid", "single", "highlighted", "featured-card", "carousel", "masonry", "split", "minimal"]);
    expect(testimonials).toBe("umbfy.component.testimonials");
    expect(["single", "highlighted", "carousel", "masonry", "split"].map((id) => layoutFor(id, testimonials)))
      .toEqual(["center", "lead-row", "carousel", "masonry", "split-right"]);
    // 0.85 Pricing: ids kept, names say what each style is now.
    const pricing = componentFor(["three-plans", "two-plans", "comparison", "compact", "single", "minimal"]);
    expect(pricing).toBe("umbfy.component.pricing-table");
    expect(["three-plans", "two-plans", "comparison", "compact", "single", "minimal"].map((id) => layoutFor(id, pricing)))
      .toEqual(["outlined", "spotlight", "table", "rows", "form", "columns"]);
    expect(describeVariant("two-plans", pricing).name).toBe("Spotlight");
    // 0.86 Accordion / FAQ and Tabs.
    const faq = componentFor(["single-column", "two-column", "bordered", "minimal", "split", "numbered"]);
    expect(faq).toBe("umbfy.component.faq-accordion");
    expect(["single-column", "two-column", "bordered", "split", "numbered"].map((id) => layoutFor(id, faq)))
      .toEqual(["accordion", "accordion-columns", "rows", "accordion-split", "numbered"]);
    expect(describeVariant("split", faq).name).toBe("Side by Side");
    const tabs = componentFor(["horizontal", "vertical", "pills", "boxed", "segmented"]);
    expect(tabs).toBe("umbfy.component.tabs");
    expect(["horizontal", "vertical", "pills", "boxed", "segmented"].map((id) => layoutFor(id, tabs)))
      .toEqual(["tabs-underline", "tabs-side", "tabs-pills", "tabs-boxed", "tabs-segmented"]);
    // 0.88 Statistics: every style has its own thumbnail; ids kept, names say what each style is.
    const stats = componentFor(["grid", "inline", "cards", "highlighted", "divided", "split"]);
    expect(stats).toBe("umbfy.component.statistics");
    expect(["grid", "inline", "cards", "highlighted", "divided", "split"].map((id) => layoutFor(id, stats)))
      .toEqual(["stats-grid", "stats-row", "stats-cards", "stats-band", "stats-divided", "stats-split"]);
    expect(describeVariant("highlighted", stats).name).toBe("Brand Band");
    // 0.89 Logo Cloud.
    const logos = componentFor(["static-grid", "inline-row", "bordered", "muted", "marquee", "cards", "split"]);
    expect(logos).toBe("umbfy.component.logo-cloud");
    expect(["static-grid", "inline-row", "bordered", "muted", "marquee", "cards", "split"].map((id) => layoutFor(id, logos)))
      .toEqual(["logos-grid", "logos-row", "logos-bordered", "logos-faded", "logos-marquee", "logos-tiles", "logos-split"]);
    expect(describeVariant("marquee", logos).name).toBe("Scrolling Row");
    // 0.91 Team, Process, Case Studies, Page Listing.
    const team = componentFor(["grid", "cards", "featured", "compact", "circle", "list", "split"]);
    expect(team).toBe("umbfy.component.team");
    expect(["grid", "circle", "list", "split"].map((id) => layoutFor(id, team))).toEqual(["team-grid", "team-round", "team-list", "team-split"]);
    const process = componentFor(["numbered", "horizontal", "vertical", "cards", "icons", "alternating", "split"]);
    expect(process).toBe("umbfy.component.process");
    expect(describeVariant("horizontal", process).name).toBe("Steps in a Row");
    expect(layoutFor("alternating", process)).toBe("steps-zigzag");
    const work = componentFor(["grid", "featured", "alternating", "compact", "overlay", "carousel"]);
    expect(work).toBe("umbfy.component.case-study");
    expect(layoutFor("overlay", work)).toBe("work-overlay");
    const pages = componentFor(["standard", "compact", "list", "featured", "minimal"]);
    expect(pages).toBe("umbfy.component.related-content");
    expect(describeVariant("minimal", pages).name).toBe("Titles Only");
    expect(layoutFor("list", pages)).toBe("pages-list");
    // 0.92 Gallery and Video.
    const gallery = componentFor(["grid", "masonry", "featured", "carousel", "mosaic"]);
    expect(gallery).toBe("umbfy.component.image-gallery");
    expect(["grid", "masonry", "featured", "carousel", "mosaic"].map((id) => layoutFor(id, gallery)))
      .toEqual(["gallery-grid", "gallery-masonry", "gallery-featured", "gallery-carousel", "gallery-mosaic"]);
    expect(describeVariant("featured", gallery).name).toBe("Featured First");
    const video = componentFor(["responsive", "contained", "split", "split-reverse"]);
    expect(video).toBe("umbfy.component.video-embed");
    expect(["responsive", "contained", "split", "split-reverse"].map((id) => layoutFor(id, video)))
      .toEqual(["video-wide", "video-centred", "video-text", "video-first"]);
    expect(describeVariant("split-reverse", video).name).toBe("Video First");
    // 0.93 Icon List, Countdown, Schedule.
    const icons = componentFor(["vertical", "two-column", "inline", "checklist", "grid", "divided", "split"]);
    expect(icons).toBe("umbfy.component.icon-list");
    expect(["inline", "grid", "split"].map((id) => layoutFor(id, icons))).toEqual(["icons-chips", "icons-grid", "icons-split"]);
    const timer = componentFor(["stacked", "inline", "cards", "minimal", "banner", "split"]);
    expect(timer).toBe("umbfy.component.countdown");
    expect(describeVariant("stacked", timer).name).toBe("Large Numbers");
    expect(layoutFor("banner", timer)).toBe("timer-banner");
    const agenda = componentFor(["list", "days", "cards", "compact", "timeline"]);
    expect(agenda).toBe("umbfy.component.schedule");
    expect(describeVariant("days", agenda).name).toBe("Day Tabs");
    expect(layoutFor("timeline", agenda)).toBe("agenda-timeline");
  });

  it("ships a unique, safe icon catalogue", () => {
    const ids = UMBFY_ICONS.map((i) => i.id);
    expect(new Set(ids).size).toBe(ids.length);
    for (const icon of UMBFY_ICONS) {
      expect(icon.id).toMatch(/^[a-z0-9-]+$/);
      expect(icon.svg.startsWith("<svg")).toBe(true);
      expect(icon.svg).not.toMatch(/script|on\w+=/i);
    }
  });
});
