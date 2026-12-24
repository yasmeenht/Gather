namespace MasterpieceMVC.Helpers;

/// <summary>Addresses of the room pages, for services and ViewModels that have no Url helper.</summary>
public static class PageLinks
{
    public const string Rooms = "/pages/rooms/rooms.html";
    public const string Archive = "/pages/archive/archive.html";
    public const string CreateRoom = "/pages/create/create.html";

    public static string Room(string id) => "/pages/room/room.html?room=" + id;
    public static string Invite(string id) => "/pages/invite/invite.html?room=" + id;
    public static string Preferences(string id) => "/pages/preferences/preferences.html?room=" + id;
    public static string Combine(string id) => "/Preferences/Combine/" + id;
    public static string Recommendations(string id) => "/Recommendations/Index/" + id;
    public static string Voting(string id) => "/Voting/Index/" + id;
    public static string FinalPlan(string id) => "/pages/final/final.html?room=" + id;
    public static string EventOffers(string id) => "/EventOffers/Index/" + id;
    public static string Messages(string id) => "/pages/messages/messages.html?room=" + id;
    public static string Gallery(string id) => "/pages/gallery/gallery.html?archive=a-" + id;
}
