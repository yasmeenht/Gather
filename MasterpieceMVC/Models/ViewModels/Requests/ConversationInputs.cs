using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.ViewModels.Requests;

public sealed record MessageInput([Required, StringLength(1000)] string Body);
public sealed record ReadNotificationsInput([Range(1, int.MaxValue)] int? Id);
