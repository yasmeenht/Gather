using System.Text.Json;
using MasterpieceMVC.Controllers.Api;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Tests;

public class InvitationPrivacyTests
{
    private const int Viewer = 3;
    private const string Email = "viewer@example.test";

    private static RoomMember Member(int id, string name, string status = "joined") => new()
    {
        Id = id, UserId = id, Status = status, Role = id == 1 ? "manager" : "member",
        User = new ApplicationUser
        {
            Id = id, FullName = name, AvatarUrl = $"/media/avatars/{id}?v=11",
            Email = id == Viewer ? Email : $"private{id}@example.test",
            PhoneNumber = "private-phone", Bio = "private-bio", EmailConfirmed = true
        }
    };

    private static Room Example() => new()
    {
        Id = 8, Name = "Dinner", GatherType = "restaurant", Area = "Amman", Stage = "prefs",
        StartDate = new(2027, 1, 5), EndDate = new(2027, 1, 6),
        MeetingLink = "private-link", Note = "private-note", JoinCode = "private-code",
        RoomMembers = [Member(1, "Maya"), Member(2, "Sam"), Member(Viewer, "Dana", "invited"),
            Member(4, "Hidden", "invited"), new RoomMember { Email = "hidden@example.test", Status = "invited" }]
    };

    private static IQueryable<Room> Source(Room room) => new[] { room }.AsQueryable();
    private static RoomMember Mine(Room room) => room.RoomMembers.Single(m => m.UserId == Viewer);
    private static PendingRoomDto[] Pending(Room room) =>
        RoomQueryService.PendingInvitations(Source(room), Viewer, "Dana").ToArray();
    private static JoinLinkDto[] Links(Room room, int user = Viewer, string? email = Email) =>
        RoomQueryService.LinkPreviews(Source(room), user, email).ToArray();

    [Fact]
    public void PendingInvitationShowsOnlyJoinedProfilesAndViewerMarker()
    {
        var room = Example();
        var invite = Assert.Single(Pending(room));
        Assert.Equal("Dinner", invite.Name);
        Assert.Equal("restaurant", invite.Type);
        Assert.Equal("Amman", invite.Area);
        Assert.Equal(room.StartDate, invite.StartDate);
        Assert.Equal(room.EndDate, invite.EndDate);
        Assert.Equal("invited", invite.MyStatus);
        Assert.Equal(2, invite.MemberCount);
        Assert.Equal(["Maya", "Sam", "Dana"], invite.Members.Select(m => m.Name));
        Assert.True(invite.Members[0].Host);
        Assert.Equal("/media/avatars/1?v=11", invite.Members[0].Avatar);
        Assert.Equal("/media/avatars/2?v=11", invite.Members[1].Avatar);
        Assert.Equal("me", invite.Members[2].Id);
        Assert.False(invite.Members[2].Joined);
    }

