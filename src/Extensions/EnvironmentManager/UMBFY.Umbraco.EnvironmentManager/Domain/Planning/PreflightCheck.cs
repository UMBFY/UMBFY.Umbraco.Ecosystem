using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

public sealed class PreflightCheck
{
    public PreflightCheck(string code, string name, PreflightStatus status, string detail)
    {
        Code = Ensure.NotEmpty(code, nameof(code));
        Name = Ensure.NotEmpty(name, nameof(name));
        Status = status;
        Detail = Ensure.NotEmpty(detail, nameof(detail));
    }

    public string Code { get; }
    public string Name { get; }
    public PreflightStatus Status { get; }
    public string Detail { get; }
}
