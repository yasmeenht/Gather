using MasterpieceMVC.Models.Dtos.Requests;

namespace MasterpieceMVC.Models.ViewModels.Messages;

/// <summary>The conversations page: the inbox on the left and one open conversation.</summary>
public class MessagesViewModel
{
    /// <summary>Set when the page shows only one room's conversations.</summary>
    public int? RoomId { get; set; }
    public IReadOnlyList<ConversationThreadDto> Threads { get; set; } = [];
    public ConversationThreadDto? Current { get; set; }
    public ConversationDto? Conversation { get; set; }
    /// <summary>What the person typed, kept when it could not be sent.</summary>
    public string? Reply { get; set; }
}

/// <summary>The bell: the latest notifications of the signed-in person.</summary>
public record NotificationsViewModel(IReadOnlyList<BellNotificationDto> Items, int Unread);
