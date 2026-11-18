using UMBFY.Umbraco.MediaOrder.Import;
using UMBFY.Umbraco.MediaOrder.Models;
using UMBFY.Umbraco.MediaOrder.Services;
using Xunit;

namespace UMBFY.Umbraco.MediaOrder.Tests;

public sealed class MediaImportPlannerTests
{
    private static readonly Guid FolderType = Guid.NewGuid();
    private static readonly Guid ImageType = Guid.NewGuid();
    private static readonly MediaImportLimits Limits = new(MaxFiles: 100, MaxFolders: 50, MaxDepth: 3, LargeFileThresholdBytes: 1000);

    private sealed class FakeTree : IMediaImportTreeReader
    {
        public Dictionary<Guid, List<ImportNode>> Children { get; } = [];
        public List<ImportNode> Root { get; } = [];
        public bool FoldersAllowed { get; set; } = true;

        public Task<ImportNode?> GetNodeAsync(Guid key, CancellationToken cancellationToken) =>
            Task.FromResult(Root.Concat(Children.Values.SelectMany(c => c)).FirstOrDefault(n => n.Key == key));

        public Task<IReadOnlyList<ImportNode>> GetChildrenAsync(Guid? parentKey, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ImportNode>>(
                parentKey is null ? Root : Children.GetValueOrDefault(parentKey.Value) ?? []);

        public Task<ImportMediaType?> GetFolderTypeAsync(Guid? parentTypeKey, CancellationToken cancellationToken) =>
            Task.FromResult(FoldersAllowed ? new ImportMediaType(FolderType, "Folder", "Folder") : null);

        public Task<ImportMediaType?> GetFileTypeAsync(Guid? parentTypeKey, string extension, CancellationToken cancellationToken) =>
            Task.FromResult<ImportMediaType?>(extension is "jpg" or "png" ? new ImportMediaType(ImageType, "Image", "Image") : null);
    }

    private sealed class AllowImagesPolicy : IMediaUploadPolicy
    {
        public string GetExtension(string? fileName) =>
            Path.GetExtension(fileName ?? string.Empty).TrimStart('.').ToLowerInvariant();

        public bool IsExtensionAllowed(string extension) => extension is "jpg" or "png" or "pdf";

        public Task<IReadOnlyList<global::Umbraco.Cms.Core.Models.IMediaType>> GetMediaTypesForExtensionAsync(string extension) =>
            Task.FromResult<IReadOnlyList<global::Umbraco.Cms.Core.Models.IMediaType>>([]);
    }

    private static MediaImportPlanRequest Request(
        bool includeRoot = true,
        string folderConflict = MediaImportFolderConflict.Merge,
        string fileConflict = MediaImportFileConflict.Rename,
        params string[] paths) => new()
    {
        OperationKey = Guid.NewGuid(),
        IncludeRoot = includeRoot,
        FolderConflict = folderConflict,
        FileConflict = fileConflict,
        Files = paths.Select((p, i) => new MediaImportPlanFileRequest { ClientItemId = $"f{i}", RelativePath = p, SizeBytes = 100 }).ToList(),
    };

    private static Task<MediaImportPlan> Plan(FakeTree tree, MediaImportPlanRequest request) =>
        new MediaImportPlanner(tree, new AllowImagesPolicy()).PlanAsync(request, destination: null, Limits, CancellationToken.None);

    [Fact]
    public async Task PreservesTheHierarchy_WithTheRootFolder()
    {
        MediaImportPlan plan = await Plan(new FakeTree(), Request(paths: ["Shoot/a.jpg", "Shoot/Day 1/b.jpg", "Shoot/Day 1/Raw/c.png"]));

        Assert.Equal(["Shoot", "Shoot/Day 1", "Shoot/Day 1/Raw"], plan.Folders.Select(f => f.Path));
        Assert.All(plan.Folders, f => Assert.Equal(MediaImportAction.Create, f.Action));
        Assert.Equal(3, plan.Summary.FilesToUpload);
        Assert.Equal("Shoot", plan.RootName);
        Assert.Equal(plan.Folders[1].ClientItemId, plan.Files.Single(f => f.Path == "Shoot/Day 1/b.jpg").ParentClientItemId);
        Assert.Equal("b", plan.Files.Single(f => f.Path == "Shoot/Day 1/b.jpg").FinalName);
    }

