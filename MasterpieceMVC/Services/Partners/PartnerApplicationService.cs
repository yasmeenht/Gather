using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Email;
using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Text.Json;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Partners;

public sealed class PartnerApplicationForm
{
    [Required] public string TypeId { get; set; } = "";
    [Required, StringLength(100)] public string Owner { get; set; } = "";
    [StringLength(120)] public string? Business { get; set; }
    [Required, EmailAddress, StringLength(254)] public string Email { get; set; } = "";
    [Required, StringLength(20)] public string Phone { get; set; } = "";
    [StringLength(20)] public string? Whatsapp { get; set; }
    public int CityId { get; set; }
    [StringLength(140)] public string? Area { get; set; }
    [StringLength(200)] public string? StreetAddress { get; set; }
    [StringLength(500)] public string? MapLocation { get; set; }
    [StringLength(4000)] public string Answers { get; set; } = "{}";
    /// <summary>The chosen answers of the form, for example Choices[cuisine]. The controller turns them into Answers.</summary>
    public Dictionary<string, List<string>> Choices { get; set; } = [];
    [StringLength(300)] public string? Authority { get; set; }
    [StringLength(300)] public string? Portfolio { get; set; }
    public bool Consent { get; set; }
}

public sealed record PartnerProofDto(string? Name, string? DownloadUrl, string? Text);
public sealed record PartnerCityDto(int Id, string Name);
public sealed record PartnerApplicationDto(
    int Id, string TypeId, string Status, string Business, string Owner, string Email, string Phone, string? Whatsapp,
    int CityId, string City, string? Area, string? StreetAddress, string? MapLocation, JsonElement Details,
    IReadOnlyDictionary<string, PartnerProofDto> Proof, DateTime Submitted, string? Reason, int? PartnerId, bool Published);

public sealed record PartnerProofDownload(string Path, string Name, string ContentType);

