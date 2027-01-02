namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Stable Umbraco Element Type / Document Type aliases for SK-05/SK-06.
/// Distinct from UMBFY component ids.
/// </summary>
public static class ComponentSchemaAliases
{
    // SK-05
    public const string TextSectionContent = "umbfyTextSection";
    public const string TextSectionSettings = "umbfyTextSectionSettings";
    public const string Button = "umbfyButton";
    public const string ButtonGroup = "umbfyButtonGroup";

    // SK-06
    public const string HeroContent = "umbfyHero";
    public const string HeroSliderContent = "umbfyHeroSlider";
    public const string HeroSliderSettings = "umbfyHeroSliderSettings";
    public const string HeroSettings = "umbfyHeroSettings";
    public const string HeaderSettings = "umbfyHeaderSettings";
    public const string FooterSettings = "umbfyFooterSettings";
    public const string Branding = "umbfyBranding";
    public const string ColumnsSettings = "umbfyColumnsSettings";
    public const string SocialLink = "umbfySocialLink";
    public const string Breadcrumbs = "umbfyBreadcrumbs";
    public const string SiteSettings = "umbfySiteSettings";

    public const string DemoDocumentType = "umbfySk05DemoPage";
    public const string DemoSk06DocumentType = "umbfySk06DemoPage";
    public const string DemoBlockGridProperty = "umbfyBlocks";
    public const string DemoBlockGridDataType = "UMBFY Starter Kit Block Grid";
    public const string ButtonGroupDataType = "UMBFY - Button Group";

    /// <summary>Umbraco 14+ Block Grid property editor UI alias required on data types.</summary>
    public const string BlockGridPropertyEditorUiAlias = "Umb.PropertyEditorUi.BlockGrid";

    // SK-07 marketing content / settings
    public const string FeatureItem = "umbfyFeatureItem";
    public const string FeatureGridContent = "umbfyFeatureGrid";
    public const string FeatureGridSettings = "umbfyFeatureGridSettings";
    public const string CardItem = "umbfyCardItem";
    public const string CardGridContent = "umbfyCardGrid";
    public const string CardGridSettings = "umbfyCardGridSettings";
    public const string ContentMediaContent = "umbfyContentMedia";
    public const string ContentMediaSettings = "umbfyContentMediaSettings";
    public const string CtaBannerContent = "umbfyCtaBanner";
    public const string CtaBannerSettings = "umbfyCtaBannerSettings";
    public const string FaqItem = "umbfyFaqItem";
    public const string FaqContent = "umbfyFaq";
    public const string FaqSettings = "umbfyFaqSettings";
    public const string TestimonialItem = "umbfyTestimonialItem";
    public const string TestimonialsContent = "umbfyTestimonials";
    public const string TestimonialsSettings = "umbfyTestimonialsSettings";
    public const string StatisticItem = "umbfyStatisticItem";
    public const string StatisticsContent = "umbfyStatistics";
    public const string StatisticsSettings = "umbfyStatisticsSettings";
    public const string LogoItem = "umbfyLogoItem";
    public const string LogoCloudContent = "umbfyLogoCloud";
    public const string LogoCloudSettings = "umbfyLogoCloudSettings";
    public const string PricingPlan = "umbfyPricingPlan";
    public const string PricingContent = "umbfyPricing";
    public const string PricingSettings = "umbfyPricingSettings";
    public const string GalleryItem = "umbfyGalleryItem";
    public const string ImageGalleryContent = "umbfyImageGallery";
    public const string ImageGallerySettings = "umbfyImageGallerySettings";
    public const string IconListContent = "umbfyIconList";
    public const string IconListSettings = "umbfyIconListSettings";
    public const string RelatedContent = "umbfyRelatedContent";
    public const string RelatedContentSettings = "umbfyRelatedContentSettings";
    public const string VideoEmbedContent = "umbfyVideoEmbed";
    public const string VideoEmbedSettings = "umbfyVideoEmbedSettings";
    public const string TabItem = "umbfyTabItem";
    public const string TabsContent = "umbfyTabs";
    public const string TabsSettings = "umbfyTabsSettings";
    public const string TeamMember = "umbfyTeamMember";
    public const string TeamContent = "umbfyTeam";
    public const string TeamSettings = "umbfyTeamSettings";
    public const string StepItem = "umbfyStepItem";
    public const string ProcessContent = "umbfyProcess";
    public const string ProcessSettings = "umbfyProcessSettings";
    public const string CountdownContent = "umbfyCountdown";
    public const string CountdownSettings = "umbfyCountdownSettings";
    public const string InqivoFormContent = "umbfyInqivoForm";
    public const string InqivoFormSettings = "umbfyInqivoFormSettings";
    public const string InqivoFormProperty = "inqivoForm";
    public const string MapContent = "umbfyMap";
    public const string MapSettings = "umbfyMapSettings";
    public const string EmbedContent = "umbfyEmbed";
    public const string EmbedSettings = "umbfyEmbedSettings";
    public const string CodeContent = "umbfyCodeBlock";
    public const string CodeSettings = "umbfyCodeBlockSettings";
    public const string ScheduleSession = "umbfyScheduleSession";
    public const string ScheduleContent = "umbfySchedule";
    public const string ScheduleSettings = "umbfyScheduleSettings";
    public const string CaseStudyItem = "umbfyCaseStudyItem";
    public const string CaseStudyContent = "umbfyCaseStudy";
    public const string CaseStudySettings = "umbfyCaseStudySettings";
    public const string InstagramFeedContent = "umbfyInstagramFeed";
    public const string InstagramFeedSettings = "umbfyInstagramFeedSettings";
    public const string HtmlEmbedContent = "umbfyHtmlEmbed";
    public const string HtmlEmbedSettings = "umbfyHtmlEmbedSettings";
    public const string SiteMapContent = "umbfySiteMap";
    public const string SiteMapSettings = "umbfySiteMapSettings";
    public const string InstagramManualPost = "umbfyInstagramManualPost";
    public const string DemoSk07DocumentType = "umbfySk07DemoPage";

