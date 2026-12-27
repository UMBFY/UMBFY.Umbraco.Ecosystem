import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import type { Subscription } from "@umbraco-cms/backoffice/external/rxjs";

const entities = ["document", "media"];
const actionAlias = (entity: string) => "UMBFY.Collaboration.PropertyAction." + entity;
const focusAlias = (entity: string) => "UMBFY.Collaboration.PropertyFocus." + entity;
const aliases = entities.flatMap(entity => [actionAlias(entity), focusAlias(entity)]);

/** Native property actions require exact editor UI aliases, not wildcards. Include late-registered and custom editors. */
export class PropertyDiscussionRegistration {
  #key?: string;
  #registered = false;
  #subscription?: Subscription;

  start(): void {
    if (this.#subscription) return;
    this.#subscription = umbExtensionsRegistry.byType("propertyEditorUi").subscribe(editors => {
      const forPropertyEditorUis = [...new Set(editors.map(editor => editor.alias))].sort();
      const key = JSON.stringify(forPropertyEditorUis);
      if (key === this.#key) return;
      // Registry changes also emit through byType; update the key before registering.
      this.#key = key;
      if (this.#registered) umbExtensionsRegistry.unregisterMany(aliases);
      this.#registered = true;
      const manifests: UmbExtensionManifest[] = [];
      for (const entity of entities) {
        const conditions = [{ alias: "Umb.Condition.WorkspaceEntityType", match: entity }];
        manifests.push({
          type: "propertyAction", kind: "default", alias: actionAlias(entity), name: "Field discussions",
          forPropertyEditorUis, api: () => import("./property-discussion-action.js"),
          meta: { label: "Field discussions / request change", icon: "icon-chat" }, conditions,
        }, {
          type: "propertyContext", alias: focusAlias(entity), name: "Field discussion navigation",
          forPropertyEditorUis, api: () => import("./property-discussion-focus.js"), meta: {}, conditions,
        });
      }
      umbExtensionsRegistry.registerMany(manifests);
    });
  }

  stop(): void {
    this.#subscription?.unsubscribe();
    this.#subscription = undefined;
    if (this.#registered) umbExtensionsRegistry.unregisterMany(aliases);
    this.#registered = false;
    this.#key = undefined;
  }
}
