namespace UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

public sealed class ComponentIntelligenceForbiddenException : Exception
{
    public ComponentIntelligenceForbiddenException(string message)
        : base(message)
    {
    }
}

public sealed class ComponentIntelligenceValidationException : Exception
{
    public ComponentIntelligenceValidationException(string message)
        : base(message)
    {
    }
}

public sealed class ComponentIntelligenceConcurrencyException : Exception
{
    public ComponentIntelligenceConcurrencyException(string message)
        : base(message)
    {
    }
}
