/**
 * Provisions the schema, rules and content the specs run against, through the Management
 * API rather than by clicking through the backoffice. Idempotent: every object has a fixed
 * id, and an object that already exists is updated in place.
 */
import type { ApiResult, Backoffice } from "./backoffice";
import { API_ROOT, DATA_TYPES, IDS, RULES_ROOT } from "./ids";

type Actions = {
  visibility: string;
  validation: string;
  editability: string;
  validationMessage: string | null;
  warningMessage: null;
  helpMessage: null;
};

const actions = (
  visibility: string,
  validation: string,
  editability: string,
  validationMessage: string | null = null,
): Actions => ({
  visibility,
  validation,
  editability,
  validationMessage,
  warningMessage: null,
  helpMessage: null,
});

const property = (
  id: string,
  container: string,
  alias: string,
  name: string,
  dataType: string,
  sortOrder: number,
  variesByCulture = false,
) => ({
  id,
  container: { id: container },
  sortOrder,
  alias,
  name,
  description: null,
  dataType: { id: dataType },
  variesByCulture,
  variesBySegment: false,
  validation: { mandatory: false, mandatoryMessage: null, regEx: null, regExMessage: null },
  appearance: { labelOnTop: false },
});

const documentType = (over: Record<string, unknown>) => ({
  allowedAsRoot: false,
  variesByCulture: false,
  variesBySegment: false,
  isElement: false,
  collection: null,
  isFolder: false,
  parent: null,
  icon: "icon-document",
  description: null,
  allowedTemplates: [],
  defaultTemplate: null,
  allowedDocumentTypes: [],
  compositions: [],
  cleanup: {
    preventCleanup: false,
    keepAllVersionsNewerThanDays: null,
    keepLatestVersionPerDayForDays: null,
  },
  containers: [],
  properties: [],
  ...over,
});

/** POST, falling back to PUT when the object is already there. */
async function upsert(
  backoffice: Backoffice,
  path: string,
  body: { id: string },
): Promise<ApiResult> {
  const created = await backoffice.api(path, { method: "POST", body });
  if (created.status < 400) return created;

  const existing = await backoffice.api(`${path}/${body.id}`);
  if (existing.status !== 200) return created;
  return backoffice.api(`${path}/${body.id}`, { method: "PUT", body });
}

/** The specification's acceptance-scenario Element Type. */
export async function provisionJourneyCard(backoffice: Backoffice): Promise<ApiResult> {
  return upsert(
    backoffice,
    `${API_ROOT}/document-type`,
    documentType({
      id: IDS.journeyCard,
      alias: "journeyCard",
      name: "Journey Card",
      description: "Acceptance scenario element type for Property Rules.",
      isElement: true,
      containers: [
        { id: IDS.cardGroup, parent: null, name: "Content", type: "Group", sortOrder: 0 },
      ],
      properties: [
        property(IDS.card.title, IDS.cardGroup, "title", "Title", DATA_TYPES.textstring, 0),
        property(
          IDS.card.description,
          IDS.cardGroup,
          "description",
          "Description",
          DATA_TYPES.textarea,
          1,
        ),
        property(
          IDS.card.displayLink,
          IDS.cardGroup,
          "displayLink",
          "Display Link",
          DATA_TYPES.trueFalse,
          2,
        ),
        property(IDS.card.link, IDS.cardGroup, "link", "Link", DATA_TYPES.multiUrlPicker, 3),
        property(
          IDS.card.linkTitle,
          IDS.cardGroup,
          "linkTitle",
          "Link Title",
          DATA_TYPES.textstring,
          4,
        ),
        property(
          IDS.card.linkIcon,
          IDS.cardGroup,
          "linkIcon",
          "Link Icon",
          DATA_TYPES.mediaPicker,
          5,
        ),
      ],
    }) as { id: string },
  );
}

/**
 * The block editors, the nesting Element Type and the page. Journey Card doubles as the
 * Journey Section block's settings element type, so block settings carry rules too.
 */