public sealed class PartnerApplicationService(GatherDbContext db, IWebHostEnvironment environment, ILogger<PartnerApplicationService> logger,
    IEmailSender? email = null, PublicLinks? links = null)
{
    private static readonly Dictionary<string, string[]> RequiredFiles = new()
    {
        ["restaurant"] = ["registration", "permit"], ["activity"] = ["license", "insurance"],
        ["guide"] = ["license"], ["events"] = ["registration"]
    };
    private static readonly Dictionary<string, string> Prices = new()
    {
        ["$ · under 8 JD"] = "low", ["$$ · 8–18 JD"] = "medium", ["$$$ · 18 JD+"] = "high"
    };
    private static readonly Dictionary<string, string> Sizes = new()
    {
        ["Up to 6"] = "up_to_6", ["7–15"] = "7_to_15", ["16+"] = "16_plus"
    };
    private static readonly Dictionary<string, string> TagKinds = new()
    {
        ["cuisine"] = "cuisine", ["dietary"] = "dietary", ["atmosphere"] = "atmosphere", ["intensity"] = "intensity",
        ["environment"] = "setting", ["languages"] = "language", ["eventTypes"] = "occasion", ["category"] = "activity"
    };

    private string Root => Path.Combine(environment.ContentRootPath, "App_Data", "applications");
    private IQueryable<PartnerApplication> Applications => db.PartnerApplications.AsNoTracking()
        .Include(row => row.City).Include(row => row.ApplicationProofs).Include(row => row.Partner);

    public Task<List<PartnerCityDto>> CitiesAsync(CancellationToken token) =>
        db.Cities.AsNoTracking().OrderBy(city => city.Name).Select(city => new PartnerCityDto(city.Id, city.Name)).ToListAsync(token);

    public async Task<PartnerApplicationDto?> MineAsync(int userId, CancellationToken token)
    {
        var row = await Applications.Where(row => row.UserId == userId)
            .OrderByDescending(row => row.Status == "approved" || row.Status == "pending")
            .ThenByDescending(row => row.SubmittedAt).ThenByDescending(row => row.Id).FirstOrDefaultAsync(token);
        return row is null ? null : ToDto(row);
    }

    public async Task<List<PartnerApplicationDto>> ListAsync(CancellationToken token) =>
        (await Applications.OrderByDescending(row => row.Status == "pending")
            .ThenByDescending(row => row.SubmittedAt).ThenByDescending(row => row.Id).ToListAsync(token)).Select(ToDto).ToList();

    public async Task<PartnerApplicationDto?> DetailsAsync(int id, CancellationToken token)
    {
        var row = await Applications.FirstOrDefaultAsync(row => row.Id == id, token);
        return row is null ? null : ToDto(row);
    }

    /// <summary>A first application starts with what the account already told us. The person can still change it.</summary>
    public async Task<PartnerApplicationForm> StartAsync(int? userId, string typeId, CancellationToken token)
    {
        var me = userId is null ? null : await db.Users.AsNoTracking().Where(user => user.Id == userId)
            .Select(user => new { user.FullName, user.Email, user.PhoneNumber, user.CityId }).FirstOrDefaultAsync(token);
        return new PartnerApplicationForm { TypeId = typeId, Owner = me?.FullName ?? "", Email = me?.Email ?? "", Phone = me?.PhoneNumber ?? "", CityId = me?.CityId ?? 0 };
    }

    public async Task<RoomResult> SubmitAsync(int userId, PartnerApplicationForm form, IFormFileCollection files, CancellationToken token)
    {
        if (await AccountRoles.IsAdministratorAsync(db, userId, token))
            return new(RoomOutcome.Forbidden, "An administrator account can’t apply. Use a personal account.");
        // Documents and applications always belong to an account with a confirmed email.
        if (!await db.Users.AnyAsync(user => user.Id == userId && user.EmailConfirmed && user.Status == UserStatuses.Active, token))
            return RoomResult.Invalid("Confirm your email before you send an application.");
        var owner = form.Owner.Trim();
        // A guide may give a public or business name; without one, the guide is listed under their own name.
        var business = form.TypeId == "guide" ? Clean(form.Business) ?? owner : form.Business?.Trim();
        var area = Clean(form.Area);
        var whatsapp = Clean(form.Whatsapp);
        var map = Clean(form.MapLocation);
        if (!RequiredFiles.TryGetValue(form.TypeId, out var required) || owner.Length == 0 ||
            string.IsNullOrEmpty(business) || string.IsNullOrWhiteSpace(form.Phone) || !form.Consent)
            return RoomResult.Invalid("Complete your details and accept the partner terms.");
        if (form.TypeId == "guide" && whatsapp is null)
            return RoomResult.Invalid("Enter a WhatsApp number for your guide application.");
        if (form.TypeId != "guide" && (area is null || !Uri.TryCreate(map, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length != 0))
            return RoomResult.Invalid("Enter an area and a valid HTTPS map link.");
        if (!await db.Cities.AnyAsync(city => city.Id == form.CityId, token))
            return RoomResult.Invalid("Choose a city from the list.");
        JsonElement answers;
        try
        {
            using var parsed = JsonDocument.Parse(form.Answers);
            if (parsed.RootElement.ValueKind != JsonValueKind.Object)
                return RoomResult.Invalid("Application answers must be a JSON object.");
            answers = parsed.RootElement.Clone();
        }
        catch (JsonException) { return RoomResult.Invalid("Application answers must be a JSON object."); }

        var price = Choice(answers, "price");
        var size = Choice(answers, "groupSize");
        if ((form.TypeId == "restaurant" && price is null) || (form.TypeId == "activity" && size is null) ||
            (price is not null && !Prices.ContainsKey(price)) || (size is not null && !Sizes.ContainsKey(size)))
            return RoomResult.Invalid("Choose a valid price range or group size.");
        if (form.TypeId == "guide" && Clean(form.Authority) is null ||
            form.TypeId == "events" && Clean(form.Portfolio) is null)
            return RoomResult.Invalid("Fill in the verification details.");
        var supplied = new Dictionary<string, (IFormFile File, ProofFileType Type)>();
        foreach (var file in files)
        {
            if (!required.Contains(file.Name) || supplied.ContainsKey(file.Name))
                return RoomResult.Invalid("Choose one file for each requested document.");
            var type = await PartnerProofFile.InspectAsync(file, token);
            if (type is null) return InvalidProof();
            supplied.Add(file.Name, (file, type));
        }

        await using var transaction = await db.Database.BeginTransactionAsync(token);
        // The user row serves as a mutex even before the user's first application exists.
        await db.Database.SqlQuery<int>($"SELECT id AS [Value] FROM users WITH (UPDLOCK, ROWLOCK) WHERE id = {userId}")
            .ToListAsync(token);
        var latest = await db.PartnerApplications.Where(row => row.UserId == userId)
            .OrderByDescending(row => row.Status == "approved" || row.Status == "pending")
            .ThenByDescending(row => row.SubmittedAt).ThenByDescending(row => row.Id).Select(row => (int?)row.Id)
            .FirstOrDefaultAsync(token);
        var application = latest is int id ? await LockApplicationAsync(id, token) : null;
        if (application?.Status is "approved" or "pending")
            return RoomResult.Conflict("You already have an application under review or approved.");

        if (application is not null) await db.Entry(application).Collection(row => row.ApplicationProofs).LoadAsync(token);
        if (required.Any(kind => !supplied.ContainsKey(kind) &&
            !(application?.ApplicationProofs.Any(proof => proof.Kind == kind && proof.FilePath != null) ?? false)))
            return RoomResult.Invalid("Upload each requested proof before submitting.");

        if (application is null)
        {
            application = new PartnerApplication { UserId = userId };
            db.PartnerApplications.Add(application);
        }
        application.PartnerType = form.TypeId;
        application.OwnerName = owner;
        application.BusinessName = business;
        application.Email = form.Email.Trim();
        application.Phone = form.Phone.Trim();
        application.Whatsapp = whatsapp;
        application.CityId = form.CityId;
        application.Area = area;
        application.StreetAddress = Clean(form.StreetAddress);
        application.MapUrl = map;
        application.PriceRange = price is null ? null : Prices[price];
        application.GroupSize = size is null ? null : Sizes[size];
        application.Answers = form.Answers;
        application.ConsentedAt = application.SubmittedAt = DateTime.UtcNow;
        application.Status = "pending";
        application.ReviewedBy = null;
        application.ReviewedAt = null;
        application.DecisionReason = null;

        var added = new List<string>();
        var obsolete = new List<string>();
        try
        {
            await db.SaveChangesAsync(token);
            var textKind = form.TypeId == "guide" ? "authority" : form.TypeId == "events" ? "portfolio" : null;
            foreach (var proof in application.ApplicationProofs.Where(row => !required.Contains(row.Kind) && row.Kind != textKind).ToList())
            {
                if (proof.FilePath is { } oldPath) obsolete.Add(oldPath);
                db.ApplicationProofs.Remove(proof);
            }
            foreach (var (kind, upload) in supplied)
                await StoreAsync(application, kind, upload.File, upload.Type, added, obsolete, token);
            if (textKind is not null)
                GetProof(application, textKind).TextValue = textKind == "authority" ? Clean(form.Authority) : Clean(form.Portfolio);
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
        }
        catch
        {
            foreach (var path in added) DeleteFile(path);
            throw;
        }
        foreach (var path in obsolete) DeleteFile(path);
        return RoomResult.Ok;
    }

    public async Task<RoomResult> UploadAsync(int applicationId, int userId, string kind, IFormFile file, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var application = await LockApplicationAsync(applicationId, token);
        if (application?.UserId != userId) return RoomResult.NotFound;
        if (application.Status == "approved") return RoomResult.Conflict("Approved proofs are read-only.");
        if (!RequiredFiles[application.PartnerType].Contains(kind)) return RoomResult.Invalid("This proof is not requested.");
        var type = await PartnerProofFile.InspectAsync(file, token);
        if (type is null) return InvalidProof();
        await db.Entry(application).Collection(row => row.ApplicationProofs).LoadAsync(token);
        var added = new List<string>();
        var obsolete = new List<string>();
        try
        {
            await StoreAsync(application, kind, file, type, added, obsolete, token);
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
        }
        catch
        {
            foreach (var path in added) DeleteFile(path);
            throw;
        }
        foreach (var path in obsolete) DeleteFile(path);
        return RoomResult.Ok;
    }

    public async Task<PartnerProofDownload?> DownloadAsync(int proofId, int userId, bool admin, CancellationToken token)
    {
        admin = admin && await AccountRoles.IsActiveAdministratorAsync(db, userId, token);
        var proof = await db.ApplicationProofs.AsNoTracking()
            .Where(row => row.Id == proofId && (admin || row.Application.UserId == userId))
            .Select(row => new { row.FilePath, row.FileName, row.ApplicationId }).FirstOrDefaultAsync(token);
        if (proof?.FilePath is not { } stored ||
            PartnerProofFile.ContentType(Path.GetExtension(stored)) is not { } mime ||
            !string.Equals(stored, Path.Combine(proof.ApplicationId.ToString(), Path.GetFileName(stored)), StringComparison.Ordinal))
            return null;
        var path = Path.Combine(Root, stored);
        return File.Exists(path) ? new(path, proof.FileName ?? "document", mime) : null;
    }

    public async Task<RoomResult> DecideAsync(int id, int adminId, bool approve, string? rejectionReason, CancellationToken token)
    {
        if (!await AccountRoles.IsActiveAdministratorAsync(db, adminId, token)) return RoomResult.Forbidden("Administrator access is required.");
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var application = await LockApplicationAsync(id, token);
        if (application is null) return RoomResult.NotFound;
        if (application.Status != "pending") return RoomResult.Ok;
        var reason = Clean(rejectionReason);
        if (!approve && (reason is null || reason.Length is < 3 or > 300))
            return RoomResult.Invalid("Enter a rejection reason of 3 to 300 characters.");
        if (application.UserId is not int ownerId)
            return RoomResult.Invalid("This application has no signed-in owner.");

        application.Status = approve ? "approved" : "rejected";
        application.ReviewedBy = adminId;
        application.ReviewedAt = DateTime.UtcNow;
        application.DecisionReason = approve ? null : reason;
        if (approve)
        {
            var partner = new Partner
            {
                Application = application, OwnerId = ownerId, PartnerType = application.PartnerType,
                Name = application.BusinessName, Email = application.Email, Phone = application.Phone,
                Whatsapp = application.Whatsapp, CityId = application.CityId, Area = application.Area,
                StreetAddress = application.StreetAddress, MapUrl = application.MapUrl, PriceRange = application.PriceRange,
                Status = "active", IsPublished = false
            };
            using var document = JsonDocument.Parse(application.Answers);
            var selected = new HashSet<(string Kind, string Name)>();
            if (document.RootElement.ValueKind == JsonValueKind.Object)
                foreach (var field in document.RootElement.EnumerateObject())
                {
                    if (!TagKinds.TryGetValue(field.Name, out var kind)) continue;
                    if (field.Value.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in field.Value.EnumerateArray())
                            if (item.ValueKind == JsonValueKind.String)
                                selected.Add((kind, item.GetString()!.ToUpperInvariant()));
                    }
                    else if (field.Value.ValueKind == JsonValueKind.String)
                        selected.Add((kind, field.Value.GetString()!.ToUpperInvariant()));
                }
            var kinds = selected.Select(item => item.Kind).Distinct().ToArray();
            var tags = await db.Tags.AsNoTracking().Where(row => kinds.Contains(row.Kind))
                .Select(row => new { row.Id, row.Kind, row.Name }).ToListAsync(token);
            foreach (var tag in tags.Where(row => selected.Contains((row.Kind, row.Name.ToUpperInvariant()))))
                partner.PartnerTags.Add(new PartnerTag { TagId = tag.Id });
            db.Partners.Add(partner);
            db.Notifications.Add(new Notification
            {
                Partner = partner, UserId = ownerId, ActorId = adminId, Kind = "partner_notice",
                Title = "Your partner application was approved", Detail = application.BusinessName
            });
        }
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        await MailDecisionAsync(application, approve, reason);
        return RoomResult.Ok;
    }

    /// <summary>The decision is already saved. A mail that cannot be sent never undoes it.</summary>
    private async Task MailDecisionAsync(PartnerApplication application, bool approved, string? reason)
    {
        if (email is null || links is null) return;
        var business = WebUtility.HtmlEncode(application.BusinessName);
        var link = $"<p><a href=\"{links.Application()}\">{links.Application()}</a></p>";
        try
        {
            await email.SendAsync(application.Email, approved ? "Your Gather partner application was approved" : "Your Gather partner application needs a change",
                approved
                    ? $"<p>Hi,</p><p><b>{business}</b> is approved. Open your workspace to set up your listing.</p>{link}"
                    : $"<p>Hi,</p><p>We could not approve <b>{business}</b> yet. The team left you this note:</p><p>{WebUtility.HtmlEncode(reason)}</p><p>You can edit your application and send it again.</p>{link}");
        }
        catch (Exception error) { logger.LogWarning(error, "The decision mail of application {Id} was not sent.", application.Id); }
    }

    /// <summary>The open or refused application of a member, for the dashboard. An approved owner works in the workspace.</summary>
    public async Task<string?> OpenStatusAsync(int userId, CancellationToken token)
    {
        var status = await db.PartnerApplications.Where(row => row.UserId == userId).OrderByDescending(row => row.Id)
            .Select(row => row.Status).FirstOrDefaultAsync(token);
        return status == "approved" ? null : status;
    }

    private async Task<PartnerApplication?> LockApplicationAsync(int id, CancellationToken token) =>
        (await db.PartnerApplications.FromSql($"SELECT * FROM partner_applications WITH (UPDLOCK, ROWLOCK) WHERE id = {id}")
            .ToListAsync(token)).SingleOrDefault();

    private async Task StoreAsync(PartnerApplication application, string kind, IFormFile file, ProofFileType type,
        List<string> added, List<string> obsolete, CancellationToken token)
    {
        var stored = Path.Combine(application.Id.ToString(), Guid.NewGuid().ToString("N") + type.Extension);
        var fullPath = Path.Combine(Root, stored);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        added.Add(stored);
        await using (var output = new FileStream(fullPath, FileMode.CreateNew))
            await file.CopyToAsync(output, token);
        var proof = GetProof(application, kind);
        if (proof.FilePath is { } previous) obsolete.Add(previous);
        var name = new string(Path.GetFileName(file.FileName.Replace('\\', '/')).Where(c => !char.IsControl(c)).Take(200).ToArray());
        proof.FileName = name.Length == 0 ? "document" + type.Extension : name;
        proof.FilePath = stored;
        proof.SizeBytes = (int)file.Length;
        proof.UploadedAt = DateTime.UtcNow;
        proof.TextValue = null;
    }

    private void DeleteFile(string path)
    {
        try { File.Delete(Path.Combine(Root, path)); }
        catch (IOException ex) { logger.LogWarning(ex, "Could not clean up a replaced application proof"); }
        catch (UnauthorizedAccessException ex) { logger.LogWarning(ex, "Could not clean up a replaced application proof"); }
    }

    private static ApplicationProof GetProof(PartnerApplication application, string kind)
    {
        var proof = application.ApplicationProofs.FirstOrDefault(row => row.Kind == kind);
        if (proof is not null) return proof;
        proof = new ApplicationProof { Kind = kind };
        application.ApplicationProofs.Add(proof);
        return proof;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static string? Choice(JsonElement answers, string key) =>
        answers.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    private static RoomResult InvalidProof() => RoomResult.Invalid("Upload a genuine PDF, PNG or JPG between 1 byte and 1 MB.");

    private static PartnerApplicationDto ToDto(PartnerApplication row)
    {
        using var answers = JsonDocument.Parse(row.Answers);
        return new(row.Id, row.PartnerType, row.Status, row.BusinessName, row.OwnerName, row.Email, row.Phone, row.Whatsapp,
            row.CityId, row.City.Name, row.Area, row.StreetAddress, row.MapUrl, answers.RootElement.Clone(),
            row.ApplicationProofs.ToDictionary(proof => proof.Kind, proof => new PartnerProofDto(proof.FileName,
                proof.FilePath is null ? null : $"/Partners/Proof/{proof.Id}", proof.TextValue)),
            row.SubmittedAt, row.DecisionReason, row.Partner?.Id, row.Partner?.IsPublished == true);
    }
}
