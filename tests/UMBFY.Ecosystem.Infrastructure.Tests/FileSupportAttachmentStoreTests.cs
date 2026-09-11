using UMBFY.Ecosystem.Infrastructure.Attachments;
using Xunit;

namespace UMBFY.Ecosystem.Infrastructure.Tests;

public sealed class FileSupportAttachmentStoreTests
{
    [Fact]
    public async Task Save_Rejects_Path_Traversal_And_Executable()
    {
        string root = Path.Combine(Path.GetTempPath(), $"umbfy-att-{Guid.NewGuid():N}");
        var store = new FileSupportAttachmentStore(root);
        await using var content = new MemoryStream(new byte[] { 1, 2, 3 });

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.SaveAsync(Guid.NewGuid(), "../hack.png", "image/png", content));

        content.Position = 0;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.SaveAsync(Guid.NewGuid(), "payload.exe", "application/octet-stream", content));
    }

    [Fact]
    public async Task Save_And_Open_Roundtrip_Uses_Generated_Key()
    {
        string root = Path.Combine(Path.GetTempPath(), $"umbfy-att-{Guid.NewGuid():N}");
        var store = new FileSupportAttachmentStore(root);
        await using var content = new MemoryStream(new byte[] { 9, 8, 7 });

        string key = await store.SaveAsync(Guid.NewGuid(), "note.txt", "text/plain", content);
        Assert.DoesNotContain("..", key, StringComparison.Ordinal);
        Assert.EndsWith(".txt", key, StringComparison.OrdinalIgnoreCase);

        await using Stream? read = await store.OpenReadAsync(key);
        Assert.NotNull(read);
        Assert.Equal(3, read!.Length);

        Assert.Null(await store.OpenReadAsync("../etc/passwd"));
    }
}
