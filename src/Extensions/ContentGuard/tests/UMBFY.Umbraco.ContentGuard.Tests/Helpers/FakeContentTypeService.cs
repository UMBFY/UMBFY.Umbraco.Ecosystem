using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentGuard.Tests.Helpers;

internal sealed class FakeContentTypeService : IContentTypeService
{
    private readonly Dictionary<string, IContentType> _byAlias = new(StringComparer.OrdinalIgnoreCase);

    public FakeContentTypeService WithElementType(string alias, params (string PropertyAlias, string EditorAlias)[] properties)
    {
        var ct = new FakeContentType(alias, properties);
        _byAlias[alias] = ct;
        return this;
    }

    public IContentType? Get(string alias) =>
        _byAlias.TryGetValue(alias, out var ct) ? ct : null;

    // Unused members - required by interface
    public IContentType? Get(int id) => null;
    public IContentType? Get(Guid key) => null;
    public IEnumerable<IContentType> GetAll(params int[] ids) => [];
    public IEnumerable<IContentType> GetAll(IEnumerable<Guid>? ids) => [];
    public IEnumerable<IContentType> GetChildren(int id) => [];
    public IEnumerable<IContentType> GetChildren(Guid id) => [];
    public bool HasChildren(int id) => false;
    public bool HasChildren(Guid id) => false;
    public void Save(IContentType contentType, int userId = -1) { }
    public void Save(IEnumerable<IContentType> contentTypes, int userId = -1) { }
    public void Delete(IContentType contentType, int userId = -1) { }
    public void Delete(IEnumerable<IContentType> contentTypes, int userId = -1) { }
    public IEnumerable<IContentType> GetByQuery(Umbraco.Cms.Core.Persistence.Querying.IQuery<IContentType> query) => [];
    public IEnumerable<IContentType> GetAllElementTypes(params int[] ids) => [];
    public Attempt<OperationResult<OperationResultType, EntityContainer>?> CreateContainer(int parentId, Guid key, string name, int userId = -1) => Attempt<OperationResult<OperationResultType, EntityContainer>?>.Fail();
    public Attempt<OperationResult?> SaveContainer(EntityContainer container, int userId = -1) => Attempt<OperationResult?>.Fail();
    public EntityContainer? GetContainer(int containerId) => null;
    public EntityContainer? GetContainer(Guid containerId) => null;
    public IEnumerable<EntityContainer> GetContainers(string name, int level) => [];
    public IEnumerable<EntityContainer> GetContainers(IContentType contentType) => [];
    public Attempt<OperationResult?> DeleteContainer(int containerId, int userId = -1) => Attempt<OperationResult?>.Fail();
    public Attempt<OperationResult<OperationResultType, EntityContainer>?> RenameContainer(int id, string name, int userId = -1) => Attempt<OperationResult<OperationResultType, EntityContainer>?>.Fail();
    public Attempt<string?> GetSafeAlias(string alias) => Attempt<string?>.Fail();
    public IContentType Copy(IContentType original, string alias, string name, int parentId = -1) => original;
    public IContentType Copy(IContentType original, string alias, string name, IContentType parent) => original;
    public int Count() => 0;
    public bool HasContentNodes(int id) => false;
    public IEnumerable<IContentType> GetComposedOf(int id) => [];
    public IEnumerable<IContentType> GetDescendants(int id, bool andSelf) => [];
}