    [Fact]
    public async Task CanOmitTheRootFolder()
    {
        MediaImportPlan plan = await Plan(new FakeTree(), Request(includeRoot: false, paths: ["Shoot/a.jpg", "Shoot/Day 1/b.jpg"]));

        Assert.Equal(["Day 1"], plan.Folders.Select(f => f.Path));
        Assert.Null(plan.Files.Single(f => f.Path == "Shoot/a.jpg").ParentClientItemId);
    }

    [Theory]
    [InlineData("../etc/passwd.jpg")]
    [InlineData("/abs/a.jpg")]
    [InlineData("C:/x/a.jpg")]
    [InlineData("Shoot//a.jpg")]
    [InlineData("Shoot/./a.jpg")]
    public async Task RejectsUnsafePaths(string path)
    {
        MediaImportPlan plan = await Plan(new FakeTree(), Request(paths: [path, "Shoot/ok.jpg"]));

        MediaImportPlanFile rejected = plan.Files.Single(f => f.Path == path);
        Assert.Equal(MediaImportAction.Reject, rejected.Action);
        Assert.Equal(MediaImportErrorCode.InvalidPath, rejected.ErrorCode);
    }

    [Fact]
    public async Task SkipsSystemFiles_RejectsDisallowedTypes_AndDeepPaths()
    {
        MediaImportPlan plan = await Plan(
            new FakeTree(),
            Request(paths: ["S/.DS_Store", "S/Thumbs.db", "S/run.exe", "S/doc.pdf", "S/a/b/c/d/deep.jpg", "S/ok.jpg"]));

        Assert.Equal(MediaImportAction.Skip, plan.Files.Single(f => f.Path == "S/.DS_Store").Action);
        Assert.Equal(MediaImportAction.Skip, plan.Files.Single(f => f.Path == "S/Thumbs.db").Action);
        Assert.Equal(MediaImportErrorCode.ExtensionNotAllowed, plan.Files.Single(f => f.Path == "S/run.exe").ErrorCode);
        Assert.Equal(MediaImportErrorCode.TypeNotAllowedHere, plan.Files.Single(f => f.Path == "S/doc.pdf").ErrorCode);
        Assert.Equal(MediaImportErrorCode.TooDeep, plan.Files.Single(f => f.Path == "S/a/b/c/d/deep.jpg").ErrorCode);
        Assert.Equal(1, plan.Summary.FilesToUpload);
        Assert.Contains(plan.Warnings, w => w.Contains("system or hidden"));
    }

    [Fact]
    public async Task MergesIntoAnExistingFolder_AndDetectsExistingFiles()
    {
        var tree = new FakeTree();
        var existing = new ImportNode(Guid.NewGuid(), "Shoot", "-1,10", FolderType, IsFolder: true);
        tree.Root.Add(existing);
        tree.Children[existing.Key] = [new ImportNode(Guid.NewGuid(), "a", "-1,10,11", ImageType, IsFolder: false)];

        MediaImportPlan plan = await Plan(tree, Request(paths: ["Shoot/a.jpg", "Shoot/b.jpg"]));

        Assert.Equal(MediaImportAction.Reuse, plan.Folders.Single().Action);
        MediaImportPlanFile clash = plan.Files.Single(f => f.Path == "Shoot/a.jpg");
        Assert.Equal(MediaImportAction.Rename, clash.Action);
        Assert.Equal("a (1)", clash.FinalName);
        Assert.Equal(MediaImportAction.Create, plan.Files.Single(f => f.Path == "Shoot/b.jpg").Action);
    }

    [Theory]
    [InlineData(MediaImportFileConflict.Skip, MediaImportAction.Skip, "a")]
    [InlineData(MediaImportFileConflict.KeepBoth, MediaImportAction.KeepBoth, "a")]
    [InlineData(MediaImportFileConflict.Rename, MediaImportAction.Rename, "a (1)")]
    public async Task FileConflictPolicies_NeverOverwrite(string policy, string expectedAction, string expectedName)
    {
        var tree = new FakeTree();
        tree.Root.Add(new ImportNode(Guid.NewGuid(), "a", "-1,10", ImageType, IsFolder: false));

        MediaImportPlan plan = await Plan(tree, Request(includeRoot: false, fileConflict: policy, paths: ["S/a.jpg"]));

        MediaImportPlanFile file = plan.Files.Single();
        Assert.Equal(expectedAction, file.Action);
        Assert.Equal(expectedName, file.FinalName);
    }

