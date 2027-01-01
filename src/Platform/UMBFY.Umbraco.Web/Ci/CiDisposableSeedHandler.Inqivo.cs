#if UMBFY_INQIVO_PREVIEW
using Microsoft.AspNetCore.Identity;
using UMBFY.Umbraco.Hub;
using UMBFY.Umbraco.Inqivo;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.Web;

public sealed partial class CiDisposableSeedHandler
{
    private static readonly Guid InqivoForeignRootKey = Guid.Parse("c1d1a002-0000-4000-8000-000000000010");
    private static readonly Guid InqivoAllowedGroupKey = Guid.Parse("c1d1a002-0000-4000-8000-000000000001");
    private static readonly Guid InqivoDeniedGroupKey = Guid.Parse("c1d1a002-0000-4000-8000-000000000002");

    private static readonly Guid InqivoFormsOnlyGroupKey = Guid.Parse("c1d1a002-0000-4000-8000-000000000003");
    private static readonly Guid InqivoReadOnlyGroupKey = Guid.Parse("c1d1a002-0000-4000-8000-000000000004");
    private static readonly Guid InqivoExportOnlyGroupKey = Guid.Parse("c1d1a002-0000-4000-8000-000000000005");
    // Section-only fixture; not included in any operation allowlist.
    private static readonly Guid InqivoAdministratorGroupKey = Guid.Parse("c1d1a002-0000-4000-8000-000000000006");

