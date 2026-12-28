using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.PageContent;

namespace UMBFY.Umbraco.ContentStudio.Pictures;

public static class PicturePrompt
{
    public const string Version = "picture-v1";

    /// <summary>
    /// Image services take one text, so the rules come last, where the description cannot push them out. They are a request
    /// to the model, not a guarantee: a person approves every picture.
    /// </summary>
    public static string Build(string description, AiImageShape shape) =>
        $"""
         Make one picture for a page of a website. It should show:
         {description}

         Rules that always apply:
         - {ShapeRule(shape)}
         - No text, letters, numbers, logos, brand marks or watermarks.
         - No real, named or recognisable person. Any person shown is anonymous and invented.
         - Do not present the picture as a real customer, employee, product, project or place of a business.
         """;

    public static AiImageShape Shape(PagePictureSize? size) => size switch
    {
        null => AiImageShape.Landscape,
        _ when size.Width >= size.Height * 1.2 => AiImageShape.Landscape,
        _ when size.Height >= size.Width * 1.2 => AiImageShape.Portrait,
        _ => AiImageShape.Square,
    };

    private static string ShapeRule(AiImageShape shape) => shape switch
    {
        AiImageShape.Landscape => "Landscape format, wider than high.",
        AiImageShape.Portrait => "Portrait format, higher than wide.",
        _ => "Square format.",
    };
}
