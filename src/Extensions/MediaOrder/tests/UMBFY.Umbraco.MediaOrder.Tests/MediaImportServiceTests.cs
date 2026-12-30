using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.Authorization;
using UMBFY.Umbraco.MediaOrder.Import;
using UMBFY.Umbraco.MediaOrder.Models;
using UMBFY.Umbraco.MediaOrder.Persistence;
using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using UMBFY.Umbraco.MediaOrder.Services;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.ContentEditing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Xunit;

namespace UMBFY.Umbraco.MediaOrder.Tests;

/// <summary>Authorization, ownership and idempotency rules of Smart Folder Import (server side, no database).</summary>
public sealed class MediaImportServiceTests
{
    private static readonly Guid FolderType = Guid.NewGuid();
    private static readonly Guid ImageType = Guid.NewGuid();
    private static readonly ImportNode Allowed = new(Guid.NewGuid(), "Allowed", "-1,10", FolderType, IsFolder: true);
    private static readonly ImportNode Outside = new(Guid.NewGuid(), "Outside", "-1,20", FolderType, IsFolder: true);
    private static readonly ImportNode Picture = new(Guid.NewGuid(), "photo", "-1,10,11", ImageType, IsFolder: false);
    private static readonly ImportNode AllowedToo = new(Guid.NewGuid(), "A press folder", "-1,30", FolderType, IsFolder: true);

    // ----- fakes -----------------------------------------------------------------------------------------------

    /// <summary>Interface fake whose members are answered by a handler; unhandled members throw.</summary>
    public class Fake<T> : DispatchProxy
    {
        public Func<MethodInfo, object?[]?, object?>? Handler { get; set; }

        public static T Create(Func<MethodInfo, object?[]?, object?> handler)
        {
            T proxy = DispatchProxy.Create<T, Fake<T>>();
            ((Fake<T>)(object)proxy!).Handler = handler;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            Handler!(targetMethod!, args) ?? (targetMethod!.ReturnType == typeof(void)
                ? null
                : throw new NotSupportedException(targetMethod.Name));
    }

    private sealed class MemoryImportStore : IMediaImportStore
    {
        public List<MediaImportDto> Operations { get; } = [];
        public List<MediaImportItemDto> Items { get; } = [];
        public int Creates { get; private set; }

