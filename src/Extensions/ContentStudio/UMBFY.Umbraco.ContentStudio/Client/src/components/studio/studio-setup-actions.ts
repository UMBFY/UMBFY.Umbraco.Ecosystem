export type StudioSetupAction = {
  id: string;
  titleKey: string;
  bodyKey: string;
  href: string;
};

export type StudioSetupInput = {
  selectedSiteRootKey?: string;
  assignedProfile?: { id: string } | undefined;
  aiReady: boolean;
  profilesFailed: boolean;
  aiConnectionsFailed: boolean;
  knowledgeCount?: number;
  knowledgeFailed: boolean;
  hrefFor: (alias: string) => string;
  aliases: {
    business: string;
    connectors: string;
    knowledge: string;
  };
};

/**
 * Recommended setup steps. Failed API loads must not look like "not configured".
 */
export function buildStudioSetupActions(input: StudioSetupInput): StudioSetupAction[] {
  const actions: StudioSetupAction[] = [];

  if (!input.selectedSiteRootKey) {
    actions.push({
      id: "website",
      titleKey: "contentStudio_setupChooseWebsiteTitle",
      bodyKey: "contentStudio_setupChooseWebsiteBody",
      href: input.hrefFor(input.aliases.business),
    });
  }

  if (!input.profilesFailed && !input.assignedProfile) {
    actions.push({
      id: "profile",
      titleKey: "contentStudio_setupProfileTitle",
      bodyKey: "contentStudio_setupProfileBody",
      href: input.hrefFor(input.aliases.business),
    });
  }

  if (!input.aiConnectionsFailed && !input.aiReady) {
    actions.push({
      id: "ai",
      titleKey: "contentStudio_setupAiTitle",
      bodyKey: "contentStudio_setupAiBody",
      href: input.hrefFor(input.aliases.connectors),
    });
  }

  // Only recommend knowledge when we successfully learned the count is empty.
  if (!input.knowledgeFailed && input.assignedProfile && input.knowledgeCount === 0) {
    actions.push({
      id: "knowledge",
      titleKey: "contentStudio_setupKnowledgeTitle",
      bodyKey: "contentStudio_setupKnowledgeBody",
      href: input.hrefFor(input.aliases.knowledge),
    });
  }

  return actions;
}
