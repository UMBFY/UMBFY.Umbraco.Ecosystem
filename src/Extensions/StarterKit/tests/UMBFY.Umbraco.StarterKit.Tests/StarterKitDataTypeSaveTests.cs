using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using Umbraco.Cms.Core.Scoping;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class StarterKitDataTypeSaveTests
{
    /// <summary>On SQLite a transaction that reads first can wait for good once somebody else has written.</summary>
    [Fact]
    public async Task Save_TakesTheWriteLock_BeforeUmbracoReadsAnything()
    {
        var calls = new List<string>();
        var installer = new StarterKitDataTypeInstaller(
            null!,
            null!,
            null!,
            null!,
            Recorder.Create<ICoreScopeProvider>(calls, Recorder.Create<ICoreScope>(calls)),
            NullLogger<StarterKitDataTypeInstaller>.Instance);

        int result = await installer.SaveAsync(() =>
        {
            calls.Add("save");
            return Task.FromResult(7);
        });

        Assert.Equal(7, result);
        Assert.Equal(["CreateCoreScope", "EagerWriteLock", "save", "Complete", "Dispose"], calls);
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

            return method.ReturnType == typeof(bool) ? false : null;
        }
    }
}
