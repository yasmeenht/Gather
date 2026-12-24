using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Admin;

/// <summary>One page of a list. Total counts every row that matches the search.</summary>
public record AdminPage<T>(int Total, int Page, int Size, IReadOnlyList<T> Rows)
{
    public int Pages => Math.Max(1, (int)Math.Ceiling(Total / (double)Size));
}

public record AdminStatusInput(string? Status, string? Reason);
public record AdminUserRow(int Id, string Name, string Email, int Color, string Joined, int Rooms, string Status, string Subscription);
public record AdminUserDetails(AdminUserRow User, string? StatusReason);
public record AdminRoomRow(int Id, string Name, string Type, string CreatedDate, string Status, string Creator, int Members);

internal static class AdminPaging
{
    internal static async Task<(int Total, int Page, int Size)> CountAsync<T>(
        IQueryable<T> query, int page, int size, CancellationToken cancellationToken)
    {
        size = Math.Clamp(size, 1, 50);
        var total = await query.CountAsync(cancellationToken);
        return (total, Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(total / (double)size))), size);
    }

    internal static string Label(string status) => char.ToUpperInvariant(status[0]) + status[1..];
}

public record AdminDecision(int StatusCode, string? Message = null);
