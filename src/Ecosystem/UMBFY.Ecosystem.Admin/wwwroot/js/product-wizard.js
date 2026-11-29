// New product: the price fields mean nothing for an invoiced or internal plan, so they are shown
// only when the operator chooses card payment. Progressive enhancement — without scripting the
// fields stay on screen and the server ignores them, so the form still works either way.
(() => {
  const mode = document.getElementById("SellingMode");
  const fields = document.getElementById("price-fields");
  if (!mode || !fields) return;

  // An inline display rather than the hidden attribute: .toolbar sets display:flex, and an author
  // rule beats the user agent's [hidden] { display: none }.
  const sync = () => {
    fields.style.display = mode.value === "online" ? "" : "none";
  };

  mode.addEventListener("change", sync);
  sync();
})();
