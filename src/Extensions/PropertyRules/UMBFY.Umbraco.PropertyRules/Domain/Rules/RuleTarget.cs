using UMBFY.Umbraco.PropertyRules.Domain.Actions;
using UMBFY.Umbraco.PropertyRules.Internal;

namespace UMBFY.Umbraco.PropertyRules.Domain.Rules;

/// <summary>One target property of a rule, with its match and mismatch action sets.</summary>
public sealed record RuleTarget
{
    /// <summary>Creates a rule target.</summary>
    public RuleTarget(
        PropertyReference property,
        PropertyActionSet? onMatch = null,
        PropertyActionSet? onMismatch = null)
    {
        Property = Guard.NotNull(property);
        OnMatch = onMatch ?? PropertyActionSet.None;
        OnMismatch = onMismatch ?? PropertyActionSet.None;
    }

    /// <summary>The property this target affects.</summary>
    public PropertyReference Property { get; }

    /// <summary>Applied when the rule's condition matches.</summary>
    public PropertyActionSet OnMatch { get; }

    /// <summary>Applied when the rule's condition does not match.</summary>
    public PropertyActionSet OnMismatch { get; }
}
