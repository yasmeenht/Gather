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
public sealed record EventPhotoDialog(EventPhotoDto Photo, EventPhotoOwner Owner, int OwnerId);