        public Task<MediaImportDto?> GetAsync(Guid operationKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(Operations.FirstOrDefault(o => o.OperationKey == operationKey));

        public Task<(MediaImportDto Operation, bool Created)> CreateAsync(MediaImportDto operation, IReadOnlyCollection<MediaImportItemDto> items, CancellationToken cancellationToken = default)
        {
            MediaImportDto? existing = Operations.FirstOrDefault(o => o.OperationKey == operation.OperationKey);
            if (existing is not null)
                return Task.FromResult((existing, false));
            Creates++;
            Operations.Add(operation);
            foreach (MediaImportItemDto item in items)
            {
                item.OperationKey = operation.OperationKey;
                Items.Add(item);
            }

            return Task.FromResult((operation, true));
        }

        public Task<IReadOnlyList<MediaImportItemDto>> ListItemsAsync(Guid operationKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MediaImportItemDto>>(Items.Where(i => i.OperationKey == operationKey).ToList());

        public Task<MediaImportItemDto?> GetItemAsync(Guid operationKey, string clientItemId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(i => i.OperationKey == operationKey && i.ClientItemId == clientItemId));

        public Task UpdateItemAsync(MediaImportItemDto item, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task UpdateAsync(MediaImportDto operation, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<MediaImportDto>> ListRecentAsync(Guid userKey, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MediaImportDto>>(Operations.Where(o => o.InitiatedBy == userKey).ToList());

        public Task<bool> HasRunningImportAsync(DateTime sinceUtc, CancellationToken cancellationToken = default) =>
            Task.FromResult(Operations.Any(o => o.Status == MediaImportStatus.Running));
    }

    private sealed class Tree : IMediaImportTreeReader
    {
        public Task<ImportNode?> GetNodeAsync(Guid key, CancellationToken cancellationToken) =>
            Task.FromResult(new[] { Allowed, Outside, Picture, AllowedToo }.FirstOrDefault(n => n.Key == key));

        public Task<IReadOnlyList<ImportNode>> GetChildrenAsync(Guid? parentKey, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ImportNode>>([]);

        public Task<ImportMediaType?> GetFolderTypeAsync(Guid? parentTypeKey, CancellationToken cancellationToken) =>
            Task.FromResult<ImportMediaType?>(new ImportMediaType(FolderType, "Folder", "Folder"));

        public Task<ImportMediaType?> GetFileTypeAsync(Guid? parentTypeKey, string extension, CancellationToken cancellationToken) =>
            Task.FromResult<ImportMediaType?>(new ImportMediaType(ImageType, "Image", "Image"));
    }

    private sealed class Policy : IMediaUploadPolicy
    {
        public string GetExtension(string? fileName) => Path.GetExtension(fileName ?? string.Empty).TrimStart('.').ToLowerInvariant();

        public bool IsExtensionAllowed(string extension) => extension is "jpg" or "png";

        public Task<IReadOnlyList<IMediaType>> GetMediaTypesForExtensionAsync(string extension) =>
            Task.FromResult<IReadOnlyList<IMediaType>>([]);
    }

    private sealed class Monitor(MediaOrderOptions value) : IOptionsMonitor<MediaOrderOptions>
    {
        public MediaOrderOptions CurrentValue { get; } = value;

        public MediaOrderOptions Get(string? name) => CurrentValue;

        public IDisposable? OnChange(Action<MediaOrderOptions, string?> listener) => null;
    }

    private sealed class Harness
    {
        public MemoryImportStore Store { get; } = new();
        public List<MediaCreateModel> CreateCalls { get; } = [];
        public Func<MediaCreateModel, Attempt<MediaCreateResult, ContentEditingOperationStatus>> OnCreate { get; set; } =
            m => Attempt.FailWithStatus(ContentEditingOperationStatus.DuplicateKey, new MediaCreateResult());
        public Dictionary<string, int> KnownHashes { get; } = new(StringComparer.OrdinalIgnoreCase);
        public MediaOrderOptions Options { get; } = new();
        public MediaAccessScope Scope { get; set; } = MediaAccessScope.All;
        public IReadOnlyList<Guid> StartNodeKeys { get; set; } = [];

        public MediaImportService Service()
        {
            IMediaEditingService editing = Fake<IMediaEditingService>.Create((m, a) =>
            {
                if (m.Name != nameof(IMediaEditingService.CreateAsync))
                    return null;
                var model = (MediaCreateModel)a![0]!;
                CreateCalls.Add(model);
                return Task.FromResult(OnCreate(model));
            });
            IMediaOrderAuthorizationService auth = Fake<IMediaOrderAuthorizationService>.Create((m, _) =>
                m.Name switch
                {
                    nameof(IMediaOrderAuthorizationService.GetScope) => Scope,
                    nameof(IMediaOrderAuthorizationService.GetStartNodeKeys) => StartNodeKeys,
                    _ => null,
                });
            IMediaMetadataStore metadata = Fake<IMediaMetadataStore>.Create((m, a) =>
            {
                if (m.Name != nameof(IMediaMetadataStore.CountByContentHashAsync))
                    return null;
                var hashes = (IReadOnlyCollection<string>)a![0]!;
                IReadOnlyDictionary<string, int> found = hashes.Where(KnownHashes.ContainsKey).ToDictionary(h => h, h => KnownHashes[h]);
                return Task.FromResult(found);
            });
            IMediaMetadataIndexService index = Fake<IMediaMetadataIndexService>.Create((_, _) => Task.CompletedTask);

            return new MediaImportService(
                Store,
                metadata,
                new Tree(),
                new Policy(),
                editing,
                auth,
                index,
                new Monitor(Options),
                NullLogger<MediaImportService>.Instance);
        }
    }

    private static IUser User(Guid? key = null)
    {
        Guid userKey = key ?? Guid.NewGuid();
        return Fake<IUser>.Create((m, _) => m.Name == "get_Key" ? userKey : null);
    }

    private static MediaImportPlanRequest Request(Guid? destination = null, Guid? operation = null, params (string Path, string? Hash)[] files) => new()
    {
        OperationKey = operation ?? Guid.NewGuid(),
        DestinationKey = destination,
        Files = files.Select((f, i) => new MediaImportPlanFileRequest { ClientItemId = $"f{i}", RelativePath = f.Path, SizeBytes = 10, ContentHash = f.Hash }).ToList(),
    };

    // ----- tests -----------------------------------------------------------------------------------------------

    [Fact]
    public async Task DisabledFeature_IsRefused()
    {
        var h = new Harness();
        h.Options.FolderImportEnabled = false;
        MediaImportException ex = await Assert.ThrowsAsync<MediaImportException>(() => h.Service().PlanAsync(User(), Request(files: ("S/a.jpg", null))));
        Assert.Equal((MediaImportErrorCode.FeatureDisabled, 403), (ex.Code, ex.StatusCode));
    }

    [Fact]
    public async Task RestrictedUser_CannotImportIntoTheRoot_OrOutsideTheirStartNodes()
    {
        var h = new Harness { Scope = MediaAccessScope.FromStartNodePaths(["-1,10"]) };
        MediaImportService service = h.Service();

        MediaImportException root = await Assert.ThrowsAsync<MediaImportException>(() => service.PlanAsync(User(), Request(files: ("S/a.jpg", null))));
        Assert.Equal((MediaImportErrorCode.DestinationNotAllowed, 403), (root.Code, root.StatusCode));

        MediaImportException outside = await Assert.ThrowsAsync<MediaImportException>(() => service.PlanAsync(User(), Request(Outside.Key, files: ("S/a.jpg", null))));
        Assert.Equal(MediaImportErrorCode.DestinationNotAllowed, outside.Code);

        MediaImportPlan inside = await service.PlanAsync(User(), Request(Allowed.Key, files: ("S/a.jpg", null)));
        Assert.Equal(1, inside.Summary.FilesToUpload);
    }

    [Fact]
    public async Task DefaultDestination_UsesThePreferredFolder_WhenTheUserMayUseIt()
    {
        MediaImportService unrestricted = new Harness().Service();
        Assert.Equal(new MediaImportDefaultDestinationResponse(null, null, false, true), await unrestricted.GetDefaultDestinationAsync(User(), null));
        Assert.Equal(
            new MediaImportDefaultDestinationResponse(Outside.Key, "Outside", false, true),
            await unrestricted.GetDefaultDestinationAsync(User(), Outside.Key));

        var h = new Harness { Scope = MediaAccessScope.FromStartNodePaths(["-1,10", "-1,30"]), StartNodeKeys = [Allowed.Key, AllowedToo.Key] };
        Assert.Equal(
            new MediaImportDefaultDestinationResponse(Allowed.Key, "Allowed", false, false),
            await h.Service().GetDefaultDestinationAsync(User(), Allowed.Key));
    }

    [Fact]
    public async Task DefaultDestination_FallsBackToTheUsersOwnFolder()
    {
        var h = new Harness { Scope = MediaAccessScope.FromStartNodePaths(["-1,10"]), StartNodeKeys = [Allowed.Key] };
        var own = new MediaImportDefaultDestinationResponse(Allowed.Key, "Allowed", true, false);

        // The Media root, a folder outside the start nodes, a deleted folder and a file are all unusable.
        foreach (Guid? preferred in new Guid?[] { null, Outside.Key, Guid.NewGuid(), Picture.Key })
            Assert.Equal(own, await h.Service().GetDefaultDestinationAsync(User(), preferred));

        // Several start nodes: always the same one, and files used as start nodes are ignored.
        h.Scope = MediaAccessScope.FromStartNodePaths(["-1,10", "-1,30"]);
        h.StartNodeKeys = [Picture.Key, Allowed.Key, AllowedToo.Key];
        Assert.Equal(AllowedToo.Key, (await h.Service().GetDefaultDestinationAsync(User(), null)).Key);
    }

    [Fact]
    public async Task DefaultDestination_IsRefused_WhenTheUserHasNoMediaFolder()
    {
        var h = new Harness { Scope = MediaAccessScope.None };
        MediaImportException ex = await Assert.ThrowsAsync<MediaImportException>(() => h.Service().GetDefaultDestinationAsync(User(), Outside.Key));
        Assert.Equal((MediaImportErrorCode.DestinationNotAllowed, 403), (ex.Code, ex.StatusCode));
    }

    [Fact]
    public async Task Destination_MustExistAndBeAFolder()
    {
        MediaImportService service = new Harness().Service();
        Assert.Equal(
            MediaImportErrorCode.DestinationNotFound,
            (await Assert.ThrowsAsync<MediaImportException>(() => service.PlanAsync(User(), Request(Guid.NewGuid(), files: ("S/a.jpg", null))))).Code);
        Assert.Equal(
            MediaImportErrorCode.DestinationNotAllowed,
            (await Assert.ThrowsAsync<MediaImportException>(() => service.PlanAsync(User(), Request(Picture.Key, files: ("S/a.jpg", null))))).Code);
    }

    [Fact]
    public async Task Start_IsIdempotentPerOperation_DoubleSubmitCreatesOneRecord()
    {
        var h = new Harness();
        MediaImportService service = h.Service();
        IUser user = User();
        MediaImportPlanRequest request = Request(files: [("S/a.jpg", null), ("S/b.jpg", null)]);

        MediaImportPlan first = await service.StartAsync(user, request);
        MediaImportPlan second = await service.StartAsync(user, request);

        Assert.Equal(1, h.Store.Creates);
        Assert.Equal(first.Summary.FilesToUpload, second.Summary.FilesToUpload);
        Assert.Equal(3, h.Store.Items.Count); // 1 folder + 2 files
    }

    [Fact]
    public async Task OtherUsers_CannotSeeOrContinueAnImport()
    {
        var h = new Harness();
        MediaImportService service = h.Service();
        MediaImportPlanRequest request = Request(files: ("S/a.jpg", null));
        await service.StartAsync(User(), request);

        IUser stranger = User();
        Assert.Equal(404, (await Assert.ThrowsAsync<MediaImportException>(() => service.GetStatusAsync(stranger, request.OperationKey))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<MediaImportException>(() => service.ImportFileAsync(stranger, request.OperationKey, "f0", Guid.NewGuid()))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<MediaImportException>(() => service.StartAsync(stranger, request))).StatusCode);
    }

    [Fact]
    public async Task CancelledImport_RefusesNewFiles_AndKeepsWhatWasImported()
    {
        var h = new Harness();
        MediaImportService service = h.Service();
        IUser user = User();
        MediaImportPlanRequest request = Request(files: [("S/a.jpg", null), ("S/b.jpg", null)]);
        await service.StartAsync(user, request);
        h.Store.Items.Single(i => i.ClientItemId == "f0").Status = MediaImportItemStatus.Created;

        MediaImportStatusResponse cancelled = await service.CancelAsync(user, request.OperationKey);

        Assert.Equal(MediaImportStatus.Cancelled, cancelled.Status);
        Assert.Equal(1, cancelled.Created);
        // A late upload for a cancelled item gets its recorded outcome back; nothing is created.
        MediaImportItemResult late = await service.ImportFileAsync(user, request.OperationKey, "f1", Guid.NewGuid());
        Assert.Equal((MediaImportItemStatus.Skipped, MediaImportErrorCode.Cancelled), (late.Status, late.ErrorCode));
        Assert.Empty(h.CreateCalls);
    }

    [Fact]
    public async Task RetriedFile_ThatAlreadySucceeded_IsNotCreatedAgain()
    {
        var h = new Harness();
        MediaImportService service = h.Service();
        IUser user = User();
        MediaImportPlanRequest request = Request(files: ("photo.jpg", null));
        await service.StartAsync(user, request);
        MediaImportItemDto row = h.Store.Items.Single(i => i.ClientItemId == "f0");
        row.Status = MediaImportItemStatus.Created;
        row.MediaKey = Guid.NewGuid();

        MediaImportItemResult result = await service.ImportFileAsync(user, request.OperationKey, "f0", Guid.NewGuid());

        Assert.Equal(row.MediaKey, result.MediaKey);
        Assert.Empty(h.CreateCalls);
    }

    [Fact]
    public async Task LostResponse_IsResolvedByTheDeterministicKey()
    {
        var h = new Harness(); // create returns DuplicateKey: the first attempt already created it
        MediaImportService service = h.Service();
        IUser user = User();
        MediaImportPlanRequest request = Request(files: ("photo.jpg", null));
        await service.StartAsync(user, request);

        MediaImportItemResult result = await service.ImportFileAsync(user, request.OperationKey, "f0", Guid.NewGuid());

        Assert.Equal(MediaImportItemStatus.Created, result.Status);
        Assert.Equal(MediaImportService.DeterministicKey(request.OperationKey, "f0"), result.MediaKey);
        Assert.Equal(result.MediaKey, h.CreateCalls.Single().Key);
    }

    [Fact]
    public async Task FailedCreate_IsReportedWithAFriendlyReason()
    {
        var h = new Harness { OnCreate = _ => Attempt.FailWithStatus(ContentEditingOperationStatus.NotAllowed, new MediaCreateResult()) };
        MediaImportService service = h.Service();
        IUser user = User();
        MediaImportPlanRequest request = Request(files: ("photo.jpg", null));
        await service.StartAsync(user, request);

        MediaImportItemResult result = await service.ImportFileAsync(user, request.OperationKey, "f0", Guid.NewGuid());

        Assert.Equal(MediaImportItemStatus.Failed, result.Status);
        Assert.Contains("not allowed", result.Detail);
    }

    [Fact]
    public async Task IdenticalContent_IsFlagged_ButStillImported()
    {
        string known = new('a', 64);
        string twin = new('b', 64);
        var h = new Harness();
        h.KnownHashes[known] = 2;

        MediaImportPlan plan = await h.Service().PlanAsync(User(), Request(files: [("S/a.jpg", known), ("S/b.jpg", twin), ("S/c.jpg", twin), ("S/d.jpg", "not-a-hash")]));

        Assert.Equal(4, plan.Summary.FilesToUpload);
        Assert.Equal(2, plan.Files.Single(f => f.Path == "S/a.jpg").ExistingCopies);
        Assert.Equal(1, plan.Summary.FilesAlreadyInLibrary);
        Assert.Equal(1, plan.Summary.DuplicatesInSelection);
        Assert.Contains(plan.Warnings, w => w.Contains("identical content"));
    }

    // ----- destination folders (Smart Media Picker) -------------------------------------------------------------

    private static IMedia FakeMedia(Guid key, string name) =>
        Fake<IMedia>.Create((m, _) => m.Name switch
        {
            "get_Key" => key,
            "get_Name" => name,
            "get_Path" => $"-1,10,{Math.Abs(key.GetHashCode())}",
            _ => null,
        });

    [Theory]
    [InlineData("..")]
    [InlineData("a/b")]
    [InlineData(".hidden")]
    [InlineData("")]
    public async Task DestinationPath_RejectsUnsafeFolderNames(string segment)
    {
        MediaImportException ex = await Assert.ThrowsAsync<MediaImportException>(
            () => new Harness().Service().ResolveFolderPathAsync(User(), Allowed.Key, ["Products", segment]));
        Assert.Equal(MediaImportErrorCode.InvalidPath, ex.Code);
    }

    [Fact]
    public async Task DestinationPath_LimitsDepth_AndRespectsStartNodes()
    {
        Assert.Equal(
            MediaImportErrorCode.InvalidPath,
            (await Assert.ThrowsAsync<MediaImportException>(() => new Harness().Service().ResolveFolderPathAsync(User(), Allowed.Key, ["a", "b", "c", "d", "e", "f"]))).Code);

        var restricted = new Harness { Scope = MediaAccessScope.FromStartNodePaths(["-1,10"]) };
        MediaImportException root = await Assert.ThrowsAsync<MediaImportException>(() => restricted.Service().ResolveFolderPathAsync(User(), null, ["Products"]));
        Assert.Equal(403, root.StatusCode);
    }

    [Fact]
    public async Task DestinationPath_CreatesTheChainParentFirst()
    {
        var h = new Harness
        {
            OnCreate = m => Attempt.SucceedWithStatus(
                ContentEditingOperationStatus.Success,
                new MediaCreateResult { Content = FakeMedia(Guid.NewGuid(), m.Variants.First().Name) }),
        };

        MediaImportDestinationResponse result = await h.Service().ResolveFolderPathAsync(User(), Allowed.Key, ["Products", "6f1c"]);

        Assert.Equal(2, h.CreateCalls.Count);
        Assert.Equal(Allowed.Key, h.CreateCalls[0].ParentKey);
        Assert.NotEqual(Allowed.Key, h.CreateCalls[1].ParentKey);
        Assert.Equal("6f1c", result.Name);
    }
}
