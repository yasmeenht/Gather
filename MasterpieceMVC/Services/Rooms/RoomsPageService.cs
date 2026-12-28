using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.ViewModels.Rooms;
using MasterpieceMVC.Models.ViewModels.Shared;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>Builds the ViewModels of the rooms list, the room page, the invitation and the invite page.</summary>
public class RoomsPageService(RoomQueryService rooms, ConversationService conversations, DesignCatalog design, ReplanService replan)
{
    private static readonly string[] InviteColors = ["#FFE17A", "#8CE7C0", "#C9C2FF", "#FFB8A6", "#A9D4FF", "#F7C6E8"];

    public const int RoomsPerPage = 12;

    public async Task<RoomsListViewModel> ListAsync(int userId, string name, string? filter, CancellationToken token, int show = RoomsPerPage)
    {
        // Invitations first, on the first page: somebody waits for the answer.
        List<RoomListItem> all = [.. (await rooms.GetForUserAsync(userId, name, token)).Rooms.OrderBy(room => room is PendingRoomDto ? 0 : 1)];
        var groups = new Dictionary<string, List<RoomListItem>>
        {
            ["all"] = [.. all],
            ["need"] = [.. all.Where(room => RoomStatus.For(room).NeedsYou)],
            ["plan"] = [.. all.Where(room => Stage(room) is "setup" or "prefs")],
            ["vote"] = [.. all.Where(room => Stage(room) is "recs" or "vote")],
            ["final"] = [.. all.Where(room => Stage(room) == "final")]
        };
        var chosen = filter is not null && groups.ContainsKey(filter) ? filter : "all";
        var shown = Math.Clamp(show, RoomsPerPage, 600);
        return new RoomsListViewModel
        {
            Filter = chosen,
            Counts = groups.ToDictionary(group => group.Key, group => group.Value.Count),
            ShowNext = groups[chosen].Count > shown ? shown + RoomsPerPage : null,
            HasRooms = all.Count > 0,
            Rooms = groups[chosen].Take(shown).Select(Tile).ToList()
        };
    }

    /// <summary>A joined room (RoomDto), an open invitation (PendingRoomDto), or null when the person is not in it.</summary>
    public async Task<RoomListItem?> FindAsync(string roomId, int userId, string name, CancellationToken token) =>
        (await rooms.GetForUserAsync(userId, name, token)).Rooms.FirstOrDefault(room => room.Id == roomId);

    public async Task<RoomDetailsViewModel> DetailsAsync(RoomDto room, int userId, CancellationToken token)
    {
        var me = room.Members.First(member => member.Id == "me");
        var joined = room.Members.Where(member => member.Joined).ToList();
        var submitted = room.Members.Count(member => member.Prefs);
        var threads = me.Guest ? null : await conversations.ThreadsAsync(int.Parse(room.Id), userId, token);
        var type = design.Type(room.Type);

        return new RoomDetailsViewModel
        {
            Room = room,
            Type = type,
            Photo = Cover(room.Cover, type),
            Status = RoomStatus.For(room),
            Me = me,
            Host = room.Members.FirstOrDefault(member => member.Host) ?? room.Members[0],
            IsManager = me.Host,
            Joined = joined,
            Pending = room.Members.Count - joined.Count,
            Submitted = submitted,
            Percent = (int)Math.Round(submitted * 100m / joined.Count, MidpointRounding.AwayFromZero),
            StageIndex = Math.Max(0, Array.FindIndex(RoomStageInfo.All, stage => stage.Key == room.Stage)),
            GroupFacts = GroupText.For(room),
            Conversations = threads?.Count ?? 0,
            Cancelled = room.Stage == "final" ? await replan.CancelledPlanAsync(int.Parse(room.Id), userId, token) : null,
            YoungestAge = room.Type == "activity" ? await rooms.YoungestAgeAsync(int.Parse(room.Id), token) : null,
            Replaces = await replan.ReplacedAsync(int.Parse(room.Id), userId, token)
        };
    }

    /// <summary>The invitation of someone who was invited by name or email.</summary>
    public InvitationViewModel Invitation(PendingRoomDto room)
    {
        var type = design.Type(room.Type);
        var host = room.Members.FirstOrDefault(member => member.Host);
        return new InvitationViewModel
        {
            RoomId = room.Id,
            RoomName = room.Name,
            IsInvited = true,
            IsEventGuest = room.GuestInvite,
            Area = room.Area,
            Window = room.Window,
            Type = type,
            Photo = design.Photo(type.Ph, 1600),
            Host = host is null ? null : new AvatarViewModel(host.Name, host.C, PageText.ImageUrl(host.Avatar), "lg"),
            Joined = room.Members.Where(member => member.Joined)
                .Select(member => new AvatarViewModel(member.Name, member.C, PageText.ImageUrl(member.Avatar))).ToList()
        };
    }

