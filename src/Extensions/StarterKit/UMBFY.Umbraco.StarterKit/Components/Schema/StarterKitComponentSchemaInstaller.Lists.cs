using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// 0.93 Icon List, Countdown and Schedule: new optional fields (additive), the icon style, timer units and
/// end-of-countdown choices, and session location, link and tag.
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    internal const string IconListButtonsHelp = "Under the items (beside them in Side by Side), e.g. \"See all features\".";
    internal const string IconStyleHelp = "Plain icons (default), or each icon in a tinted circle or square. Checklist and Chips keep their own look.";
    internal const string CountdownButtonsHelp = "Under the timer (beside it in Banner and Side by Side), e.g. \"Get your ticket\".";
    internal const string ScheduleButtonsHelp = "Under the sessions, e.g. \"Register now\".";

    internal const string CountdownUnitsHelp =
        "Which units the timer shows. The largest holds all the time above it (e.g. Days only: 12 days).";

    // A label must not contain a comma: the Choice editor splits the list on commas, so "Days, hours, …" became
    // extra options that stored "hours" or "minutes and seconds" and rendered as All.
    internal const string CountdownUnitItems =
        "all|Days to seconds,no-seconds|Days to minutes,days-hours|Days and hours,days|Days only";

    internal const string CountdownEndHelp =
        "At the target moment: show the Expired message (default; zeros when there is none), hide the whole block, or keep showing zeros.";

    internal const string CountdownEndItems = "message|Show the Expired message,hide|Hide the block,zeros|Show zeros";

    private async Task EnsureListFieldsAsync(
        StarterKitDataTypeSet dts,
        IDataType buttonGroup,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        if (_contentTypes.Get(ComponentSchemaAliases.IconListContentKey) is { } iconList)
        {
            await EnsureMissingPropertiesAsync(iconList, [Prop("buttons", "Buttons", buttonGroup, "content", "Content", 2, IconListButtonsHelp)], cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.IconListSettingsKey) is { } iconListSettings)
        {
            IDataType iconStyle = await _siteDataTypes.EnsureDropdownAsync(
                    SiteBuilderAliases.IconStyleDataTypeKey, "UMBFY - Icon Style", SchemaFolderCatalog.DtThemeAppearanceKey,
                    IconListLayout.IconStyles, PropertyEditorCatalog.VisualChoice, reconcile: true, created, skipped, cancellationToken, visual: "icon-style")
                .ConfigureAwait(false);
            await EnsureMissingPropertiesAsync(iconListSettings, [Prop("iconStyle", "Icon Style", iconStyle, "appearance", "Design", 6, IconStyleHelp)], cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.CountdownContentKey) is { } countdown)
        {
            IDataType units = await ChoiceAsync(
                    SiteBuilderAliases.CountdownUnitsDataTypeKey, "UMBFY - Countdown Units", SchemaFolderCatalog.DtContentKey, CountdownUnitItems, false, created, skipped, cancellationToken)
                .ConfigureAwait(false);
            IDataType ended = await ChoiceAsync(
                    SiteBuilderAliases.CountdownEndDataTypeKey, "UMBFY - Countdown End", SchemaFolderCatalog.DtContentKey, CountdownEndItems, false, created, skipped, cancellationToken)
                .ConfigureAwait(false);
            await EnsureMissingPropertiesAsync(
                    countdown,
                    [
                        Prop("units", "Units", units, "content", "Content", 3, CountdownUnitsHelp),
                        Prop("whenEnded", "When It Ends", ended, "content", "Content", 4, CountdownEndHelp),
                        Prop("buttons", "Buttons", buttonGroup, "content", "Content", 9, CountdownButtonsHelp),
                    ],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.ScheduleContentKey) is { } schedule)
        {
            await EnsureMissingPropertiesAsync(schedule, [Prop("buttons", "Buttons", buttonGroup, "content", "Content", 2, ScheduleButtonsHelp)], cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.ScheduleSessionKey) is { } session)
        {
            await EnsureMissingPropertiesAsync(
                    session,
                    [
                        Prop("tag", "Tag", dts.TextBox, "content", "Content", 6, "Optional track or type, e.g. \"Workshop\" or \"Keynote\". Shown as a badge above the title."),
                        Prop("location", "Location", dts.TextBox, "content", "Content", 7, "Optional room or place, e.g. \"Main hall\"."),
                        Prop("link", "Link", dts.SingleLink, "content", "Content", 8, "Optional page with more about the session. The title links to it."),
                    ],
                    cancellationToken)
                .ConfigureAwait(false);
        }
    }
}
