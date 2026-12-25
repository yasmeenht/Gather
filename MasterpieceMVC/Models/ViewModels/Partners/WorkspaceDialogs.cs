using MasterpieceMVC.Models.Dtos.Requests;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Partners;

namespace MasterpieceMVC.Models.ViewModels.Partners;

// What the workspace dialogs show. An empty item means "add a new one".

public sealed record MenuItemDialog(WorkspaceMenuItem? Item, IReadOnlyList<WorkspaceMenuCategory> Categories);
public sealed record OfferDialog(WorkspaceOffer? Offer, IReadOnlyList<WorkspaceMenuItem> Dishes, DateOnly Today);
public sealed record ActivityDialog(WorkspaceActivity? Activity, Partner Partner);
public sealed record SessionDialog(WorkspaceSession? Session, IReadOnlyList<WorkspaceActivity> Activities, int? ActivityId, DateOnly Tomorrow);
/// <summary>Who is affected by cancelling a session, and the sessions the partner can suggest instead.</summary>
public sealed record SessionCancelDialog(int Id, string Activity, string When, int Groups, int WalkIns, IReadOnlyList<SessionChoice> Others);
public sealed record SessionChoice(int Id, string Text);
/// <summary>Everyone who holds seats on a session. Unnamed = seats counted before bookings had names.</summary>
public sealed record SessionBookingsDialog(int Id, string Activity, string When, short Capacity, short Booked, int Unnamed, bool CanChange, IReadOnlyList<BookedSeats> Rows);
public sealed record BookedSeats(int Id, int? RequestId, string Name, short Seats, DateTime CreatedAt, DateTime? ReleasedAt);
public sealed record GuidePlaceDialog(WorkspaceGuidePlace? Place, int? PlaceId, IReadOnlyList<WorkspaceDestination> Destinations);
public sealed record EventPhotoDialog(EventPhotoDto Photo, EventPhotoOwner Owner, int OwnerId);

/// <summary>One line of a price offer: the package, or an extra feature.</summary>
public sealed record EventOfferLine(string Kind, int SourceId, string Name, decimal Price, bool PerGuest, short Quantity, string? Note);

/// <summary>The board where an organiser puts a price offer together: one package and optional features.</summary>
public sealed record EventOfferDialog(HubInquiryDto Request, IReadOnlyList<EventPackageDto> Packages, IReadOnlyList<EventFeatureDto> Features,
    IReadOnlyList<EventOfferLine> Lines)
{
    public decimal Total => Lines.Sum(line => line.Price * line.Quantity * (line.PerGuest ? Request.Size : 1));

    /// <summary>Starts from the offer that was sent before, as far as its package and features are still visible.</summary>
    public static EventOfferDialog? For(HubInquiryDto request, EventSectionsDto sections)
    {
        var packages = sections.Packages.Where(row => !row.IsHidden).ToList();
        var features = sections.Features.Where(row => !row.IsHidden).ToList();
        if (packages.Count == 0) return null;

        var earlier = request.Quote?.Lines ?? [];
        var earlierPackage = earlier.FirstOrDefault(line => line.Kind == "package" && packages.Any(row => row.Id == line.SourceId));
        var package = packages.FirstOrDefault(row => row.Id == earlierPackage?.SourceId) ?? packages[0];
        var lines = new List<EventOfferLine>
        {
            new("package", package.Id, package.Title, package.Price, false, earlierPackage?.Quantity ?? 1, earlierPackage?.Note)
        };
        foreach (var line in earlier.Where(line => line.Kind == "feature"))
            if (features.FirstOrDefault(row => row.Id == line.SourceId) is { } feature)
                lines.Add(new("feature", feature.Id, feature.Name, feature.Price, feature.Unit == "per_guest", line.Quantity, line.Note));
        return new(request, packages, features, lines);
    }
}
