namespace MasterpieceMVC.Helpers;

/// <summary>Addresses of the room pages, for services and ViewModels that have no Url helper.</summary>
public static class PageLinks
{
    public const string Rooms = "/Rooms";
    public const string Archive = "/Memories/Archive";
    public const string CreateRoom = "/Rooms/Create";

    public static string Room(string id) => "/Rooms/Details/" + id;
    public static string Join(string code) => "/Rooms/Join?code=" + Uri.EscapeDataString(code);
    public static string Invite(string id) => "/Rooms/Invite/" + id;
    public static string Preferences(string id) => "/Preferences/Index/" + id;
    public static string Combine(string id) => "/Preferences/Combine/" + id;
    public static string Recommendations(string id) => "/Recommendations/Index/" + id;
    public static string Voting(string id) => "/Voting/Index/" + id;
    public static string FinalPlan(string id) => "/FinalPlan/Index/" + id;
    public static string Studio(int requestId) => "/Studio/Index/" + requestId;
    public static string EventOffers(string id) => "/EventOffers/Index/" + id;
    public static string Messages(string id) => "/Messages/Index/" + id;
    public static string Gallery(string id) => "/Memories/Gallery/" + id;
}
