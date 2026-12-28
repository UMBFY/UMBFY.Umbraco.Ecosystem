/**
 * jsdom gaps that Umbraco's own UI components depend on.
 *
 * Mounting anything that contains `uui-pagination`, `uui-input` or another
 * form-associated UUI element otherwise throws from inside the component:
 * jsdom has no ResizeObserver, and its `ElementInternals` is missing the
 * validity API. Without this, element tests cannot render real UUI controls
 * and would have to assert on source text instead of behaviour.
 */

class ResizeObserverStub implements ResizeObserver {
  observe(): void {}
  unobserve(): void {}
  disconnect(): void {}
}

(globalThis as { ResizeObserver?: unknown }).ResizeObserver ??= ResizeObserverStub;

/** `uui-button` checks its anchor against this when clicked. */
(globalThis as { SVGAElement?: unknown }).SVGAElement ??= class {};

const attachInternals = HTMLElement.prototype.attachInternals;
if (typeof attachInternals === "function") {
  HTMLElement.prototype.attachInternals = function patchedAttachInternals(this: HTMLElement) {
    const internals = attachInternals.call(this) as Partial<ElementInternals>;
    internals.setValidity ??= () => {};
    internals.setFormValue ??= () => {};
    internals.reportValidity ??= () => true;
    internals.checkValidity ??= () => true;
    return internals as ElementInternals;
  };
}

export {};
