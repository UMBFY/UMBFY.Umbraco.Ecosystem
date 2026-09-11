using UMBFY.Umbraco.Hub.Persistence;
using UMBFY.Umbraco.Shared.Ratings;
using Xunit;

namespace UMBFY.Umbraco.Hub.Tests;

public sealed class JsonFileUmbfyRatingStoreTests
{
    [Fact]
    public async Task Upsert_Dedupes_Per_User_And_Package()
    {
        string dir = Path.Combine(Path.GetTempPath(), "umbfy-hub-ratings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "ratings.json");

        try
        {
            var store = new JsonFileUmbfyRatingStore(file);
            DateTimeOffset created = DateTimeOffset.UtcNow.AddMinutes(-5);
            await store.UpsertAsync(new UmbfyPackageRating
            {
                PackageId = "UMBFY.Umbraco.MediaOrder",
                Stars = 3,
                LocalUserKey = "user-a",
                CreatedUtc = created,
                UpdatedUtc = created,
                Comment = "ok",
            });

            await store.UpsertAsync(new UmbfyPackageRating
            {
                PackageId = "UMBFY.Umbraco.MediaOrder",
                Stars = 5,
                LocalUserKey = "user-a",
                CreatedUtc = DateTimeOffset.UtcNow,
                UpdatedUtc = DateTimeOffset.UtcNow,
                Comment = "great",
            });

            IReadOnlyList<UmbfyPackageRating> all = await store.ListForPackageAsync("UMBFY.Umbraco.MediaOrder");
            Assert.Single(all);
            Assert.Equal(5, all[0].Stars);
            Assert.Equal("great", all[0].Comment);
            Assert.Equal(created, all[0].CreatedUtc);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
