using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Admin;

public record AdminPage<T>(int Total, int Page, int Size, IReadOnlyList<T> Rows);
public record AdminStatusInput(string? Status, string? Reason);
public record AdminUserRow(int Id, string N, string E, int C, string J, int G, string S, string Subscription);
public record AdminUserDetails(int Id, string N, string E, int C, string J, int G, string S, string Subscription,
    [property: System.Text.Json.Serialization.JsonPropertyName("status_reason")] string? StatusReason);
public record AdminRoomMember(string? Name = null, bool Host = false);
public record AdminRoomRow(int Id, string Name, string Type, string CreatedDate, string AdminStatus,
    IReadOnlyList<AdminRoomMember> Members);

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
