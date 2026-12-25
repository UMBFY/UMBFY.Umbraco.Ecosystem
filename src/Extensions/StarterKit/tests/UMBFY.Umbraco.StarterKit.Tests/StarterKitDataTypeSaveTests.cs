using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class StarterKitDataTypeSaveTests
{
    /// <summary>On SQLite a transaction that reads first can wait for good once somebody else has written.</summary>
    [Fact]
    public async Task Save_TakesTheWriteLock_BeforeUmbracoReadsAnything()
    {
        var calls = new List<string>();
        Attempt<IDataType, DataTypeOperationStatus> saved = Attempt.SucceedWithStatus(DataTypeOperationStatus.Success, Recorder.Create<IDataType>([]));
        var installer = new StarterKitDataTypeInstaller(
            Recorder.Create<IDataTypeService>(calls, Task.FromResult(saved)),
            null!,
            null!,
            null!,
            NullLogger<StarterKitDataTypeInstaller>.Instance,
            Recorder.Create<ICoreScopeProvider>(calls, Recorder.Create<ICoreScope>(calls)));

        Attempt<IDataType, DataTypeOperationStatus> result = await installer.UpdateLockedAsync(saved.Result, Guid.Empty);

        Assert.True(result.Success);
        Assert.Equal(["CreateCoreScope", "WriteLock", "UpdateAsync", "Complete", "Dispose"], calls);
    }

    [Fact]
    public async Task FolderCreation_TakesTheWriteLock_BeforeUmbracoReadsAnything()
    {
        var calls = new List<string>();
        Attempt<EntityContainer?, EntityContainerOperationStatus> saved =
            Attempt.SucceedWithStatus<EntityContainer?, EntityContainerOperationStatus>(
                EntityContainerOperationStatus.Success, new EntityContainer(Constants.ObjectTypes.DataType));
        var installer = new StarterKitSchemaFolderInstaller(
            Recorder.Create<IContentTypeContainerService>(calls, Task.FromResult(saved)),
            Recorder.Create<IDataTypeContainerService>(calls, Task.FromResult(saved)),
            NullLogger<StarterKitSchemaFolderInstaller>.Instance,
            Recorder.Create<ICoreScopeProvider>(calls, Recorder.Create<ICoreScope>(calls)));
        List<string> created = [];

        await installer.EnsureFoldersAsync(created, [], []);

        Assert.NotEmpty(created);
        Assert.Equal(created.Count * 6, calls.Count);
        Assert.All(calls.Chunk(6), folder => Assert.Equal(
            ["GetAsync", "CreateCoreScope", "WriteLock", "CreateAsync", "Complete", "Dispose"], folder));
    }

    /// <summary>Stands in for an Umbraco service, notes each call, and returns the given result where it fits.</summary>
    private class Recorder : DispatchProxy
    {
        private List<string> _calls = [];
        private object? _result;

        public static T Create<T>(List<string> calls, object? result = null)
            where T : class
        {
            T proxy = Create<T, Recorder>();
            var recorder = (Recorder)(object)proxy;
            recorder._calls = calls;
            recorder._result = result;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            _calls.Add(method!.Name);
            if (method.ReturnType.IsInstanceOfType(_result))
            {
                return _result;
            }

            if (method.ReturnType == typeof(Task<EntityContainer?>))
            {
                return Task.FromResult<EntityContainer?>(null); // the folder does not exist yet
            }

            return method.ReturnType == typeof(bool) ? false : null;
        }
    }
}
