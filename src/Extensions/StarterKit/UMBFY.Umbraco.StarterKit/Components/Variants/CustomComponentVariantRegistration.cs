using Microsoft.Extensions.DependencyInjection;

namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// 0.104 (#438): how a site or a package of its own adds a layout to a packaged component. Call this from a
/// composer or from <c>Program.cs</c>; the Starter Kit reads the registrations once at start-up, before it writes
/// the style pickers, so the layout is offered to editors from the next upgrade on.
/// </summary>
/// <example>
/// <code>
/// builder.Services.AddUmbfyComponentVariant(new CustomComponentVariant(
///     ComponentId: "umbfy.component.hero",
///     Id: "acme.split-hero",
///     Name: "Split hero",
///     Description: "Headline beside a full-bleed photograph."));
/// </code>
/// The Razor partial goes in the vendor's own folder, which the package never writes to:
/// <c>~/Views/Partials/Umbfy/Components/Hero/Acme/SplitHero.cshtml</c>. Without it the block falls back to the
/// component's Default partial, and the stored layout id is kept, so deploying the file later brings it back.
/// </example>
public static class CustomComponentVariantRegistration
{
    /// <summary>Adds one custom layout.</summary>
    public static IServiceCollection AddUmbfyComponentVariant(this IServiceCollection services, CustomComponentVariant variant)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(variant);
        return services.AddUmbfyComponentVariants([variant]);
    }

    /// <summary>Adds several custom layouts.</summary>
    public static IServiceCollection AddUmbfyComponentVariants(
        this IServiceCollection services,
        IReadOnlyList<CustomComponentVariant> variants)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(variants);
        services.AddSingleton<ICustomComponentVariantProvider>(new FixedVariants(variants));
        return services;
    }

    private sealed class FixedVariants(IReadOnlyList<CustomComponentVariant> variants) : ICustomComponentVariantProvider
    {
        public IEnumerable<CustomComponentVariant> GetVariants() => variants;
    }
}
