namespace UMBFY.Umbraco.Inqivo;

/// <summary>Implementation of stable package identity used in upcoming composer registration.</summary>
public sealed class InqivoModule : IInqivoModule
{
    public string PackageId => InqivoConstants.PackageId;
    public string AliasPrefix => InqivoConstants.AliasPrefix;
    public string StaticAssetsPath => InqivoConstants.StaticAssetsPath;
}