    [Fact]
    public async Task FolderConflict_RenameAndSkip()
    {
        var tree = new FakeTree();
        tree.Root.Add(new ImportNode(Guid.NewGuid(), "Shoot", "-1,10", FolderType, IsFolder: true));

        MediaImportPlan renamed = await Plan(tree, Request(folderConflict: MediaImportFolderConflict.Rename, paths: ["Shoot/a.jpg"]));
        Assert.Equal("Shoot (1)", renamed.Folders.Single().FinalName);
        Assert.Equal(MediaImportAction.Rename, renamed.Folders.Single().Action);

        MediaImportPlan skipped = await Plan(tree, Request(folderConflict: MediaImportFolderConflict.Skip, paths: ["Shoot/a.jpg", "Shoot/sub/b.jpg"]));
        Assert.All(skipped.Folders, f => Assert.Equal(MediaImportAction.Skip, f.Action));
        Assert.All(skipped.Files, f => Assert.Equal(MediaImportAction.Skip, f.Action));
    }

    [Fact]
    public async Task IncomingFilesWithTheSameName_AreRenamedApart()
    {
        MediaImportPlan plan = await Plan(new FakeTree(), Request(paths: ["S/logo.png", "S/logo.jpg"]));

        Assert.Equal(["logo", "logo (1)"], plan.Files.Select(f => f.FinalName));
    }

    [Fact]
    public async Task FolderNotAllowed_RejectsItsFiles()
    {
        MediaImportPlan plan = await Plan(new FakeTree { FoldersAllowed = false }, Request(paths: ["S/a.jpg"]));

        Assert.Equal(MediaImportAction.Reject, plan.Folders.Single().Action);
        Assert.Equal(MediaImportAction.Reject, plan.Files.Single().Action);
    }

    [Fact]
    public async Task EnforcesFileAndFolderLimits()
    {
        string[] many = Enumerable.Range(0, 101).Select(i => $"S/{i}.jpg").ToArray();
        MediaImportException tooMany = await Assert.ThrowsAsync<MediaImportException>(() => Plan(new FakeTree(), Request(paths: many)));
        Assert.Equal(MediaImportErrorCode.TooManyFiles, tooMany.Code);

        string[] folders = Enumerable.Range(0, 51).Select(i => $"S/f{i}/a.jpg").ToArray();
        MediaImportException tooManyFolders = await Assert.ThrowsAsync<MediaImportException>(() => Plan(new FakeTree(), Request(includeRoot: false, paths: folders)));
        Assert.Equal(MediaImportErrorCode.TooManyFolders, tooManyFolders.Code);
    }

    [Fact]
    public async Task RejectsDuplicateClientIds_AndUnknownPolicies()
    {
        var duplicateIds = new MediaImportPlanRequest
        {
            Files = [new() { ClientItemId = "x", RelativePath = "S/a.jpg" }, new() { ClientItemId = "x", RelativePath = "S/b.jpg" }],
        };
        await Assert.ThrowsAsync<MediaImportException>(() => Plan(new FakeTree(), duplicateIds));
        await Assert.ThrowsAsync<MediaImportException>(() => Plan(new FakeTree(), Request(fileConflict: "overwrite", paths: ["S/a.jpg"])));
    }

    [Fact]
    public void IdempotencyKeys_AreStablePerOperationAndItem()
    {
        Guid op = Guid.NewGuid();
        Assert.Equal(MediaImportService.DeterministicKey(op, "f1"), MediaImportService.DeterministicKey(op, "f1"));
        Assert.NotEqual(MediaImportService.DeterministicKey(op, "f1"), MediaImportService.DeterministicKey(op, "f2"));
        Assert.NotEqual(MediaImportService.DeterministicKey(op, "f1"), MediaImportService.DeterministicKey(Guid.NewGuid(), "f1"));
    }

    [Theory]
    [InlineData("Shoot/Day 1/a.jpg", true, "Shoot/Day 1")]
    [InlineData("Shoot/Day 1/a.jpg", false, "Day 1")]
    [InlineData("Shoot/a.jpg", false, "")]
    public void FilesFindTheirStoredFolder(string path, bool includeRoot, string expected) =>
        Assert.Equal(expected, MediaImportService.FolderPathOfFile(path, includeRoot));

    [Fact]
    public void FolderIdsAndNames()
    {
        Assert.Equal(MediaImportPathRules.FolderId(["A", "b"]), MediaImportPathRules.FolderId(["a", "B"]));
        Assert.True(MediaImportPathRules.FolderId(["x"]).Length <= 64);
        Assert.Equal("photo.final", MediaImportPathRules.MediaNameForFile("photo.final.jpg"));
        Assert.Equal(".hidden", MediaImportPathRules.MediaNameForFile(".hidden"));
    }
}
