using Microsoft.AspNetCore.DataProtection;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Credentials;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class AiCredentialProtectionTests
{
    [Fact]
    public void Protect_RoundTripsApiKeyAndBearerMaterial()
    {
        var context = new AiTestContext();
        Guid id = Guid.NewGuid();

        ProtectedAiCredential apiKey = context.Protector.Protect(id, new AiApiKeyCredential(AiTestContext.TestSecret));
        ProtectedAiCredential bearer = context.Protector.Protect(id, new AiBearerTokenCredential(AiTestContext.TestSecret));

        Assert.Equal(AiTestContext.TestSecret, Assert.IsType<AiApiKeyCredential>(context.Protector.Unprotect(id, apiKey.ProtectedPayload)).Value);
        Assert.Equal(AiTestContext.TestSecret, Assert.IsType<AiBearerTokenCredential>(context.Protector.Unprotect(id, bearer.ProtectedPayload)).Value);
        Assert.Equal(ContentStudioAiConstants.CredentialProtectionPurpose, apiKey.ProtectionPurpose);
        Assert.DoesNotContain(AiTestContext.TestSecret, apiKey.ProtectedPayload, StringComparison.Ordinal);
    }

    [Fact]
    public void Unprotect_UnderAnotherCredentialId_FailsClosed()
    {
        var context = new AiTestContext();
        ProtectedAiCredential stored = context.Protector.Protect(Guid.NewGuid(), new AiApiKeyCredential(AiTestContext.TestSecret));

        AiCredentialProtectionException ex = Assert.Throws<AiCredentialProtectionException>(
            () => context.Protector.Unprotect(Guid.NewGuid(), stored.ProtectedPayload));

        Assert.DoesNotContain(AiTestContext.TestSecret, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(stored.ProtectedPayload, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Unprotect_WithADifferentKeyRing_FailsClosed()
    {
        var writer = new AiTestContext();
        var reader = new AiTestContext(dataProtection: new EphemeralDataProtectionProvider());
        Guid id = Guid.NewGuid();
        ProtectedAiCredential stored = writer.Protector.Protect(id, new AiApiKeyCredential(AiTestContext.TestSecret));

        Assert.Throws<AiCredentialProtectionException>(() => reader.Protector.Unprotect(id, stored.ProtectedPayload));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-base64-!!")]
    [InlineData("AAAA")]
    public void Unprotect_RejectsGarbage(string payload)
    {
        var context = new AiTestContext();

        Assert.Throws<AiCredentialProtectionException>(() => context.Protector.Unprotect(Guid.NewGuid(), payload));
    }

    [Fact]
    public void KeyRingFingerprint_IsStableForOneKey_AndNeverContainsThePayload()
    {
        var context = new AiTestContext();
        ProtectedAiCredential first = context.Protector.Protect(Guid.NewGuid(), new AiApiKeyCredential(AiTestContext.TestSecret));
        ProtectedAiCredential second = context.Protector.Protect(Guid.NewGuid(), new AiApiKeyCredential("another-test-value"));

        Assert.Matches("^[0-9a-f]{16}$", first.KeyRingFingerprint);
        Assert.Equal(first.KeyRingFingerprint, second.KeyRingFingerprint);
        Assert.Equal(first.KeyRingFingerprint, context.Protector.ComputeKeyRingFingerprint(first.ProtectedPayload));
        Assert.Equal("unknown", context.Protector.ComputeKeyRingFingerprint("garbage"));
    }

    [Fact]
    public void SecretBearingTypes_RedactToString()
    {
        var context = new AiTestContext();
        ProtectedAiCredential stored = context.Protector.Protect(Guid.NewGuid(), new AiApiKeyCredential(AiTestContext.TestSecret));
        var dto = new AiCredentialDto { ProtectedPayload = stored.ProtectedPayload };
        var canary = new AiKeyRingCanaryDto { ProtectedPayload = stored.ProtectedPayload, CanaryHash = "hash" };
        var write = new AiConnectionWriteRequest { Secret = AiTestContext.TestSecret };
        var replace = new AiCredentialWriteRequest { Secret = AiTestContext.TestSecret };

        foreach (object value in new object[] { stored, dto, canary, write, replace, new AiApiKeyCredential(AiTestContext.TestSecret) })
        {
            string text = value.ToString()!;
            Assert.DoesNotContain(AiTestContext.TestSecret, text, StringComparison.Ordinal);
            Assert.DoesNotContain(stored.ProtectedPayload, text, StringComparison.Ordinal);
        }
    }
}

public sealed class AiKeyRingHealthTests
{
    [Fact]
    public async Task WithoutOperatorAttestation_CredentialOperationsAreRefused()
    {
        var context = new AiTestContext(o => o.DurableKeyRingAttested = false);

        AiKeyRingHealth health = await context.KeyRing.CheckAsync();
        AiConnectionPolicyException ex = await Assert.ThrowsAsync<AiConnectionPolicyException>(() => context.CreateApiKeyConnectionAsync());

        Assert.Equal(AiKeyRingState.NotAttested, health.State);
        Assert.False(health.CredentialOperationsAllowed);
        Assert.Equal(AiConnectionService.PolicyReason.KeyRingUnavailable, ex.Reason);
        Assert.Empty(context.Store.Credentials);
        Assert.Empty(await context.Connections.ListAsync());
        Assert.Null(context.Store.Canary);
    }

    [Fact]
    public async Task WithoutAttestation_ConnectionsThatNeedNoSecretCanStillBeConfigured()
    {
        var context = new AiTestContext(o => o.DurableKeyRingAttested = false);
        AiConnectionWriteRequest request = AiTestContext.ApiKeyRequest(secret: null);
        request.AuthenticationMode = nameof(AiAuthenticationMode.None);

        AiConnectionView view = await context.Connections.CreateAsync(request, AiTestContext.Actor);

        Assert.Equal(AiCredentialState.NotRequired, view.CredentialState);
    }

    [Fact]
    public async Task AttestedKeyRing_WritesAndVerifiesTheCanary()
    {
        var context = new AiTestContext();

        AiKeyRingHealth health = await context.KeyRing.CheckAsync();

        Assert.Equal(AiKeyRingState.Healthy, health.State);
        Assert.True(health.CredentialOperationsAllowed);
        AiKeyRingCanaryDto canary = Assert.IsType<AiKeyRingCanaryDto>(context.Store.Canary);
        Assert.Equal(ContentStudioAiConstants.KeyRingCanaryId, canary.Id);
        Assert.Equal(health.KeyRingFingerprint, canary.KeyRingFingerprint);
    }

    [Fact]
    public async Task ACanaryWrittenByAnotherKeyRing_FailsClosed()
    {
        var first = new AiTestContext();
        await first.KeyRing.CheckAsync();
        AiConnectionView view = await first.CreateApiKeyConnectionAsync();

        // Simulates a second node (or a redeploy) whose Data Protection keys are not shared.
        var second = new AiTestContext(dataProtection: new EphemeralDataProtectionProvider());
        second.Store.Canary = first.Store.Canary;

        AiKeyRingHealth health = await second.KeyRing.CheckAsync();

        Assert.Equal(AiKeyRingState.CanaryUnreadable, health.State);
        Assert.False(health.CredentialOperationsAllowed);
        await Assert.ThrowsAsync<AiKeyRingUnavailableException>(() => second.KeyRing.EnsureCredentialOperationsAllowedAsync());
        Assert.NotNull(view);
    }

    [Fact]
    public async Task ResolvingACredential_WhenTheKeyRingIsUnhealthy_IsRefusedBeforeDecryption()
    {
        var context = new AiTestContext();
        AiConnectionView view = await context.CreateApiKeyConnectionAsync();
        context.Options.CurrentValue.DurableKeyRingAttested = false;

        AiConnectionPolicyException ex = await Assert.ThrowsAsync<AiConnectionPolicyException>(
            () => context.Connections.ResolveForOutboundAsync(view.Id, AiOutboundPurpose.ConnectionTest, Guid.Empty));

        Assert.Equal(AiConnectionService.PolicyReason.KeyRingUnavailable, ex.Reason);
        Assert.Equal(AiCredentialState.Unreadable, (await context.Connections.GetAsync(view.Id))!.CredentialState);
    }
}
