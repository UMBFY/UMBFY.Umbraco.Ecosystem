using System.Net;
using UMBFY.Umbraco.ContentStudio.Ai.Egress;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.PageContent;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Pictures;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class PictureGenerationTests
{
    [Theory]
    [InlineData("89504E470D0A1A0A", "image/png")]
    [InlineData("FFD8FFE0", "image/jpeg")]
    [InlineData("524946460000000057454250", "image/webp")]
    [InlineData("524946460000000041564920", null)]
    [InlineData("3C7376672078", null)]
    [InlineData("47494638", null)]
    public void OnlyKnownPictureFormats_AreAccepted(string start, string? expected)
    {
        byte[] content = [.. Convert.FromHexString(start), .. new byte[32]];
        Assert.Equal(expected, PictureFormat.Detect(content));
    }

    [Fact]
    public void EmptyAndOversizedPictures_AreRefused()
    {
        byte[] png = Convert.FromHexString("89504E470D0A1A0A");
        Assert.Null(PictureFormat.Detect([]));
        Assert.Null(PictureFormat.Detect(png));
        Assert.Null(PictureFormat.Detect([.. png, .. new byte[PictureFormat.MaxBytes]]));
    }

    [Theory]
    [InlineData(1600, 900, AiImageShape.Landscape)]
    [InlineData(600, 900, AiImageShape.Portrait)]
    [InlineData(500, 520, AiImageShape.Square)]
    public void Shape_FollowsTheCrop(int width, int height, AiImageShape expected) =>
        Assert.Equal(expected, PicturePrompt.Shape(new PagePictureSize(width, height)));

    [Fact]
    public void Rules_ComeAfterTheDescription()
    {
        string prompt = PicturePrompt.Build("A bicycle in a workshop", PicturePrompt.Shape(null));
        int description = prompt.IndexOf("A bicycle in a workshop", StringComparison.Ordinal);
        Assert.True(description > 0);
        Assert.True(prompt.IndexOf("No real, named or recognisable person", StringComparison.Ordinal) > description);
        Assert.Contains("Landscape", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public void MediaName_IsShort_AndSaysItIsAiGenerated()
    {
        Assert.Equal("A red bicycle (AI-generated)", GeneratedPictureService.MediaName("A red\nbicycle"));
        string name = GeneratedPictureService.MediaName(new string('x', 1_000));
        Assert.EndsWith("… (AI-generated)", name, StringComparison.Ordinal);
        Assert.True(name.Length < 255);
    }

    [Fact]
    public void GeneratedPictures_StayOutOfTheGenericApplyPath()
    {
        Assert.True(PagePlanApplyIsolation.IsPagePlanProposal(new ProposalDto { PromptTemplateVersion = PicturePrompt.Version }, null));
        Assert.True(PagePlanApplyIsolation.IsPagePlanProposal(new ProposalDto(), new GenerationJobDto { JobType = PagePlanJobTypes.Picture }));
    }

    [Theory]
    [InlineData(false, 3_000_000, false)]
    [InlineData(true, 3_000_000, true)]
    [InlineData(true, AiImageResponse.MaxResponseBytes + 1, false)]
    public async Task OnlyImageCalls_MayReturnLargeResponses(bool image, int size, bool allowed)
    {
        using var invoker = new HttpMessageInvoker(new AiResponseSizeLimitHandler(2_000_000) { InnerHandler = new Fixed(size) });
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://ai.example.com/v1/images/generations");
        if (image)
            request.Options.Set(AiImageResponse.IsImageCall, true);

        async Task<byte[]> Send()
        {
            using HttpResponseMessage response = await invoker.SendAsync(request, CancellationToken.None);
            return await response.Content.ReadAsByteArrayAsync();
        }

        if (allowed)
            Assert.Equal(size, (await Send()).Length);
        else
            await Assert.ThrowsAsync<AiEgressBlockedException>(Send);
    }

    private sealed class Fixed(int size) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[size]) });
    }
}