    /// <summary>A join link only names the room: no dates, area or people.</summary>
    public InvitationViewModel Invitation(JoinLinkDto room)
    {
        var type = design.Type(room.Type);
        return new InvitationViewModel { RoomId = room.Id, RoomName = room.Name, IsEventGuest = room.Type == "other", Type = type, Photo = design.Photo(type.Ph, 1600) };
    }

    public async Task<InviteViewModel> InviteAsync(RoomDto room, int userId, string joinLink, CancellationToken token)
    {
        var isManager = PlanPageService.IsManager(room);
        // Inviting is the manager's job, so only the manager gets contacts.
        var contacts = isManager ? await rooms.GetContactsAsync(int.Parse(room.Id), userId, token) ?? [] : [];
        var joined = room.Members.Count(member => member.Joined);
        var pending = room.Members.Count - joined;
        var isEvent = room.Type == "other";
        // The same limits as RoomService: a top 3 belongs to the group it was found for.
        var open = room.AdminStatus is null && (isEvent ? room.EventPlan is { Cancelled: false } && room.Stage == "final" : room.Stage is "setup" or "prefs");
        var canRemove = isManager && room.AdminStatus is null && (isEvent ? room.Stage == "final" : room.Stage is "setup" or "prefs");

        return new InviteViewModel
        {
            RoomId = room.Id,
            RoomName = room.Name,
            IsManager = isManager,
            IsEvent = isEvent,
            CanInvite = isManager && open,
            JoinLink = joinLink,
            Joined = joined,
            Pending = pending,
            CanContinueWithout = isManager && pending > 0 && room.Type != "other" &&
                (room.Stage is "setup" or "prefs" or "recs"),
            Contacts = contacts.Where(contact => contact.Id != "me").Select(contact =>
            {
                var member = room.Members.FirstOrDefault(member => member.Id == contact.Id);
                var state = member is null ? "Invite" : member.Joined ? "In room" : "Sent";
                return new ContactViewModel(int.Parse(contact.Id[1..]), contact.Name, PageText.Initials(contact.Name), Color(contact.C), state);
            }).ToList(),
            Members = room.Members.Select(member =>
            {
                var contact = contacts.FirstOrDefault(contact => contact.Id == member.Id);
                var name = contact?.Name ?? member.Name;
                return new InvitedMemberViewModel(name, PageText.Initials(name), Color(contact?.C ?? member.C), member.Host,
                    member.Id == "me", member.Joined, isManager && !member.Joined ? member.MembershipId : null,
                    canRemove && member.Joined ? member.MembershipId : null);
            }).ToList()
        };
    }

    private RoomTileViewModel Tile(RoomListItem item)
    {
        var room = item as RoomDto;
        var invitation = item as PendingRoomDto;
        var type = design.Type(item.Type);
        var members = room is not null
            ? room.Members.Where(member => member.Joined).Select(member => PlanPageService.Avatar(member))
            : invitation!.Members.Where(member => member.Joined)
                .Select(member => new AvatarViewModel(member.Name, member.C, PageText.ImageUrl(member.Avatar)));

        return new RoomTileViewModel
        {
            Id = item.Id,
            Name = item.Name,
            Area = room?.Area ?? invitation?.Area ?? "",
            Window = (room?.Window ?? invitation!.Window).Split(',')[0],
            Type = type,
            Photo = Cover(room?.Cover, type),
            Status = RoomStatus.For(item),
            Progress = room is null ? null : RoomStageInfo.All.First(stage => stage.Key == room.Stage).Progress,
            Members = members.ToList()
        };
    }

    /// <summary>The colour the host picked, with the drawing of this kind of plan. No photo of a place nobody chose.</summary>
    private PhotoViewModel Cover(string? color, GatherTypeInfo type)
    {
        var look = design.Look(type.Ph);
        var from = color is { Length: 7 } && color[0] == '#' && color[1..].All(char.IsAsciiHexDigit) ? color : type.Color;
        return new PhotoViewModel("", look.Scene, from, $"color-mix(in srgb, {from} 62%, #0d1433)");
    }

    // An invitation counts as a room that is being set up.
    private static string Stage(RoomListItem room) => room is RoomDto joined ? joined.Stage : "setup";

    private static string Color(int number) => InviteColors[number % InviteColors.Length];
}
