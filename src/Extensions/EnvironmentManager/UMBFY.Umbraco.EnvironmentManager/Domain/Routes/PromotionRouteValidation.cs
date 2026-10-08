namespace UMBFY.Umbraco.EnvironmentManager.Domain.Routes;

public enum PromotionRouteValidationStatus
{
    Allowed = 0,
    DeniedSelfPromotion = 1,
    DeniedNoRoute = 2,
    AllowedWithWarning = 3,
}

/// <summary>
/// Route validation for planning/execution.
/// Zero configured routes → allow any non-self (backwards compatible).
/// Routes exist → warn when pair is not configured; deny self-promotion always.
/// </summary>
public sealed class PromotionRouteValidation
{
    public PromotionRouteValidation(
        PromotionRouteValidationStatus status,
        string message,
        bool isAllowed)
    {
        Status = status;
        Message = message ?? string.Empty;
        IsAllowed = isAllowed;
    }

    public PromotionRouteValidationStatus Status { get; }
    public string Message { get; }
    public bool IsAllowed { get; }

    public static PromotionRouteValidation Allowed() =>
        new(PromotionRouteValidationStatus.Allowed, "Route permitted.", isAllowed: true);

    public static PromotionRouteValidation AllowedBackwardsCompat() =>
        new(
            PromotionRouteValidationStatus.Allowed,
            "No promotion routes configured; any non-self pair is permitted.",
            isAllowed: true);

    public static PromotionRouteValidation SelfPromotionDenied() =>
        new(
            PromotionRouteValidationStatus.DeniedSelfPromotion,
            "Self-promotion is not allowed (source and target must differ).",
            isAllowed: false);

    public static PromotionRouteValidation NoRouteConfigured() =>
        new(
            PromotionRouteValidationStatus.AllowedWithWarning,
            "No enabled promotion route is configured for this source/target pair.",
            isAllowed: true);
}
