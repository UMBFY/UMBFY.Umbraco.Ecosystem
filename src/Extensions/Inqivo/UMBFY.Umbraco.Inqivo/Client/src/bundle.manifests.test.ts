import { describe, expect, it } from "vitest";
import { manifests } from "./bundle.manifests.js";
import { INQIVO_OVERVIEW_PATH, INQIVO_FORMS_PATH, INQIVO_FORM_PICKER_UI_ALIAS, INQIVO_FORM_PICKER_MODAL_ALIAS, INQIVO_LEADS_PATH, INQIVO_ANALYTICS_PATH, INQIVO_LEAD_RECORD_MODAL_ALIAS, INQIVO_SUBMISSION_DETAILS_MODAL_ALIAS, INQIVO_WORKFLOW_ACTION_MODAL_ALIAS, INQIVO_WORKFLOW_EXECUTION_MODAL_ALIAS, INQIVO_SECTION_ALIAS } from "./constants.js";

describe("Inqivo native navigation", () => {
  it("uses the stable section identity and a matching protected Overview route", () => {
    expect(manifests).toHaveLength(13);
    expect(manifests.find(item => item.type === "section")).toMatchObject({
      alias: INQIVO_SECTION_ALIAS, meta: { pathname: "inqivo" },
    });
    expect(manifests.find(item => item.type === "umbfyPackageNavigation")).toMatchObject({
      meta: { section: INQIVO_SECTION_ALIAS, items: [{ path: INQIVO_OVERVIEW_PATH }, { path: INQIVO_FORMS_PATH, childrenElement: "umbfy-inqivo-form-navigation" }, { path: INQIVO_LEADS_PATH }, { path: INQIVO_ANALYTICS_PATH }] },
    });
    expect(manifests.find(item => item.type === "sectionView")).toMatchObject({
      conditions: [{ alias: "Umb.Condition.SectionAlias", match: INQIVO_SECTION_ALIAS }],
      meta: { pathname: "overview" },
    });
    expect(manifests.find(item => item.alias === "umbfyInqivo.SectionView.Forms")).toMatchObject({
      conditions: [{ alias: "Umb.Condition.SectionAlias", match: INQIVO_SECTION_ALIAS }],
      meta: { pathname: "forms" },
    });
    expect(manifests.find(item => item.alias === "umbfyInqivo.SectionView.Submissions")).toBeUndefined();
    expect(manifests.find(item => item.alias === "umbfyInqivo.SectionView.Leads")).toMatchObject({ meta: { pathname: "leads" } });
    expect(manifests.find(item => item.alias === "umbfyInqivo.SectionView.Analytics")).toMatchObject({ conditions: [{ alias: "Umb.Condition.SectionAlias", match: INQIVO_SECTION_ALIAS }], meta: { pathname: "analytics" } });
    expect(manifests.find(item => item.alias === INQIVO_FORM_PICKER_UI_ALIAS)).toMatchObject({
      type: "propertyEditorUi", meta: { label: "Inqivo Form Picker", propertyEditorSchemaAlias: "Umbraco.Plain.String" },
    });
    expect(manifests.find(item => item.alias === INQIVO_FORM_PICKER_MODAL_ALIAS)).toMatchObject({ type: "modal" });
    expect(manifests.find(item => item.alias === INQIVO_LEAD_RECORD_MODAL_ALIAS)).toMatchObject({ type: "modal" });
    expect(manifests.find(item => item.alias === INQIVO_SUBMISSION_DETAILS_MODAL_ALIAS)).toMatchObject({ type: "modal" });
    expect(manifests.find(item => item.alias === INQIVO_WORKFLOW_ACTION_MODAL_ALIAS)).toMatchObject({ type: "modal" });
    expect(manifests.find(item => item.alias === INQIVO_WORKFLOW_EXECUTION_MODAL_ALIAS)).toMatchObject({ type: "modal" });
  });
});
