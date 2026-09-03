using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Engine;

public interface IDependencyEngine
{
    DependencyResult AnalyzeContent(IContent content);

    DependencyResult Analyze(DependencyScanRequest request);
}
