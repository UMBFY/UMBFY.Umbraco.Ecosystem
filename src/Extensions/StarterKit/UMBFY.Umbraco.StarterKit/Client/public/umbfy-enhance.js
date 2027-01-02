// UMBFY Starter Kit 0.105: loads each progressive-enhancement script only on a page that has its markup.
// Every page used to load all twelve; a page now loads this file, the header menu and back to top, and then only
// what it shows (a carousel, tabs, a form...). Each script still starts itself exactly as before when imported:
// they are modules, so the document is parsed by the time this runs. A site that loads a script itself, by its
// own <script> tag, keeps working: a module is only ever evaluated once per page.
const features = [
  ["umbfy-tabs.js", "[data-umbfy-tabs]"],
  ["umbfy-countdown.js", "[data-umbfy-countdown]"],
  ["umbfy-forms.js", "form[data-umbfy-contact-form], form[data-umbfy-newsletter]"],
  ["umbfy-hero-video.js", '[data-umbfy-component="hero"]'],
  ["umbfy-hero-slider.js", "[data-umbfy-hero-slider]"],
  ["umbfy-carousel.js", "[data-umbfy-carousel]"],
  ["umbfy-stats.js", "[data-umbfy-count]"],
  ["umbfy-lightbox.js", "[data-umbfy-lightbox]"],
  ["umbfy-embed.js", "[data-umbfy-embed], iframe[data-umbfy-html-embed]"],
  ["umbfy-code.js", ".umbfy-code"],
  ["umbfy-bg-video.js", ".umbfy-has-bg-video"],
];

// #268: this file is loaded as umbfy-enhance.js?v=<package version>. Each script it imports carries the same
// query, so an upgrade reaches every visitor's browser at once. A module is evaluated once per URL, and
// StarterKitAssets.Url writes the same query on the tags the package writes itself.
const version = new URL(import.meta.url).search;

for (const [file, selector] of features) {
  if (document.querySelector(selector)) {
    const url = new URL(file, import.meta.url);
    url.search = version;
    import(url.href).catch(() => {});
  }
}
