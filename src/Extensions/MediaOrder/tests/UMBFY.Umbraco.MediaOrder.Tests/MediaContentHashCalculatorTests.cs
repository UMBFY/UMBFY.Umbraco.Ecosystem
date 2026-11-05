using System.Text;
using UMBFY.Umbraco.MediaOrder.Indexing;
using Xunit;

namespace UMBFY.Umbraco.MediaOrder.Tests;

public sealed class MediaContentHashCalculatorTests
{
    [Fact]
    public async Task ComputeAsync_IsDeterministic_AndStreaming()
    {
        byte[] payload = Encoding.UTF8.GetBytes("umbfy-media-order-v2");
        await using MemoryStream first = new(payload);
        await using MemoryStream second = new(payload);

        string hash1 = await MediaContentHashCalculator.ComputeAsync(first);
        string hash2 = await MediaContentHashCalculator.ComputeAsync(second);

        Assert.Equal(hash1, hash2);
        Assert.Equal(64, hash1.Length);
        Assert.Matches("^[0-9a-f]{64}$", hash1);
    }

    [Fact]
    public async Task ComputeAsync_DiffersForDifferentContent()
    {
        await using MemoryStream left = new(Encoding.UTF8.GetBytes("alpha"));
        await using MemoryStream right = new(Encoding.UTF8.GetBytes("beta"));

        string hashLeft = await MediaContentHashCalculator.ComputeAsync(left);
        string hashRight = await MediaContentHashCalculator.ComputeAsync(right);

        Assert.NotEqual(hashLeft, hashRight);
    }
}