    public const string SchemaInstallerVersion = "starter-kit-component-schema-v40";

    // Element compositions (shared Block Grid fields — aliases stay stable for content JSON)
    public const string BlockHeadingComposition = "umbfyBlockHeading";
    public const string BlockActionsComposition = "umbfyBlockActions";
    public const string BlockChromeComposition = "umbfyBlockChrome";

    /// <summary>0.104 (#435): the optional closing block (heading, description, buttons) under a section.</summary>
    public const string BlockOutroComposition = "umbfyBlockOutro";

    /// <summary>0.104 (#435): the intro's own switch, separate from the heading it hides.</summary>
    public const string BlockIntroComposition = "umbfyBlockIntro";

    /// <summary>
    /// 0.105: the intro's text under the heading (<c>description</c>), shared by every section that has one, so the
    /// intro's switch, heading and text all come from compositions and sit together in the Intro group.
    /// </summary>
    public const string BlockIntroTextComposition = "umbfyBlockIntroText";

    /// <summary>0.104 (#435): the shared accessible-label field for items that carry a link.</summary>
    public const string ItemAccessibilityComposition = "umbfyItemAccessibility";

    /// <summary>The accessible label alias, the same one the Button element has used since the link editor shipped.</summary>
    public const string AccessibleLabelAlias = "accessibleLabel";

    /// <summary>
    /// 0.104 (#435): the intro and outro property aliases. The intro reuses each block's own
    /// <c>heading</c>, <c>description</c> and <c>buttons</c> so no second owner of the heading appears in Content;
    /// only its independent show flag is new. The outro owns its own four aliases.
    /// </summary>
    public const string ShowIntroAlias = "showIntro";

    public const string ShowOutroAlias = "showOutro";

    public const string OutroHeadingAlias = "outroHeading";

    public const string OutroDescriptionAlias = "outroDescription";

    public const string OutroButtonsAlias = "outroButtons";

    public static readonly Guid TextSectionContentKey = Guid.Parse("a1000001-0005-4000-8000-000000000001");
    public static readonly Guid TextSectionSettingsKey = Guid.Parse("a1000001-0005-4000-8000-000000000002");
    public static readonly Guid ButtonElementKey = Guid.Parse("a1000001-0005-4000-8000-000000000003");
    public static readonly Guid DemoDocumentTypeKey = Guid.Parse("a1000001-0005-4000-8000-000000000010");
    public static readonly Guid DemoBlockGridDataTypeKey = Guid.Parse("a1000001-0005-4000-8000-000000000020");

    public static readonly Guid HeroContentKey = Guid.Parse("a1000001-0006-4000-8000-000000000001");
    public static readonly Guid HeroSettingsKey = Guid.Parse("a1000001-0006-4000-8000-000000000002");
    public static readonly Guid HeroSliderContentKey = Guid.Parse("a1000001-0006-4000-8000-0000000000e1");
    public static readonly Guid HeroSliderSettingsKey = Guid.Parse("a1000001-0006-4000-8000-0000000000e2");
    public static readonly Guid HeaderSettingsKey = Guid.Parse("a1000001-0006-4000-8000-000000000003");
    public static readonly Guid FooterSettingsKey = Guid.Parse("a1000001-0006-4000-8000-000000000004");
    public static readonly Guid ColumnsSettingsKey = Guid.Parse("a1000001-0006-4000-8000-000000000005");
    public static readonly Guid SocialLinkKey = Guid.Parse("a1000001-0006-4000-8000-000000000006");
    public static readonly Guid ButtonGroupDataTypeKey = Guid.Parse("a1000001-0006-4000-8000-000000000020");
    public static readonly Guid DemoSk06DocumentTypeKey = Guid.Parse("a1000001-0006-4000-8000-000000000010");
    public static readonly Guid SiteSettingsKey = Guid.Parse("a1000001-0006-4000-8000-000000000030");

