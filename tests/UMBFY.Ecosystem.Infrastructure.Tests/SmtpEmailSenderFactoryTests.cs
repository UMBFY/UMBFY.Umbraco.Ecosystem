using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Services;
using Xunit;

namespace UMBFY.Ecosystem.Infrastructure.Tests;

public sealed class SmtpEmailSenderFactoryTests
{
    [Fact]
    public void Factory_Resolves_Smtp_When_Provider_Is_Smtp()
    {
        var services = new ServiceCollection();
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(new EcosystemEmailOptions
        {
            Provider = "Smtp",
            SmtpHost = "smtp.example.test",
            FromAddress = "noreply@umbfy.test",
        }));
        services.AddSingleton<DevelopmentEmailSender>(_ =>
            new DevelopmentEmailSender(NullLogger<DevelopmentEmailSender>.Instance));
        services.AddSingleton<SmtpEmailSender>(sp =>
            new SmtpEmailSender(
                sp.GetRequiredService<IOptions<EcosystemEmailOptions>>(),
                NullLogger<SmtpEmailSender>.Instance));
        ServiceProvider sp = services.BuildServiceProvider();

        IEmailSender sender = EcosystemEmailSenderFactory.Create(
            sp,
            sp.GetRequiredService<IOptions<EcosystemEmailOptions>>());

        Assert.IsType<SmtpEmailSender>(sender);
        Assert.True(sender.IsConfigured);
    }

    [Fact]
    public void Smtp_IsConfigured_False_Without_Host()
    {
        var sender = new SmtpEmailSender(
            Microsoft.Extensions.Options.Options.Create(new EcosystemEmailOptions
            {
                Provider = "Smtp",
                FromAddress = "noreply@umbfy.test",
            }),
            NullLogger<SmtpEmailSender>.Instance);

        Assert.False(sender.IsConfigured);
    }
}