export async function provisionBlocksAndPage(backoffice: Backoffice): Promise<void> {
  const dataType = (
    id: string,
    name: string,
    editorAlias: string,
    editorUiAlias: string,
    values: unknown[],
  ) => ({ id, name, editorAlias, editorUiAlias, values, parent: null });

  await upsert(
    backoffice,
    `${API_ROOT}/data-type`,
    dataType(
      IDS.sectionCardsDataType,
      "Journey Section Cards",
      "Umbraco.BlockList",
      "Umb.PropertyEditorUi.BlockList",
      [
        {
          alias: "blocks",
          value: [{ contentElementTypeKey: IDS.journeyCard, label: "Journey Card" }],
        },
      ],
    ),
  );

  await upsert(
    backoffice,
    `${API_ROOT}/document-type`,
    documentType({
      id: IDS.journeySection,
      alias: "journeySection",
      name: "Journey Section",
      isElement: true,
      containers: [
        { id: IDS.sectionGroup, parent: null, name: "Content", type: "Group", sortOrder: 0 },
      ],
      properties: [
        property(
          IDS.section.heading,
          IDS.sectionGroup,
          "heading",
          "Heading",
          DATA_TYPES.textstring,
          0,
        ),
        property(
          IDS.section.cards,
          IDS.sectionGroup,
          "cards",
          "Cards",
          IDS.sectionCardsDataType,
          1,
        ),
      ],
    }) as { id: string },
  );

  const blocks = [
    { contentElementTypeKey: IDS.journeyCard, label: "Journey Card" },
    {
      contentElementTypeKey: IDS.journeySection,
      settingsElementTypeKey: IDS.journeyCard,
      label: "Journey Section",
    },
  ];

  await upsert(
    backoffice,
    `${API_ROOT}/data-type`,
    dataType(
      IDS.blockListDataType,
      "Journey Blocks (List)",
      "Umbraco.BlockList",
      "Umb.PropertyEditorUi.BlockList",
      [{ alias: "blocks", value: blocks }],
    ),
  );

  await upsert(
    backoffice,
    `${API_ROOT}/data-type`,
    dataType(
      IDS.blockGridDataType,
      "Journey Blocks (Grid)",
      "Umbraco.BlockGrid",
      "Umb.PropertyEditorUi.BlockGrid",
      [
        { alias: "gridColumns", value: 12 },
        {
          alias: "blocks",
          value: blocks.map((block) => ({
            ...block,
            allowAtRoot: true,
            allowInAreas: true,
            areas: [],
            columnSpanOptions: [],
          })),
        },
      ],
    ),
  );

  await upsert(
    backoffice,
    `${API_ROOT}/document-type`,
    documentType({
      id: IDS.rulesTestPage,
      alias: "rulesTestPage",
      name: "Rules Test Page",
      allowedAsRoot: true,
      variesByCulture: true,
      containers: [
        { id: IDS.pageGroup, parent: null, name: "Content", type: "Group", sortOrder: 0 },
      ],
      properties: [
        property(IDS.page.title, IDS.pageGroup, "title", "Title", DATA_TYPES.textstring, 0, true),
        property(
          IDS.page.showDetails,
          IDS.pageGroup,
          "showDetails",
          "Show Details",
          DATA_TYPES.trueFalse,
          1,
          true,
        ),
        property(
          IDS.page.details,
          IDS.pageGroup,
          "details",
          "Details",
          DATA_TYPES.textarea,
          2,
          true,
        ),
        property(
          IDS.page.cardList,
          IDS.pageGroup,
          "cardList",
          "Card List",
          IDS.blockListDataType,
          3,
        ),
        property(
          IDS.page.cardGrid,
          IDS.pageGroup,
          "cardGrid",
          "Card Grid",
          IDS.blockGridDataType,
          4,
        ),
      ],
    }) as { id: string },
  );
}

/** The acceptance-scenario rule, as a rule document. */
export const journeyCardRule = {
  id: IDS.cardRule,
  contentTypeKey: IDS.journeyCard,
  name: "Show link fields when Display Link is on",
  description: "Acceptance scenario.",
  enabled: true,
  priority: 100,
  version: 0,
  specification: {
    condition: {
      logic: "and",
      conditions: [
        {
          propertyKey: IDS.card.displayLink,
          propertyAlias: "displayLink",
          scope: "currentElement",
          operator: "isTrue",
          values: [],
        },
      ],
      groups: [],
    },
    targets: [
      {
        propertyKey: IDS.card.link,
        propertyAlias: "link",
        scope: "currentElement",
        onMatch: actions("show", "required", "editable", "Choose the link this card points at."),
        onMismatch: actions("hide", "optional", "noChange"),
      },
      {
        propertyKey: IDS.card.linkTitle,
        propertyAlias: "linkTitle",
        scope: "currentElement",
        onMatch: actions("show", "required", "editable", "Give the link a title."),
        onMismatch: actions("hide", "optional", "noChange"),
      },
      {
        propertyKey: IDS.card.linkIcon,
        propertyAlias: "linkIcon",
        scope: "currentElement",
        onMatch: actions("show", "optional", "editable"),
        onMismatch: actions("hide", "optional", "noChange"),
      },
    ],
  },
};