    // SK-07 keys
    public static readonly Guid FeatureItemKey = Guid.Parse("a1000001-0007-4000-8000-000000000001");
    public static readonly Guid FeatureGridContentKey = Guid.Parse("a1000001-0007-4000-8000-000000000002");
    public static readonly Guid FeatureGridSettingsKey = Guid.Parse("a1000001-0007-4000-8000-000000000003");
    public static readonly Guid CardItemKey = Guid.Parse("a1000001-0007-4000-8000-000000000004");
    public static readonly Guid CardGridContentKey = Guid.Parse("a1000001-0007-4000-8000-000000000005");
    public static readonly Guid CardGridSettingsKey = Guid.Parse("a1000001-0007-4000-8000-000000000006");
    public static readonly Guid ContentMediaContentKey = Guid.Parse("a1000001-0007-4000-8000-000000000007");
    public static readonly Guid ContentMediaSettingsKey = Guid.Parse("a1000001-0007-4000-8000-000000000008");
    public static readonly Guid CtaBannerContentKey = Guid.Parse("a1000001-0007-4000-8000-000000000009");
    public static readonly Guid CtaBannerSettingsKey = Guid.Parse("a1000001-0007-4000-8000-00000000000a");
    public static readonly Guid FaqItemKey = Guid.Parse("a1000001-0007-4000-8000-00000000000b");
    public static readonly Guid FaqContentKey = Guid.Parse("a1000001-0007-4000-8000-00000000000c");
    public static readonly Guid FaqSettingsKey = Guid.Parse("a1000001-0007-4000-8000-00000000000d");
    public static readonly Guid TestimonialItemKey = Guid.Parse("a1000001-0007-4000-8000-00000000000e");
    public static readonly Guid TestimonialsContentKey = Guid.Parse("a1000001-0007-4000-8000-00000000000f");
    public static readonly Guid TestimonialsSettingsKey = Guid.Parse("a1000001-0007-4000-8000-000000000010");
    public static readonly Guid StatisticItemKey = Guid.Parse("a1000001-0007-4000-8000-000000000011");
    public static readonly Guid StatisticsContentKey = Guid.Parse("a1000001-0007-4000-8000-000000000012");
    public static readonly Guid StatisticsSettingsKey = Guid.Parse("a1000001-0007-4000-8000-000000000013");
    public static readonly Guid LogoItemKey = Guid.Parse("a1000001-0007-4000-8000-000000000014");
    public static readonly Guid LogoCloudContentKey = Guid.Parse("a1000001-0007-4000-8000-000000000015");
    public static readonly Guid LogoCloudSettingsKey = Guid.Parse("a1000001-0007-4000-8000-000000000016");
    public static readonly Guid PricingPlanKey = Guid.Parse("a1000001-0007-4000-8000-000000000017");
    public static readonly Guid PricingContentKey = Guid.Parse("a1000001-0007-4000-8000-000000000018");
    public static readonly Guid PricingSettingsKey = Guid.Parse("a1000001-0007-4000-8000-000000000019");
    public static readonly Guid GalleryItemKey = Guid.Parse("a1000001-0007-4000-8000-00000000001a");
    public static readonly Guid ImageGalleryContentKey = Guid.Parse("a1000001-0007-4000-8000-00000000001b");
    public static readonly Guid ImageGallerySettingsKey = Guid.Parse("a1000001-0007-4000-8000-00000000001c");
    public static readonly Guid IconListContentKey = Guid.Parse("a1000001-0007-4000-8000-00000000001d");
    public static readonly Guid IconListSettingsKey = Guid.Parse("a1000001-0007-4000-8000-00000000001e");
    public static readonly Guid RelatedContentKey = Guid.Parse("a1000001-0007-4000-8000-00000000001f");
    public static readonly Guid RelatedContentSettingsKey = Guid.Parse("a1000001-0007-4000-8000-000000000020");
    public static readonly Guid VideoEmbedContentKey = Guid.Parse("a1000001-0007-4000-8000-000000000021");
    public static readonly Guid VideoEmbedSettingsKey = Guid.Parse("a1000001-0007-4000-8000-000000000022");
    public static readonly Guid TabItemKey = Guid.Parse("a1000001-0007-4000-8000-000000000023");
    public static readonly Guid TabsContentKey = Guid.Parse("a1000001-0007-4000-8000-000000000024");
    public static readonly Guid TabsSettingsKey = Guid.Parse("a1000001-0007-4000-8000-000000000025");
    public static readonly Guid TeamMemberKey = Guid.Parse("a1000001-0007-4000-8000-000000000026");
    public static readonly Guid TeamContentKey = Guid.Parse("a1000001-0007-4000-8000-000000000027");
    public static readonly Guid TeamSettingsKey = Guid.Parse("a1000001-0007-4000-8000-000000000028");
    public static readonly Guid StepItemKey = Guid.Parse("a1000001-0007-4000-8000-000000000029");
    public static readonly Guid ProcessContentKey = Guid.Parse("a1000001-0007-4000-8000-00000000002a");
    public static readonly Guid ProcessSettingsKey = Guid.Parse("a1000001-0007-4000-8000-00000000002b");
    public static readonly Guid CountdownContentKey = Guid.Parse("a1000001-0007-4000-8000-00000000002c");
    public static readonly Guid CountdownSettingsKey = Guid.Parse("a1000001-0007-4000-8000-00000000002d");

