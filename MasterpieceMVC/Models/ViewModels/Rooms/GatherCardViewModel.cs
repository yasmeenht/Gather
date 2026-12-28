using MasterpieceMVC.Services.Rooms;

namespace MasterpieceMVC.Models.ViewModels.Rooms;

/// <summary>The small card of a Gather. Style holds its colour and the text colour that is readable on it.</summary>
public record GatherCardViewModel(string RoomId, string Name, GatherTypeInfo Type, string Style);