    /// <summary>Synthetic identities covering native administrator, section and independent operation access.
    /// Only creates fixtures on the opt-in disposable host; never grants a real group access.</summary>
    private async Task<Dictionary<string, object>> EnsureInqivoEditorsAsync(CancellationToken cancellationToken)
    {
        var users = new Dictionary<string, object>(StringComparer.Ordinal);
        string? password = Environment.GetEnvironmentVariable("UMBFY_CI_INQIVO_EDITOR_PASSWORD");
        if (!CiDisposableConfiguration.IsEnabled || string.IsNullOrWhiteSpace(password))
        {
            return users;
        }

        if (_backOfficeUsers is not UserManager<BackOfficeIdentityUser> manager)
        {
            throw new InvalidOperationException("CI Inqivo backoffice user manager is unavailable.");
        }

        var home = _content.GetById(HomeKey)
            ?? throw new InvalidOperationException("CI Inqivo site root is unavailable.");
        // A real foreign root without publishing a competing front-end home.
#pragma warning disable CS0618
        if (_content.GetById(InqivoForeignRootKey) is null)
        {
            var foreign = _content.Create("CI Inqivo Foreign Site", Constants.System.Root, DocumentTypeAlias, Constants.Security.SuperUserId);
            foreign.Key = InqivoForeignRootKey;
            var saved = await LockedAsync(() => Task.FromResult(_content.Save(foreign, Constants.Security.SuperUserId))).ConfigureAwait(false);
            if (!saved.Success) throw new InvalidOperationException("CI Inqivo foreign root creation failed.");
        }
#pragma warning restore CS0618
        IUserGroup editor = await _userGroups.GetAsync(EditorGroupKey).ConfigureAwait(false)
            ?? throw new InvalidOperationException("CI baseline editor group is unavailable.");
        foreach (var (scenario, email, name, groupKey, allowed) in new[]
        {
            ("allowed", "ci-inqivo-allowed@umbfy.test", "CI Inqivo Allowed", InqivoAllowedGroupKey, true),
            ("denied", "ci-inqivo-denied@umbfy.test", "CI Inqivo Denied", InqivoDeniedGroupKey, false),
            ("formsOnly", "ci-inqivo-forms-only@umbfy.test", "CI Inqivo Forms Only", InqivoFormsOnlyGroupKey, true),
            ("readOnly", "ci-inqivo-read-only@umbfy.test", "CI Inqivo Read Only", InqivoReadOnlyGroupKey, true),
            ("exportOnly", "ci-inqivo-export-only@umbfy.test", "CI Inqivo Export Only", InqivoExportOnlyGroupKey, true),
            ("administrator", "ci-inqivo-administrator@umbfy.test", "CI Inqivo Administrator", InqivoAdministratorGroupKey, true),
        })
        {
            cancellationToken.ThrowIfCancellationRequested();
            bool administrator = scenario == "administrator";
            var expectedGroupKeys = new HashSet<Guid> { groupKey };
            if (administrator) expectedGroupKeys.Add(Constants.Security.AdminGroupKey);
            IUserGroup? group = await _userGroups.GetAsync(groupKey).ConfigureAwait(false);
            if (group is null)
            {
                var createdGroup = new UserGroup(_shortStringHelper)
                {
                    Key = groupKey,
                    Name = name,
                    Alias = $"ciInqivo{scenario}",
                    Icon = "icon-users",
                    StartContentId = home.Id,
                    StartMediaId = editor.StartMediaId,
                    Permissions = new HashSet<string>(editor.Permissions),
                    HasAccessToAllLanguages = true,
                };
                // Both can load the Content and Hub sections. Only explicitly allowed groups can open Inqivo; host configuration controls inbox reads.
                createdGroup.AddAllowedSection(Constants.Applications.Content);
                createdGroup.AddAllowedSection(HubConstants.SectionAlias);
                if (allowed)
                {
                    createdGroup.AddAllowedSection(InqivoConstants.SectionAlias);
                }

                var result = await LockedAsync(() => _userGroups.CreateAsync(createdGroup, Constants.Security.SuperUserKey))
                    .ConfigureAwait(false);
                if (!result.Success || result.Result is null)
                {
                    throw new InvalidOperationException($"CI Inqivo group creation failed for {scenario}: {result.Status}");
                }
            }

            await LockedAsync(async () =>
            {
                if (_users.GetByEmail(email) is null)
                {
                    var created = await _users.CreateAsync(
                        Constants.Security.SuperUserKey,
                        new UserCreateModel
                        {
                            Email = email,
                            UserName = email,
                            Name = name,
                            Kind = UserKind.Default,
                            UserGroupKeys = expectedGroupKeys,
                        },
                        approveUser: true).ConfigureAwait(false);
                    if (!created.Success)
                    {
                        throw new InvalidOperationException($"CI Inqivo editor creation failed for {scenario}: {created.Status}");
                    }
                }

                return true;
            }).ConfigureAwait(false);

            await LockedAsync(async () =>
            {
                BackOfficeIdentityUser identity = await manager.FindByEmailAsync(email).ConfigureAwait(false)
                    ?? throw new InvalidOperationException($"CI Inqivo editor identity is unavailable for {scenario}.");
                if (!await manager.CheckPasswordAsync(identity, password).ConfigureAwait(false))
                {
                    IdentityResult result = await manager.HasPasswordAsync(identity).ConfigureAwait(false)
                        ? await manager.ResetPasswordAsync(identity, await manager.GeneratePasswordResetTokenAsync(identity).ConfigureAwait(false), password).ConfigureAwait(false)
                        : await manager.AddPasswordAsync(identity, password).ConfigureAwait(false);
                    if (!result.Succeeded)
                    {
                        throw new InvalidOperationException($"CI Inqivo editor password was rejected for {scenario}.");
                    }
                }

                return true;
            }).ConfigureAwait(false);

            var user = _users.GetByEmail(email)
                ?? throw new InvalidOperationException($"CI Inqivo editor is unavailable for {scenario}.");
            // Assert the fixture itself before the smoke test, including on a retry of the disposable seed.
            var sections = user.AllowedSections.ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!sections.Contains(Constants.Applications.Content) || !sections.Contains(HubConstants.SectionAlias)
                || sections.Contains(InqivoConstants.SectionAlias) != allowed
                || !expectedGroupKeys.SetEquals(user.Groups.Select(g => g.Key))
                || user.Groups.Single(g => g.Key == groupKey).StartContentId != home.Id)
            {
                throw new InvalidOperationException($"CI Inqivo editor has unexpected access for {scenario}.");
            }

            users.Add(scenario, new { email, key = user.Key });
        }

        return users;
    }
}
#endif
