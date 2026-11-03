namespace UMBFY.Umbraco.Inqivo;

/// <summary>Small package metadata seam, independently testable before UI registration.</summary>
public interface IInqivoModule
{
    string PackageId { get; }
    string AliasPrefix { get; }
    string StaticAssetsPath { get; }
}
