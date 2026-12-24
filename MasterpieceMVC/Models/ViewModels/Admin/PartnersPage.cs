using MasterpieceMVC.Services.Admin;
using MasterpieceMVC.Services.Partners;

namespace MasterpieceMVC.Models.ViewModels.Admin;

/// <summary>The search on the Partners page. Tab: applications, directory or subscriptions.</summary>
public sealed class PartnersFilter
{
    public string? Tab { get; set; }
    public string? Q { get; set; }
    public string? Status { get; set; }
    public string? Type { get; set; }
    public int Page { get; set; } = 1;
}

/// <summary>One table row. Email is only searched; Detail is the small line under the name.</summary>
public sealed record PartnerListRow(int Id, string Business, string? Email, string? Detail, string Type, string Status);

public sealed class PartnersPage
{
    private const int Size = 8;
    public static readonly (string Key, string Label)[] Tabs =
        [("applications", "Applications"), ("directory", "Directory"), ("subscriptions", "Subscriptions")];

    public PartnersPage(PartnersFilter filter, IReadOnlyList<PartnerApplicationDto> applications,
        IReadOnlyList<AdminPartnerRow> partners, IReadOnlyList<AdminSubscriptionDto> subscriptions)
    {
        Filter = filter;
        if (!Tabs.Any(tab => tab.Key == filter.Tab)) filter.Tab = Tabs[0].Key;
        (Statuses, ReviewAction, var rows) = filter.Tab switch
        {
            "directory" => (["Live", "Not public", "Suspended"], "Partner", partners.Select(row => FromPartner(row, applications))),
            "subscriptions" => (["pending", "active", "scheduled", "expired", "rejected"], "Subscription", subscriptions.Select(FromSubscription)),
            _ => (new[] { "pending", "approved", "rejected" }, "Application", applications.Select(row =>
                new PartnerListRow(row.Id, row.Business, row.Email, row.Email, row.TypeId, row.Status)))
        };
        var search = filter.Q ?? "";
        var found = rows.Where(row => $"{row.Business} {row.Email}".Contains(search, StringComparison.OrdinalIgnoreCase) &&
            (string.IsNullOrEmpty(filter.Status) || row.Status == filter.Status) &&
            (string.IsNullOrEmpty(filter.Type) || row.Type == filter.Type)).ToList();
        var pages = Math.Max(1, (int)Math.Ceiling(found.Count / (double)Size));
        Pager = new(found.Count, Math.Clamp(filter.Page, 1, pages), pages);
        Rows = found.Skip((Pager.Page - 1) * Size).Take(Size).ToList();

        ApplicationsWaiting = applications.Count(row => row.Status == "pending");
        Approved = applications.Count(row => row.Status == "approved");
        Live = applications.Count(row => row.Published);
        SubscriptionsWaiting = subscriptions.Count(row => row.Status == "pending");
    }

    public PartnersFilter Filter { get; }
    public string[] Statuses { get; }
    /// <summary>The dialog a row opens.</summary>
    public string ReviewAction { get; }
    public IReadOnlyList<PartnerListRow> Rows { get; }
    public Pager Pager { get; }
    public int ApplicationsWaiting { get; }
    public int Approved { get; }
    public int Live { get; }
    public int SubscriptionsWaiting { get; }
    /// <summary>A partner whose dialog opens with the page, after a decision in that dialog.</summary>
    public PartnerDetails? Open { get; set; }

    private static PartnerListRow FromPartner(AdminPartnerRow row, IReadOnlyList<PartnerApplicationDto> applications)
    {
        var application = applications.FirstOrDefault(item => item.PartnerId == row.Id);
        return new(row.Id, row.Name, application?.Email, application?.Email ?? application?.City, row.Type, PartnerDetails.StateOf(row));
    }

    private static PartnerListRow FromSubscription(AdminSubscriptionDto row) =>
        new(row.Id, row.Business, null, SubscriptionDetails.Summary(row), row.Type, row.Status);
}

/// <summary>A partner of the directory with every listing. ApplicationId is null for partners without an application.</summary>
public sealed record PartnerDetails(AdminPartnerRow Partner, int? ApplicationId, IReadOnlyList<AdminListingRow> Listings)
{
    public bool Suspended => Partner.Status == "suspended";
    public string State => StateOf(Partner);

    public static string StateOf(AdminPartnerRow row) =>
        row.Status == "suspended" ? "Suspended" : row.Published ? "Live" : "Not public";

    public static string KindName(string kind) => kind switch
    {
        "offer" => "Group offer", "menu_item" => "Menu item", "activity" => "Activity",
        "guide_place" => "Guided place", "service" => "Service", _ => ""
    };
}

public static class SubscriptionDetails
{
    public static string PlanName(string plan) => plan switch
    {
        "trial" => "Free month", "monthly" => "Monthly", "yearly" => "Yearly", _ => plan
    };

    public static string Price(decimal price, string free) => price == 0 ? free : Helpers.PageText.Number(price) + " JD";

    /// <summary>"Monthly · 15 JD · until 2027-01-31"</summary>
    public static string Summary(AdminSubscriptionDto row) =>
        $"{PlanName(row.Plan)} · {Price(row.Price, "free")}" + (row.EndsOn is { } end ? $" · until {end:yyyy-MM-dd}" : "");
}