/** The page rule, for standard editing, publish enforcement and culture variance. */
export const pageRule = {
  id: IDS.pageRule,
  contentTypeKey: IDS.rulesTestPage,
  name: "Show Details when the toggle is on",
  enabled: true,
  priority: 100,
  version: 0,
  specification: {
    condition: {
      logic: "and",
      conditions: [
        {
          propertyKey: IDS.page.showDetails,
          propertyAlias: "showDetails",
          scope: "currentElement",
          operator: "isTrue",
          values: [],
        },
      ],
      groups: [],
    },
    targets: [
      {
        propertyKey: IDS.page.details,
        propertyAlias: "details",
        scope: "currentElement",
        onMatch: actions(
          "show",
          "required",
          "editable",
          "Details are required when they are shown.",
        ),
        onMismatch: actions("hide", "optional", "noChange"),
      },
    ],
  },
};

/**
 * Creates or updates a rule, keyed on its name within its content type.
 *
 * The create endpoint assigns the rule's id itself and does not honour one supplied by the
 * caller, which is the right thing for a server to do but means a fixed id in the fixture
 * is not enough to make this idempotent. So the rule is looked up by name first, and any
 * duplicates left by an earlier interrupted run are removed, which keeps a repeated run
 * from piling up copies and inventing diagnostics.
 */
export async function provisionRule(
  backoffice: Backoffice,
  rule: { contentTypeKey: string; name: string },
): Promise<ApiResult> {
  const existing = await backoffice.api<{ items: { id: string; name: string; version: number }[] }>(
    `${RULES_ROOT}/rules?contentTypeKey=${rule.contentTypeKey}&skip=0&take=200`,
  );

  const matches = (existing.body?.items ?? []).filter((item) => item.name === rule.name);
  for (const duplicate of matches.slice(1)) {
    await backoffice.api(`${RULES_ROOT}/rules/${duplicate.id}`, { method: "DELETE" });
  }

  const [current] = matches;
  if (current) {
    return backoffice.api(`${RULES_ROOT}/rules/${current.id}`, {
      method: "PUT",
      body: { ...rule, id: current.id, version: current.version },
    });
  }

  return backoffice.api(`${RULES_ROOT}/rules`, { method: "POST", body: rule });
}

/** A second language and the content node both specs edit. */
export async function provisionContent(backoffice: Backoffice): Promise<void> {
  const languages = await backoffice.api<{ items: { isoCode: string }[] }>(
    `${API_ROOT}/language?skip=0&take=50`,
  );
  const hasDanish = languages.body?.items?.some((language) => language.isoCode === "da-DK");
  if (!hasDanish) {
    await backoffice.api(`${API_ROOT}/language`, {
      method: "POST",
      body: {
        isoCode: "da-DK",
        name: "Danish (Denmark)",
        isDefault: false,
        isMandatory: false,
        fallbackIsoCode: "en-US",
      },
    });
  }

  const existing = await backoffice.api(`${API_ROOT}/document/${IDS.content}`);
  if (existing.status === 200) return;

  await backoffice.api(`${API_ROOT}/document`, {
    method: "POST",
    body: {
      id: IDS.content,
      parent: null,
      documentType: { id: IDS.rulesTestPage },
      template: null,
      values: [],
      variants: [
        { culture: "en-US", segment: null, name: "Rules Test Page" },
        { culture: "da-DK", segment: null, name: "Regeltestside" },
      ],
    },
  });
}

/** Sets the page's two English values, as the publish-enforcement spec needs them. */
export async function setPageValues(
  backoffice: Backoffice,
  showDetails: boolean,
  details: string | null,
): Promise<ApiResult> {
  const document = `${API_ROOT}/document/${IDS.content}`;
  const current = await backoffice.api<Record<string, unknown>>(document);
  const body = { ...current.body } as Record<string, unknown>;
  delete body.id;
  delete body.urls;
  delete body.isTrashed;
  body.documentType = { id: IDS.rulesTestPage };
  body.template = null;
  body.values = [
    {
      editorAlias: "Umbraco.TrueFalse",
      culture: "en-US",
      segment: null,
      alias: "showDetails",
      value: showDetails,
    },
    {
      editorAlias: "Umbraco.TextArea",
      culture: "en-US",
      segment: null,
      alias: "details",
      value: details,
    },
  ];
  return backoffice.api(document, { method: "PUT", body });
}

