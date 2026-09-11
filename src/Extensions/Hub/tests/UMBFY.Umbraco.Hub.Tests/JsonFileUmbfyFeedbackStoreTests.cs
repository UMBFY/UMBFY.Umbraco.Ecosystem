using UMBFY.Umbraco.Hub.Persistence;
using UMBFY.Umbraco.Shared.Feedback;
using Xunit;

namespace UMBFY.Umbraco.Hub.Tests;

public sealed class JsonFileUmbfyFeedbackStoreTests
{
    [Fact]
    public async Task Persists_Across_Store_Instances()
    {
        string dir = Path.Combine(Path.GetTempPath(), "umbfy-hub-feedback-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "feedback.json");

        try
        {
            var first = new JsonFileUmbfyFeedbackStore(file);
            var submission = new UmbfyFeedbackSubmission
            {
                Id = Guid.NewGuid(),
                Type = UmbfyFeedbackType.GeneralFeedback,
                Title = "Hello",
                Description = "World",
                CreatedUtc = DateTimeOffset.UtcNow,
                Status = UmbfyFeedbackStatus.SubmittedLocally,
                LocalUserKey = "user1",
                PackageId = "UMBFY.Umbraco.MediaOrder",
            };

            await first.AddAsync(submission);

            var second = new JsonFileUmbfyFeedbackStore(file);
            UmbfyFeedbackSubmission? loaded = await second.GetByIdAsync(submission.Id);
            Assert.NotNull(loaded);
            Assert.Equal("Hello", loaded!.Title);
            Assert.Equal(UmbfyFeedbackStatus.SubmittedLocally, loaded.Status);

            IReadOnlyList<UmbfyFeedbackSubmission> listed = await second.ListAsync(
                0,
                10,
                packageId: "UMBFY.Umbraco.MediaOrder",
                localUserKey: "user1");
            Assert.Single(listed);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