    // 0.96 Map & Location.
    public static readonly Guid InqivoFormContentKey = Guid.Parse("a1000001-0007-4000-8000-000000000054");
    public static readonly Guid InqivoFormSettingsKey = Guid.Parse("a1000001-0007-4000-8000-000000000055");
    public static readonly Guid InqivoFormPickerKey = Guid.Parse("63780c56-7d8d-417f-a82c-a5740481a9dd");

    public static readonly Guid MapContentKey = Guid.Parse("a1000001-0007-4000-8000-000000000043");
    public static readonly Guid MapSettingsKey = Guid.Parse("a1000001-0007-4000-8000-000000000044");

    // 0.97 Safe Embed and Code Block.
    public static readonly Guid EmbedContentKey = Guid.Parse("a1000001-0007-4000-8000-000000000045");
    public static readonly Guid EmbedSettingsKey = Guid.Parse("a1000001-0007-4000-8000-000000000046");
    public static readonly Guid CodeContentKey = Guid.Parse("a1000001-0007-4000-8000-000000000047");
    public static readonly Guid CodeSettingsKey = Guid.Parse("a1000001-0007-4000-8000-000000000048");
    public static readonly Guid ScheduleSessionKey = Guid.Parse("a1000001-0007-4000-8000-00000000002e");
    public static readonly Guid ScheduleContentKey = Guid.Parse("a1000001-0007-4000-8000-00000000002f");
    public static readonly Guid DemoSk07DocumentTypeKey = Guid.Parse("a1000001-0007-4000-8000-000000000030");
    public static readonly Guid ScheduleSettingsKey = Guid.Parse("a1000001-0007-4000-8000-000000000031");
    public static readonly Guid CaseStudyItemKey = Guid.Parse("a1000001-0007-4000-8000-000000000032");
    public static readonly Guid CaseStudyContentKey = Guid.Parse("a1000001-0007-4000-8000-000000000033");
    public static readonly Guid CaseStudySettingsKey = Guid.Parse("a1000001-0007-4000-8000-000000000034");
    public static readonly Guid InstagramFeedContentKey = Guid.Parse("a1000001-0007-4000-8000-000000000049");
    public static readonly Guid InstagramFeedSettingsKey = Guid.Parse("a1000001-0007-4000-8000-00000000004a");
    public static readonly Guid InstagramManualPostKey = Guid.Parse("a1000001-0007-4000-8000-00000000004b");
    public static readonly Guid HtmlEmbedContentKey = Guid.Parse("a1000001-0007-4000-8000-00000000004c");
    public static readonly Guid HtmlEmbedSettingsKey = Guid.Parse("a1000001-0007-4000-8000-00000000004d");
    public static readonly Guid SiteMapContentKey = Guid.Parse("a1000001-0007-4000-8000-00000000004e");
    public static readonly Guid SiteMapSettingsKey = Guid.Parse("a1000001-0007-4000-8000-00000000004f");

    public static readonly Guid BlockHeadingCompositionKey = Guid.Parse("a1000001-0007-4000-8000-000000000040");
    public static readonly Guid BlockActionsCompositionKey = Guid.Parse("a1000001-0007-4000-8000-000000000041");
    public static readonly Guid BlockChromeCompositionKey = Guid.Parse("a1000001-0007-4000-8000-000000000042");
    public static readonly Guid BlockOutroCompositionKey = Guid.Parse("a1000001-0007-4000-8000-000000000050");
    public static readonly Guid BlockIntroCompositionKey = Guid.Parse("a1000001-0007-4000-8000-000000000051");
    public static readonly Guid BlockIntroTextCompositionKey = Guid.Parse("a1000001-0007-4000-8000-000000000053");
    public static readonly Guid ItemAccessibilityCompositionKey = Guid.Parse("a1000001-0007-4000-8000-000000000052");
}