export async function publishEnglish(backoffice: Backoffice): Promise<ApiResult> {
  return backoffice.api(`${API_ROOT}/document/${IDS.content}/publish`, {
    method: "PUT",
    body: { publishSchedules: [{ culture: "en-US", schedule: null }] },
  });
}

/** Everything, in order. Safe to call from any spec. */
export async function provisionAll(backoffice: Backoffice): Promise<void> {
  await provisionJourneyCard(backoffice);
  await provisionBlocksAndPage(backoffice);
  await provisionRule(backoffice, journeyCardRule);
  await provisionRule(backoffice, pageRule);
  await provisionContent(backoffice);
}

/* ------------------------------------------------------------------------------------- *
 * The acceptance scenario on a standard Document Type, and the same Journey Card inside
 * block editors, driven through document values rather than the editor. These prove the
 * server's own verdict: an empty Multi URL Picker persists as "[]", which is a non-blank
 * string, so a blank-string emptiness test would let the publish through.
 * ------------------------------------------------------------------------------------- */

/** A Document Type carrying the card scenario directly, so "standard document" is covered. */
export async function provisionLinkPage(backoffice: Backoffice): Promise<void> {
  await upsert(
    backoffice,
    `${API_ROOT}/document-type`,
    documentType({
      id: IDS.linkPage,
      alias: "journeyLinkPage",
      name: "Journey Link Page",
      allowedAsRoot: true,
      containers: [
        { id: IDS.linkGroup, parent: null, name: "Content", type: "Group", sortOrder: 0 },
      ],
      properties: [
        property(IDS.link.title, IDS.linkGroup, "title", "Title", DATA_TYPES.textstring, 0),
        property(
          IDS.link.displayLink,
          IDS.linkGroup,
          "displayLink",
          "Display Link",
          DATA_TYPES.trueFalse,
          1,
        ),
        property(IDS.link.link, IDS.linkGroup, "link", "Link", DATA_TYPES.multiUrlPicker, 2),
      ],
    }) as { id: string },
  );
}

export const linkPageRule = {
  contentTypeKey: IDS.linkPage,
  name: "Require the link when Display Link is on",
  enabled: true,
  priority: 100,
  version: 0,
  specification: {
    condition: {
      logic: "and",
      conditions: [
        {
          propertyKey: IDS.link.displayLink,
          propertyAlias: "displayLink",
          scope: "currentElement",
          operator: "isTrue",
          values: [],
        },
      ],
      groups: [],
    },
    targets: [
      {
        propertyKey: IDS.link.link,
        propertyAlias: "link",
        scope: "currentElement",
        onMatch: actions("show", "required", "editable", "Choose the link this page points at."),
        onMismatch: actions("hide", "optional", "noChange"),
      },
    ],
  },
};

/** One link, in the shape the Multi URL Picker stores. */
export const A_LINK = [
  {
    icon: "icon-link",
    name: "Example",
    published: true,
    queryString: null,
    target: null,
    trashed: false,
    type: "external",
    unique: null,
    url: "https://example.org/",
    culture: null,
  },
];

export async function provisionLinkContent(backoffice: Backoffice): Promise<void> {
  const existing = await backoffice.api(`${API_ROOT}/document/${IDS.linkContent}`);
  if (existing.status === 200) return;
  await backoffice.api(`${API_ROOT}/document`, {
    method: "POST",
    body: {
      id: IDS.linkContent,
      parent: null,
      documentType: { id: IDS.linkPage },
      template: null,
      values: [],
      variants: [{ culture: null, segment: null, name: "Journey Link Page" }],
    },
  });
}

/** Writes the whole document, so a value left out is a value cleared. */
async function putDocument(
  backoffice: Backoffice,
  id: string,
  documentTypeId: string,
  values: unknown[],
): Promise<ApiResult> {
  const path = `${API_ROOT}/document/${id}`;
  const current = await backoffice.api<Record<string, unknown>>(path);
  const body = { ...current.body } as Record<string, unknown>;
  delete body.id;
  delete body.urls;
  delete body.isTrashed;
  body.documentType = { id: documentTypeId };
  body.template = null;
  body.values = values;
  return backoffice.api(path, { method: "PUT", body });
}