    [Fact]
    public void PendingJsonAndSharedPeopleDoNotLeakNestedPrivateFields()
    {
        var invite = Assert.Single(Pending(Example()));
        var people = new Dictionary<string, PersonDto>
        {
            ["me"] = new("me", "Dana", 3), ["u1"] = new("u1", "Maya", 1),
            ["e9"] = new("e9", "Hidden", 1), ["p0"] = new("p0", "private-profile", 0)
        };
        var empty = JsonSerializer.SerializeToElement(new { });
        var payload = new RoomsPayloadDto(RoomQueryService.JoinedPeople([invite], people),
            empty, empty, [invite], empty, "me");
        var json = JsonSerializer.SerializeToElement(payload, JsonSerializerOptions.Web);
        Assert.Equal("me", Assert.Single(json.GetProperty("people").EnumerateObject()).Name);
        var card = json.GetProperty("rooms")[0];
        Assert.Equal("Dinner", card.GetProperty("name").GetString());
        Assert.Empty(card.GetProperty("votes").EnumerateObject());
        Assert.Equal(["area", "endDate", "guestInvite", "id", "memberCount", "members", "myStatus",
            "name", "stage", "startDate", "type", "votes", "window"],
            card.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        foreach (var profile in card.GetProperty("members").EnumerateArray())
            Assert.Equal(["avatar", "c", "host", "id", "joined", "name"],
                profile.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.DoesNotContain("private", json.GetRawText());
        Assert.DoesNotContain("Hidden", json.GetRawText());
        Assert.DoesNotContain("@", json.GetRawText());
    }

    [Theory]
    [InlineData("https://example.test/private")]
    [InlineData("/media/avatars/2?v=11")]
    [InlineData("/media/avatars/1?v=11&extra=private")]
    public void OnlyOwnerScopedAvatarUrlsAreReturned(string avatar)
    {
        var room = Example();
        room.RoomMembers.First().User!.AvatarUrl = avatar;
        Assert.Null(Assert.Single(Pending(room)).Members[0].Avatar);
    }

    [Fact]
    public void AcceptingMovesTheViewerFromInvitationToFullRoomAccess()
    {
        var room = Example();
        Assert.Empty(RoomQueryService.JoinedRooms(Source(room), Viewer));
        Assert.Single(Pending(room));
        Mine(room).Status = "joined";
        Assert.Empty(Pending(room));
        Assert.Equal("private-note", Assert.Single(RoomQueryService.JoinedRooms(Source(room), Viewer)).Note);
    }

    [Fact]
    public void JoinedRoomRetainsItsExistingJsonAndPeopleInMixedLists()
    {
        var date = new DateOnly(2027, 1, 1);
        var full = new RoomDto("42", "Lunch", "restaurant", "Amman", null, "Area", "joined note",
            "blue", "prefs", date, date, "Jan 1", "Fri", "Fri", "",
            [new MemberDto("u5", "Lee", 2, true, true, true, false)], new Dictionary<string, string>(),
            null, new MeetDto(true, Link: "joined-link"), null, null, "version");
        RoomListItem[] rooms = [full, Assert.Single(Pending(Example()))];
        var people = RoomQueryService.JoinedPeople(rooms, new Dictionary<string, PersonDto>
        {
            ["u5"] = new("u5", "Lee", 2), ["u2"] = new("u2", "Sam", 2)
        });
        Assert.Equal("u5", Assert.Single(people).Key);
        var json = JsonSerializer.SerializeToElement(rooms, JsonSerializerOptions.Web);
        Assert.Equal("joined note", json[0].GetProperty("note").GetString());
        Assert.Equal("joined-link", json[0].GetProperty("meet").GetProperty("link").GetString());
        Assert.False(json[1].TryGetProperty("meet", out _));
    }

    [Fact]
    public void UnrelatedCodeHolderGetsNoRosterOrSchedule()
    {
        var room = Example();
        Assert.Empty(RoomQueryService.JoinedRooms(Source(room), 99));
        Assert.Empty(RoomQueryService.PendingInvitations(Source(room), 99, "Visitor"));
        var preview = Assert.Single(Links(room, 99, null));
        var json = JsonSerializer.SerializeToElement(preview, JsonSerializerOptions.Web);
        Assert.Equal(["id", "members", "name", "type"], json.EnumerateObject().Select(p => p.Name).Order());
        Assert.Empty(preview.Members);
    }

    [Fact]
    public void AnonymousRequestsStillRequireSignInBeforeCodeLookup()
    {
        var controller = typeof(RoomsApiController);
        Assert.True(controller.IsDefined(typeof(AuthorizeAttribute), true));
        Assert.False(controller.IsDefined(typeof(AllowAnonymousAttribute), true));
        Assert.False(controller.GetMethod(nameof(RoomsApiController.Invitation))!
            .IsDefined(typeof(AllowAnonymousAttribute), true));
    }

    [Theory]
    [InlineData("declined", "active", "setup")]
    [InlineData("revoked", "active", "prefs")]
    [InlineData("invited", "suspended", "setup")]
    [InlineData("invited", "active", "vote")]
    [InlineData("invited", "active", "final")]
    [InlineData("invited", "active", "done")]
    public void ClosedLinksExposeNoRoomOrRoster(string status, string moderation, string stage)
    {
        var room = Example();
        Mine(room).Status = status;
        room.Moderation = moderation;
        room.Stage = stage;
        Assert.Empty(Pending(room));
        Assert.Empty(Links(room));
        Assert.Empty(RoomQueryService.JoinedRooms(Source(room), Viewer));
    }

    [Fact]
    public void RecommendationsAllowOnlyExistingInvitations()
    {
        var room = Example();
        room.Stage = "recs";
        Assert.Single(Pending(room));
        Assert.Single(Links(room));
        Assert.Empty(Links(room, 99, null));
    }

    [Fact]
    public void FinalEventAllowsGuestInvitationsWithoutPlanDetails()
    {
        var room = Example();
        room.GatherType = "other";
        room.Stage = "final";
        Assert.True(Assert.Single(Pending(room)).GuestInvite);
        Assert.Single(Links(room));
    }

    [Fact]
    public void EmailOnlyInvitationRequiresConfirmedAccountLinkBeforeRosterAccess()
    {
        var room = Example();
        room.Stage = "recs";
        var row = Mine(room);
        row.Email = Email;
        row.UserId = null;
        row.User = null;
        Assert.Empty(Pending(room));
        Assert.Empty(Links(room, Viewer, null));
        Assert.Single(Links(room));
        row.UserId = Viewer;
        row.User = Member(Viewer, "Dana").User;
        row.User!.EmailConfirmed = false;
        Assert.Empty(Pending(room));
        row.User.EmailConfirmed = true;
        Assert.Single(Pending(room));
        row.User.Email = "different@example.test";
        Assert.Empty(Pending(room));
        Assert.Empty(Links(room, Viewer, row.User.Email));
    }

    [Fact]
    public void SqlServerTranslatesThePrivacyQueriesWithoutOpeningAConnection()
    {
        var options = new DbContextOptionsBuilder<GatherDbContext>().UseSqlServer().Options;
        using var db = new GatherDbContext(options);
        var pending = RoomQueryService.PendingInvitations(db.Rooms, Viewer, "Dana").ToQueryString();
        Assert.DoesNotContain("meeting_link", pending);
        Assert.DoesNotContain("password_hash", pending);
        Assert.Contains("avatar_url", pending);
        var link = RoomQueryService.LinkPreviews(db.Rooms, Viewer, Email).ToQueryString();
        Assert.DoesNotContain("full_name", link);
        Assert.DoesNotContain("avatar_url", link);
    }
}
