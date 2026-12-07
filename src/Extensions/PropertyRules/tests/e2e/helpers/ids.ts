/**
 * Fixed identifiers, so the suite can be re-run against the same host without piling up
 * duplicate schema. Everything the suite creates is namespaced under 0a1e....
 */
export const DATA_TYPES = {
  textstring: "0cc0eba1-9960-42c9-bf9b-60e150b429ae",
  textarea: "c6bac0dd-4ab9-45b1-8e30-e4b619ee5da3",
  trueFalse: "92897bc6-a5f3-4ffe-ae27-f2e7e33dda49",
  multiUrlPicker: "b4e3535a-1753-47e2-8568-602cf8cfee6f",
  mediaPicker: "4309a3ea-0d78-4329-a06c-c80b036af19a",
} as const;

export const IDS = {
  journeyCard: "0a1e0001-0000-4000-8000-000000000001",
  journeySection: "0a1e0004-0000-4000-8000-000000000004",
  blockListDataType: "0a1e0101-0000-4000-8000-000000000001",
  blockGridDataType: "0a1e0102-0000-4000-8000-000000000002",
  sectionCardsDataType: "0a1e0103-0000-4000-8000-000000000003",
  rulesTestPage: "0a1e0005-0000-4000-8000-000000000005",
  cardGroup: "0a1e0003-0000-4000-8000-000000000003",
  sectionGroup: "0a1e0006-0000-4000-8000-000000000006",
  pageGroup: "0a1e0007-0000-4000-8000-000000000007",
  content: "0a1ec001-0000-4000-8000-000000000001",
  cardRule: "0a1ef001-0000-4000-8000-000000000001",
  pageRule: "0a1ef002-0000-4000-8000-000000000002",
  card: {
    title: "0a1e1001-0000-4000-8000-000000000001",
    description: "0a1e1002-0000-4000-8000-000000000002",
    displayLink: "0a1e1003-0000-4000-8000-000000000003",
    link: "0a1e1004-0000-4000-8000-000000000004",
    linkTitle: "0a1e1005-0000-4000-8000-000000000005",
    linkIcon: "0a1e1006-0000-4000-8000-000000000006",
  },
  section: {
    heading: "0a1e2001-0000-4000-8000-000000000001",
    cards: "0a1e2002-0000-4000-8000-000000000002",
  },
  page: {
    title: "0a1e3001-0000-4000-8000-000000000001",
    showDetails: "0a1e3002-0000-4000-8000-000000000002",
    details: "0a1e3003-0000-4000-8000-000000000003",
    cardList: "0a1e3004-0000-4000-8000-000000000004",
    cardGrid: "0a1e3005-0000-4000-8000-000000000005",
  },
} as const;

export const API_ROOT = "/umbraco/management/api/v1";
export const RULES_ROOT = `${API_ROOT}/umbfy/property-rules`;
