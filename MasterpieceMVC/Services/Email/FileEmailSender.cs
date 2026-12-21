using System.Net;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace MasterpieceMVC.Services.Email;

/// <summary>Local test inbox. Never include addresses in file names, headers or logs.</summary>
public sealed class FileEmailSender(IWebHostEnvironment environment, ILogger<FileEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default)
    {
        var folder = PrivateInbox(environment);
        RemoveExpired(folder, DateTime.UtcNow);
        var name = $"gather-{Guid.NewGuid():N}.html";
        var path = Path.Combine(folder.FullName, name);
        var header = $"<!doctype html><meta charset=\"utf-8\"><title>{WebUtility.HtmlEncode(subject)}</title>";
        var content = Encoding.UTF8.GetBytes(header + Environment.NewLine + htmlBody);
        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            Share = FileShare.None,
            Options = FileOptions.Asynchronous
        };
        if (!OperatingSystem.IsWindows())
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        await using var output = new FileStream(path, options);
        await output.WriteAsync(content, cancellationToken);
        logger.LogInformation("Development mail saved as {FileName}", name);
    }

    internal static DirectoryInfo PrivateInbox(IWebHostEnvironment environment)
    {
        if (!environment.IsDevelopment())
            throw new InvalidOperationException("File capture is for Development only.");

        var data = Directory.CreateDirectory(Path.Combine(environment.ContentRootPath, "App_Data"));
        RejectLink(data);
        var folder = new DirectoryInfo(Path.Combine(data.FullName, "mail"));
        if (folder.Exists) RejectLink(folder);
        if (OperatingSystem.IsWindows())
        {
            using var identity = WindowsIdentity.GetCurrent();
            var security = new DirectorySecurity();
            security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
            security.AddAccessRule(new FileSystemAccessRule(identity.User!, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            if (!folder.Exists) folder.Create(security);
            folder.SetAccessControl(security);
        }
        else
        {
            const UnixFileMode owner = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
            Directory.CreateDirectory(folder.FullName, owner);
            File.SetUnixFileMode(folder.FullName, owner);
        }
        return folder;
    }

    private static void RejectLink(DirectoryInfo directory)
    {
        if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("The development inbox cannot use a linked directory.");
    }

    internal static void RemoveExpired(DirectoryInfo folder, DateTime now)
    {
        foreach (var file in folder.EnumerateFiles("gather-*.html"))
        {
            if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(file.Name)[7..], "N", out _) ||
                (file.Attributes & FileAttributes.ReparsePoint) != 0 || file.LastWriteTimeUtc > now.AddMinutes(-15))
                continue;
            file.Delete();
        }
    }
}

public sealed class DevelopmentMailCleanup(IWebHostEnvironment environment, ILogger<DevelopmentMailCleanup> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));
        do
        {
            try { FileEmailSender.RemoveExpired(FileEmailSender.PrivateInbox(environment), DateTime.UtcNow); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning("Development mail cleanup failed. Check inbox permissions.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}

/// <summary>Used outside Development until a real mail provider is configured. Fails loudly instead of losing mail.</summary>
public sealed class UnconfiguredEmailSender : IEmailSender
{
    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("No email provider is configured for this environment.");
}
