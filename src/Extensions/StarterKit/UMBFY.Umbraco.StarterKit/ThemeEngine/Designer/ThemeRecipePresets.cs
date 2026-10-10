namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>A ready-made starting point in the Theme Designer.</summary>
public sealed record ThemeRecipePreset(string Id, string Name, string Description, ThemeRecipe Recipe);

/// <summary>
/// "Start from…" presets. The ids match the built-in themes, so a site created with a built-in theme can
/// switch to an editable copy that looks the same.
/// </summary>
public static class ThemeRecipePresets
{
    public static IReadOnlyList<ThemeRecipePreset> All { get; } =
    [
        new(StarterKitConstants.DefaultThemeId, "Clean", "Neutral and calm: blue accents, white pages and system fonts. A safe start for any brand.",
            new ThemeRecipe
            {
                BasedOn = StarterKitConstants.DefaultThemeId,
                Colors = new RecipeColors { Primary = "#2563EB", Background = "white" },
            }),
        new(BrandThemeIds.Studio, "Studio", "Editorial and confident: serif headlines, ink surfaces and a bold orange accent.",
            new ThemeRecipe
            {
                BasedOn = BrandThemeIds.Studio,
                Colors = new RecipeColors { Primary = "#C2410C", Secondary = "#44403C", Accent = "#0F766E", Background = "#FAFAF7", Text = "#111111", Dark = "#111111" },
                Fonts = new RecipeFonts { Heading = new RecipeFont { Id = "system:serif" }, Body = new RecipeFont { Id = "system:sans" } },
                Type = new RecipeType { Scale = "dramatic", HeadingWeight = 600 },
                Shape = new RecipeShape { Corners = "sharp", Buttons = "square", Shadows = "none" },
            }),
        new(BrandThemeIds.Launch, "Launch", "Bright and modern: indigo and violet, generous rounded cards and geometric type.",
            new ThemeRecipe
            {
                BasedOn = BrandThemeIds.Launch,
                Colors = new RecipeColors { Primary = "#4F46E5", Secondary = "#6366F1", Accent = "#7C3AED", Background = "white", Dark = "#1E1B4B" },
                Fonts = new RecipeFonts { Heading = new RecipeFont { Id = "system:geometric" }, Body = new RecipeFont { Id = "system:sans" } },
                Type = new RecipeType { HeadingWeight = 800 },
                Shape = new RecipeShape { Corners = "rounded", Buttons = "rounded", Shadows = "subtle" },
            }),
        new(BrandThemeIds.Harbor, "Harbor", "Warm and approachable: deep teal, amber highlights and soft cream surfaces.",
            new ThemeRecipe
            {
                BasedOn = BrandThemeIds.Harbor,
                Colors = new RecipeColors { Primary = "#0F766E", Secondary = "#57534E", Accent = "#B45309", Background = "warm", Dark = "#17302D" },
                Fonts = new RecipeFonts { Heading = new RecipeFont { Id = "system:humanist" }, Body = new RecipeFont { Id = "system:humanist" } },
                Type = new RecipeType { Scale = "compact" },
                Shape = new RecipeShape { Corners = "rounded", Buttons = "pill" },
            }),
        new(BrandThemeIds.Advisor, "Advisor", "Trustworthy and calm: navy, a touch of gold and classic serif headings.",
            new ThemeRecipe
            {
                BasedOn = BrandThemeIds.Advisor,
                Colors = new RecipeColors { Primary = "#1E3A5F", Secondary = "#475569", Accent = "#A16207", Background = "white", Dark = "#0B1B2E" },
                Fonts = new RecipeFonts { Heading = new RecipeFont { Id = "system:old-style" }, Body = new RecipeFont { Id = "system:sans" } },
                Type = new RecipeType { HeadingWeight = 600 },
                Shape = new RecipeShape { Corners = "soft", Buttons = "square", Shadows = "subtle" },
                Layout = new RecipeLayout { Width = "narrow", Density = "airy" },
            }),
        new("umbfy.preset.bold", "Bold", "High energy: strong colour, big headings and pill buttons. For campaigns and events.",
            new ThemeRecipe
            {
                Colors = new RecipeColors { Primary = "#E11D48", Accent = "#F59E0B", Background = "white", Dark = "#18181B" },
                Fonts = new RecipeFonts { Heading = new RecipeFont { Id = "google:space-grotesk" }, Body = new RecipeFont { Id = "google:inter" } },
                Type = new RecipeType { Scale = "dramatic", HeadingWeight = 700, BaseSize = 17 },
                Shape = new RecipeShape { Corners = "extra", Buttons = "pill", ButtonCase = "uppercase", Shadows = "strong" },
            }),
        new("umbfy.preset.minimal", "Minimal", "Quiet and elegant: black and white, lots of whitespace and refined serif headings.",
            new ThemeRecipe
            {
                Colors = new RecipeColors { Primary = "#18181B", Accent = "#71717A", Background = "white", Dark = "#09090B" },
                Fonts = new RecipeFonts { Heading = new RecipeFont { Id = "google:fraunces" }, Body = new RecipeFont { Id = "google:dm-sans" } },
                Type = new RecipeType { Scale = "balanced", HeadingWeight = 500, LineHeight = "relaxed" },
                Shape = new RecipeShape { Corners = "sharp", Buttons = "square", Shadows = "none" },
                Layout = new RecipeLayout { Width = "narrow", Density = "airy" },
            }),
    ];

    public static ThemeRecipePreset Default => All[0];

    public static ThemeRecipePreset? Find(string? id) =>
        All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.Ordinal));
}