export async function setLinkPageValues(
  backoffice: Backoffice,
  displayLink: boolean,
  link: unknown,
): Promise<ApiResult> {
  return putDocument(backoffice, IDS.linkContent, IDS.linkPage, [
    { editorAlias: "Umbraco.TrueFalse", culture: null, segment: null, alias: "displayLink", value: displayLink },
    { editorAlias: "Umbraco.MultiUrlPicker", culture: null, segment: null, alias: "link", value: link },
  ]);
}

/** The link value the server currently holds, as JSON, so "preserved" can be asserted. */
export async function readLinkValue(backoffice: Backoffice): Promise<string> {
  const current = await backoffice.api<{ values: { alias: string; value: unknown }[] }>(
    `${API_ROOT}/document/${IDS.linkContent}`,
  );
  const value = (current.body?.values ?? []).find((entry) => entry.alias === "link")?.value;
  return JSON.stringify(value ?? null);
}

export async function publishInvariant(backoffice: Backoffice, id: string): Promise<ApiResult> {
  return backoffice.api(`${API_ROOT}/document/${id}/publish`, {
    method: "PUT",
    body: { publishSchedules: [{ culture: null, schedule: null }] },
  });
}

const CARD_KEY = "0a1eb001-0000-4000-8000-000000000001";

/** A one-block value for either block editor, holding a Journey Card. */
export function cardBlockValue(
  kind: "list" | "grid",
  displayLink: boolean,
  link: unknown,
): Record<string, unknown> {
  const item =
    kind === "list"
      ? { contentKey: CARD_KEY, settingsKey: null }
      : {
          contentKey: CARD_KEY,
          settingsKey: null,
          areas: [],
          columnSpan: 12,
          rowSpan: 1,
        };
  return {
    layout: { [kind === "list" ? "Umbraco.BlockList" : "Umbraco.BlockGrid"]: [item] },
    contentData: [
      {
        key: CARD_KEY,
        contentTypeKey: IDS.journeyCard,
        values: [
          { alias: "displayLink", culture: null, segment: null, value: displayLink, editorAlias: "Umbraco.TrueFalse" },
          { alias: "link", culture: null, segment: null, value: link, editorAlias: "Umbraco.MultiUrlPicker" },
          // The card rule requires Link Title alongside Link, so a case meant to publish
          // has to satisfy both targets; a case meant to be blocked leaves them both empty.
          {
            alias: "linkTitle",
            culture: null,
            segment: null,
            value: Array.isArray(link) && link.length > 0 ? "Example" : null,
            editorAlias: "Umbraco.TextBox",
          },
        ],
      },
    ],
    settingsData: [],
    expose: [{ contentKey: CARD_KEY, culture: null, segment: null }],
  };
}

/** Puts one Journey Card into the page's Block List or Block Grid and leaves the rest empty. */
export async function setPageBlock(
  backoffice: Backoffice,
  kind: "list" | "grid",
  displayLink: boolean,
  link: unknown,
): Promise<ApiResult> {
  const alias = kind === "list" ? "cardList" : "cardGrid";
  const editorAlias = kind === "list" ? "Umbraco.BlockList" : "Umbraco.BlockGrid";
  return putDocument(backoffice, IDS.content, IDS.rulesTestPage, [
    { editorAlias: "Umbraco.TrueFalse", culture: "en-US", segment: null, alias: "showDetails", value: false },
    { editorAlias: "Umbraco.TextArea", culture: "en-US", segment: null, alias: "details", value: null },
    { editorAlias, culture: null, segment: null, alias, value: cardBlockValue(kind, displayLink, link) },
  ]);
}

