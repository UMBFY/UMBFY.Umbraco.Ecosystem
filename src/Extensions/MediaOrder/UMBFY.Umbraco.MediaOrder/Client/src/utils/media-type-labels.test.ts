import { describe, expect, it } from "vitest";
import { MediaTypeLabels, humaniseAlias } from "./media-type-labels.js";

describe("MediaTypeLabels", () => {
  it("uses curated labels for built-in types", () => {
    const labels = new MediaTypeLabels();
    expect(labels.label("umbracoMediaVectorGraphics")).toBe("SVG / Vector Image");
    expect(labels.label("Image")).toBe("Image");
    expect(labels.label("umbracoMediaArticle")).toBe("Document / Article");
  });

  it("prefers the server name for custom types", () => {
    const labels = new MediaTypeLabels([{ alias: "productShot", name: "Product shot", icon: "icon-camera" }]);
    expect(labels.label("productShot")).toBe("Product shot");
    expect(labels.icon("productShot")).toBe("icon-camera");
  });

  it("humanises unknown aliases instead of showing them raw", () => {
    expect(new MediaTypeLabels().label("umbracoMediaPodcastEpisode")).toBe("Podcast Episode");
    expect(humaniseAlias("brand_logo")).toBe("Brand logo");
    expect(new MediaTypeLabels().label(undefined)).toBe("Unknown type");
  });

  it("recognises folders", () => {
    const labels = new MediaTypeLabels([{ alias: "galleryFolder", name: "Gallery", isFolder: true }]);
    expect(labels.isFolder("Folder")).toBe(true);
    expect(labels.isFolder("galleryFolder")).toBe(true);
    expect(labels.isFolder("Image")).toBe(false);
  });
});
