/**
 * A controller host for the runtime tests.
 *
 * Built from Umbraco's own `UmbControllerHostMixin` so the runtime is exercised against
 * the real controller lifecycle, the real `UmbVariantPropertyGuardManager` and the real
 * `UmbValidationController` rather than against stand-ins of our own. A test that passed
 * against a fake guard manager would prove nothing about the deny semantics this package
 * depends on.
 */

import { UmbControllerHostMixin } from "@umbraco-cms/backoffice/controller-api";

class HostBase {}

/** A host backed by a detached element, which is all `getHostElement` is used for here. */
export class UmbfyTestControllerHost extends UmbControllerHostMixin(HostBase) {
  #element = document.createElement("div");

  getHostElement(): Element {
    return this.#element;
  }
}