/** Block editors that edit inline, plus a page that uses them. */
export async function provisionInlinePage(backoffice: Backoffice): Promise<void> {
  const blocks = [{ contentElementTypeKey: IDS.journeyCard, label: "Journey Card" }];

  await upsert(backoffice, `${API_ROOT}/data-type`, {
    id: IDS.inlineListDataType,
    name: "Journey Blocks (Inline List)",
    editorAlias: "Umbraco.BlockList",
    editorUiAlias: "Umb.PropertyEditorUi.BlockList",
    parent: null,
    values: [
      { alias: "useInlineEditingAsDefault", value: true },
      { alias: "blocks", value: blocks.map((block) => ({ ...block, inlineEditing: true })) },
    ],
  } as { id: string });

  await upsert(backoffice, `${API_ROOT}/data-type`, {
    id: IDS.inlineGridDataType,
    name: "Journey Blocks (Inline Grid)",
    editorAlias: "Umbraco.BlockGrid",
    editorUiAlias: "Umb.PropertyEditorUi.BlockGrid",
    parent: null,
    values: [
      { alias: "gridColumns", value: 12 },
      {
        alias: "blocks",
        value: blocks.map((block) => ({
          ...block,
          inlineEditing: true,
          allowAtRoot: true,
          allowInAreas: true,
          areas: [],
          columnSpanOptions: [],
        })),
      },
    ],
  } as { id: string });

  await upsert(
    backoffice,
    `${API_ROOT}/document-type`,
    documentType({
      id: IDS.inlinePage,
      alias: "journeyInlinePage",
      name: "Journey Inline Page",
      allowedAsRoot: true,
      containers: [
        { id: IDS.inlineGroup, parent: null, name: "Content", type: "Group", sortOrder: 0 },
      ],
      properties: [
        property(IDS.inline.title, IDS.inlineGroup, "title", "Title", DATA_TYPES.textstring, 0),
        property(
          IDS.inline.cardList,
          IDS.inlineGroup,
          "cardList",
          "Card List",
          IDS.inlineListDataType,
          1,
        ),
        property(
          IDS.inline.cardGrid,
          IDS.inlineGroup,
          "cardGrid",
          "Card Grid",
          IDS.inlineGridDataType,
          2,
        ),
      ],
    }) as { id: string },
  );

  const existing = await backoffice.api(`${API_ROOT}/document/${IDS.inlineContent}`);
  if (existing.status === 200) return;
  await backoffice.api(`${API_ROOT}/document`, {
    method: "POST",
    body: {
      id: IDS.inlineContent,
      parent: null,
      documentType: { id: IDS.inlinePage },
      template: null,
      values: [],
      variants: [{ culture: null, segment: null, name: "Journey Inline Page" }],
    },
  });
}

/** Several Journey Cards in one block value, for the multiple-instances cases. */
export function cardsBlockValue(
  kind: "list" | "grid",
  cards: readonly { key: string; displayLink: boolean }[],
): Record<string, unknown> {
  const layoutKey = kind === "list" ? "Umbraco.BlockList" : "Umbraco.BlockGrid";
  return {
    layout: {
      [layoutKey]: cards.map((card) =>
        kind === "list"
          ? { contentKey: card.key, settingsKey: null }
          : {
              contentKey: card.key,
              settingsKey: null,
              areas: [],
              columnSpan: 12,
              rowSpan: 1,
            },
      ),
    },
    contentData: cards.map((card) => ({
      key: card.key,
      contentTypeKey: IDS.journeyCard,
      values: [
        { alias: "title", culture: null, segment: null, value: `Card ${card.key.slice(0, 8)}`, editorAlias: "Umbraco.TextBox" },
        { alias: "displayLink", culture: null, segment: null, value: card.displayLink, editorAlias: "Umbraco.TrueFalse" },
      ],
    })),
    settingsData: [],
    expose: cards.map((card) => ({ contentKey: card.key, culture: null, segment: null })),
  };
}

export const INLINE_CARDS = [
  { key: "0a1eb101-0000-4000-8000-000000000001", displayLink: false },
  { key: "0a1eb102-0000-4000-8000-000000000002", displayLink: false },
] as const;

/** Puts two Journey Cards into both inline editors of the inline page. */
export async function setInlineBlocks(backoffice: Backoffice): Promise<ApiResult> {
  return putDocument(backoffice, IDS.inlineContent, IDS.inlinePage, [
    {
      editorAlias: "Umbraco.BlockList",
      culture: null,
      segment: null,
      alias: "cardList",
      value: cardsBlockValue("list", [...INLINE_CARDS]),
    },
    {
      editorAlias: "Umbraco.BlockGrid",
      culture: null,
      segment: null,
      alias: "cardGrid",
      value: cardsBlockValue("grid", [...INLINE_CARDS]),
    },
  ]);
}

