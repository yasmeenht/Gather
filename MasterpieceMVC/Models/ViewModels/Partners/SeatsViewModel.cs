using System.ComponentModel.DataAnnotations;
using MasterpieceMVC.Services.Requests;

namespace MasterpieceMVC.Models.ViewModels.Partners;

/// <summary>The seats a restaurant gives to Gather: the normal number, special times, and how full the next days are.</summary>
public sealed class SeatsViewModel
{
    public required int? TotalSeats { get; init; }
    public required int? GatherSeats { get; init; }
    public required int VisitMinutes { get; init; }
    public required bool ReadOnly { get; init; }
    public required IReadOnlyList<(int Id, SeatWindow Window)> Windows { get; init; }
    public required IReadOnlyList<int> Hours { get; init; }
    public required IReadOnlyList<SeatDay> Week { get; init; }
}

public sealed record SeatDay(DateOnly Date, bool Blocked, IReadOnlyList<SeatHour?> Hours);

/// <summary>The busiest moment of one hour. A closed hour is null.</summary>
public sealed record SeatHour(int People, int? Seats);

public sealed record HubSeatsInput([Range(1, 10000, ErrorMessage = "Enter how many seats Gather may use.")] short GatherSeats,
    [Range(30, 480, ErrorMessage = "Choose how long a group stays.")] short VisitMinutes);

public sealed record HubSeatWindowInput(int[]? Days, TimeOnly? From, TimeOnly? To, [Range(0, 10000, ErrorMessage = "Enter 0 or more seats.")] short Seats);
