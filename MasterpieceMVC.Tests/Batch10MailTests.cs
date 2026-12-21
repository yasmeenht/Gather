using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using MailKit.Net.Smtp;
using MasterpieceMVC.Services.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MasterpieceMVC.Tests;

public class Batch10MailTests
{
    private static IConfiguration Settings() => new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?>
        {
            ["App:PublicOrigin"] = "http://localhost:53819",
            ["Smtp:Host"] = "localhost", ["Smtp:Port"] = "465",
            ["Smtp:Username"] = "sink", ["Smtp:Password"] = "synthetic",
            ["Smtp:From"] = "sender@example.test"
        }).Build();

    [Fact]
    public void LocalDeliveryRequiresExplicitOptInAndCompleteSettings()
    {
        var config = Settings();
        var env = new MailEnvironment("Development");
        var capture = new ServiceCollection().AddGatherSecurity(config, env);
        Assert.Equal(typeof(FileEmailSender), capture.Single(d => d.ServiceType == typeof(IEmailSender)).ImplementationType);
        config["Smtp:Enabled"] = "true";
        using var provider = new ServiceCollection().AddGatherSecurity(config, env).BuildServiceProvider();
        Assert.IsType<SmtpEmailSender>(provider.GetRequiredService<IEmailSender>());
        config["Smtp:Password"] = null;
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddGatherSecurity(config, env));
    }

    [Fact]
    public async Task SecureDeliveryReachesOnlyTheLoopbackSink()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var generated = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(1));
        // Windows Schannel needs a key handle from the platform certificate loader.
        using var certificate = X509CertificateLoader.LoadPkcs12(generated.Export(X509ContentType.Pfx), (string?)null);
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        var sink = ReceiveAsync(listener, certificate, timeout.Token);
        var sender = new SmtpEmailSender(Settings(), () => new SmtpClient
        {
            ServerCertificateValidationCallback = (_, peer, _, _) => peer?.GetCertHashString() == certificate.Thumbprint
        }, ((IPEndPoint)listener.LocalEndpoint).Port);
        try { await sender.SendAsync("recipient@example.test", "Test delivery", "<p>Local only</p>", timeout.Token); }
        catch { await sink; throw; }
        var message = await sink;
        Assert.Contains("Subject: Test delivery", message);
        Assert.Contains("recipient@example.test", message);
        Assert.Contains("Local only", message);
    }

    private static async Task<string> ReceiveAsync(TcpListener listener, X509Certificate2 certificate, CancellationToken token)
    {
        using var socket = await listener.AcceptTcpClientAsync(token);
        using var tls = new SslStream(socket.GetStream());
        await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = certificate }, token);
        using var reader = new StreamReader(tls);
        using var writer = new StreamWriter(tls) { NewLine = "\r\n", AutoFlush = true };
        await writer.WriteLineAsync("220 localhost");
        Assert.StartsWith("EHLO ", await reader.ReadLineAsync(token));
        await writer.WriteLineAsync("250-localhost\r\n250 AUTH PLAIN");
        Assert.StartsWith("AUTH PLAIN ", await reader.ReadLineAsync(token));
        await writer.WriteLineAsync("235 authenticated");
        Assert.StartsWith("MAIL FROM:", await reader.ReadLineAsync(token));
        await writer.WriteLineAsync("250 OK");
        Assert.StartsWith("RCPT TO:<recipient@example.test>", await reader.ReadLineAsync(token));
        await writer.WriteLineAsync("250 OK");
        Assert.Equal("DATA", await reader.ReadLineAsync(token));
        await writer.WriteLineAsync("354 continue");
        var lines = new List<string>();
        while (await reader.ReadLineAsync(token) is { } line && line != ".") lines.Add(line);
        await writer.WriteLineAsync("250 accepted");
        Assert.Equal("QUIT", await reader.ReadLineAsync(token));
        await writer.WriteLineAsync("221 bye");
        return string.Join("\n", lines);
    }
}
