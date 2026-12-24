using System.Globalization;
using MasterpieceMVC.Services.Admin;

namespace MasterpieceMVC.Models.ViewModels.Admin;

// ---------- the four lists: the search that was sent, and one page of rows ----------

public sealed record UsersPage(string? Q, string? Status, AdminPage<AdminUserRow> List);
public sealed record RoomsPage(string? Q, string? Status, DateOnly? From, AdminPage<AdminRoomRow> List);
public sealed record PlacesPage(string? Q, string? Status, AdminPage<AdminPlaceRow> List);
public sealed record ReportsPage(string? Status, int Open, AdminPage<AdminReportRow> List);

// ---------- shared pieces ----------

/// <summary>A number card at the top of a page.</summary>
public sealed record Kpi(string Label, string Value, string Note)
{
    public Kpi(string label, long value, string note) : this(label, value.ToString(CultureInfo.InvariantCulture), note) { }
}

/// <summary>"Previous" and "Next". The buttons belong to the filter form, so the search stays.</summary>
public sealed record Pager(int Total, int Page, int Pages);

/// <summary>A choice in the filter form. The first, empty choice shows the label.</summary>
public sealed record FilterSelect(string Name, string Label, string? Chosen, params string[] Values);

/// <summary>
/// The "are you sure?" dialog. The form posts to the address the dialog came from.
/// ReasonMinimum 0: no reason is asked.
/// </summary>
public sealed record ConfirmDialog(string Title, string Text, int ReasonMinimum = 0);

/// <summary>A dialog that asks for the reason of a decision. The partner reads it.</summary>
public sealed record ReasonDialog(string Title, string Text);

/// <summary>The form of a place. Id is null for a new one.</summary>
public sealed record PlaceForm(int? Id, PlaceInput? Input, IReadOnlyList<AdminPlaceCity> Cities);
