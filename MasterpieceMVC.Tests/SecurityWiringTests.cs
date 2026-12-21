using System.Runtime.CompilerServices;
using MasterpieceMVC.Services.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MasterpieceMVC.Tests;

/// <summary>Checkpoint 3: the registration Program.cs uses, with the real Development settings file.</summary>
public class SecurityWiringTests
{
    private static string DevelopmentSettings([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "MasterpieceMVC", "appsettings.Development.json"));

    [Fact]
    public void DevelopmentStillCapturesMailOnDisk()
    {
        var config = new ConfigurationBuilder().AddJsonFile(DevelopmentSettings()).Build();
        var environment = new MailEnvironment("Development");
        var services = new ServiceCollection().AddLogging().AddSingleton<IWebHostEnvironment>(environment);
        services.AddGatherSecurity(config, environment);
        using var provider = services.BuildServiceProvider();

        Assert.IsType<FileEmailSender>(provider.GetRequiredService<IEmailSender>());
        Assert.Equal("http://localhost:5224/", provider.GetRequiredService<PublicLinks>().Origin.AbsoluteUri);
    }

    [Fact]
    public void ProductionWithoutSettingsRefusesToStart()
    {
        var empty = new ConfigurationBuilder().Build();
        Assert.Throws<InvalidOperationException>(() =>
            new ServiceCollection().AddGatherSecurity(empty, new MailEnvironment("Production")));
    }
}
