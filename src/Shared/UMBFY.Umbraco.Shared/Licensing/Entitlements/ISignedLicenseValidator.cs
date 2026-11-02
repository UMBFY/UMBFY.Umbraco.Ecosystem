namespace UMBFY.Umbraco.Shared.Licensing.Entitlements;

public interface ISignedLicenseValidator
{
    SignedLicenseValidationResult Validate(
        string envelopeJsonOrCompact,
        string expectedProductId,
        DateTimeOffset utcNow);
}

public sealed class SignedLicenseValidationResult
{
    public bool IsValid { get; init; }
    public SignedLicensePayload? Payload { get; init; }
    public string? Error { get; init; }

    public static SignedLicenseValidationResult Ok(SignedLicensePayload payload) =>
        new() { IsValid = true, Payload = payload };

    public static SignedLicenseValidationResult Fail(string error) =>
        new() { IsValid = false, Error = error };
}
