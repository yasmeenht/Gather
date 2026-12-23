using System.Collections.Concurrent;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Email;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

public class MeetingAndDigestTests
{
    [Theory]
    [InlineData("https://meet.jit.si/", true)]
    [InlineData("https://meet.jit.si./", true)]
    [InlineData("http://calls.example.test/", true)]
    [InlineData("https://calls.example.test/path", true)]
    [InlineData("https://gather.example.test/", true)]
    [InlineData("https://calls.example.test/", false)]
    public void UnapprovedJitsiHostsCannotProduceUrls(string origin, bool verified)
    {
        var calls = new JitsiMeetings(Config(origin, verified));
        Assert.False(calls.Ready);
        Assert.Null(calls.GetJoinUrl(JitsiMeetings.CreateKey()));
    }

    [Fact]
    public async Task ManagedCallCanOnlyBeScheduledByManagerAndNeverAppearsInTheRoomProjection()
    {
        using var scenario = new PlanningScenario(pending: true);
        scenario.Db.SiteSettings.Add(new SiteSetting { SettingsId = 1 });
        await scenario.Db.SaveChangesAsync();
        var calls = new JitsiMeetings(Config());
        var query = Query(scenario.Db, calls);
        var service = Meetings(scenario.Db, query, calls);
        var time = AmmanNow();
        var request = new JitsiMeetingRequest(time.AddHours(1));
        Assert.Equal(RoomOutcome.Forbidden, (await service.ScheduleJitsiAsync(scenario.Room.Id, Member, request)).Outcome);
        Assert.Equal(RoomOutcome.NotFound, (await service.JoinJitsiAsync(scenario.Room.Id, Third, default)).Status.Outcome);
        Assert.Equal(RoomResult.Ok, await service.ScheduleJitsiAsync(scenario.Room.Id, Manager, request));
        Assert.Equal(RoomOutcome.Invalid, (await service.JoinJitsiAsync(scenario.Room.Id, Member, default)).Status.Outcome);
        var first = (await scenario.Db.Rooms.AsNoTracking().SingleAsync()).MeetingLink;
        Assert.Equal(RoomResult.Ok, await service.ScheduleJitsiAsync(scenario.Room.Id, Manager, request with { At = time.AddMinutes(5) }));
        var payload = await query.GetForUserAsync(Member, "Joined");
        var meet = Assert.IsType<RoomDto>(Assert.Single(payload.Rooms)).Meet;
        Assert.True(meet.Managed);
        Assert.True(meet.CanScheduleJitsi);
        Assert.Null(meet.Link);
        var join = await service.JoinJitsiAsync(scenario.Room.Id, Member, default);
        Assert.Equal("calls.example.test", join.Url!.Host);
        Assert.StartsWith("/gather-", join.Url.AbsolutePath);
        Assert.NotEqual(calls.GetJoinUrl(first), join.Url);
        Assert.Equal(RoomOutcome.NotFound, (await service.JoinJitsiAsync(scenario.Room.Id, Third, default)).Status.Outcome);

        await scenario.Db.SiteSettings.ExecuteUpdateAsync(set => set.SetProperty(row => row.MeetingsOn, false));
        Assert.Null((await service.JoinJitsiAsync(scenario.Room.Id, Member, default)).Url);
        Assert.Equal(RoomResult.Ok, await service.ClearMeetingAsync(scenario.Room.Id, Manager));
        Assert.Equal(RoomOutcome.NotFound, (await service.JoinJitsiAsync(scenario.Room.Id, Member, default)).Status.Outcome);
    }

    [Fact]
    public void ScheduleUsesAmmanLocalTimeAndCanCatchUpAcrossSunday()
    {
        Assert.Null(WeeklyDigest.DueWeek(new DateTimeOffset(2030, 5, 5, 5, 59, 0, TimeSpan.Zero), DayOfWeek.Sunday, new TimeOnly(9, 0)));
        Assert.Equal(new DateOnly(2030, 5, 5), WeeklyDigest.DueWeek(Sunday(), DayOfWeek.Sunday, new TimeOnly(9, 0)));
        Assert.Equal(new DateOnly(2030, 4, 28), WeeklyDigest.DueWeek(Sunday().AddHours(-8), DayOfWeek.Saturday, new TimeOnly(9, 0)));
    }

    [Fact]
    public async Task WeeklyEmailHonorsBothOptInsAndContainsOnlyTheReadersActions()
    {
        using var scenario = new PlanningScenario(pending: true);
        scenario.Db.SiteSettings.Add(new SiteSetting { SettingsId = 1, WeeklyDigest = true });
        await scenario.Db.Users.Where(u => u.Id != Member)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.WeeklyDigestOptIn, true));
        await scenario.Db.Users.Where(u => u.Id == Manager)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.EmailMyTurn, false));
        await scenario.Db.Rooms.ExecuteUpdateAsync(s => s.SetProperty(r => r.Name, "<Group & friends>"));
        await scenario.Db.SaveChangesAsync();
        var scheduler = new WeeklyDigest(scenario.Db, scenario.Rooms, scenario.Mail, Links, Config(), NullLogger<WeeklyDigest>.Instance);

        await scheduler.DeliverDueAsync(Sunday().AddHours(-1), default);
        Assert.Empty(scenario.Mail.Sent);
        await scheduler.DeliverDueAsync(Sunday(), default);
        await scheduler.DeliverDueAsync(Sunday(), default);

        var mail = Assert.Single(scenario.Mail.Sent);
        Assert.Equal("member3@example.test", mail.To);
        Assert.Contains("Invitation awaiting your response", mail.Body);
        Assert.Contains("&lt;Group &amp; friends&gt;", mail.Body);
        Assert.DoesNotContain("Submit your preferences", mail.Body);
        Assert.Contains("https://gather.example.test/", mail.Body);
    }

    internal static DateTimeOffset Sunday() => new(2030, 5, 5, 6, 0, 0, TimeSpan.Zero);
    internal static DateTime AmmanNow() => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman"));
    internal static IConfiguration Config(string origin = "https://calls.example.test", bool verified = true) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jitsi:Origin"] = origin, ["Jitsi:AccessPolicyVerified"] = verified.ToString(), ["Digest:Run"] = "true",
            ["App:PublicOrigin"] = "https://gather.example.test"
        }).Build();
    internal static RoomQueryService Query(GatherDbContext db, JitsiMeetings? jitsi = null) =>
        new(db, new TestEnvironment(), new VotingService(db), jitsi);
    internal static RoomService Meetings(GatherDbContext db, RoomQueryService query, JitsiMeetings calls) =>
        new(db, query, new CapturedMail(), NullLogger<RoomService>.Instance, jitsi: calls);
}

[Collection(VotingLocalDbCollection.Name)]
public class MeetingAndDigestLocalDbTests(VotingLocalDbFixture fixture)
{
    [Fact]
    public async Task ConcurrentSchedulersSendTheJoinedVoterOneEmailAndJitsiFitsTheRoomConstraint()
    {
        await using var db = fixture.CreateContext();
        var room = await VotingLocalDbFixture.SeedRoomAsync(db);
        var user = room.Users[0];
        user.EmailConfirmed = true;
        user.EmailMyTurn = true;
        user.WeeklyDigestOptIn = true;
        await db.SaveChangesAsync();
        await db.SiteSettings.ExecuteUpdateAsync(s => s.SetProperty(row => row.WeeklyDigest, true)
            .SetProperty(row => row.MeetingsOn, true));
        var config = MeetingAndDigestTests.Config();
        var calls = new JitsiMeetings(config);
        var service = MeetingAndDigestTests.Meetings(db, MeetingAndDigestTests.Query(db, calls), calls);
        try
        {
            Assert.Equal(RoomResult.Ok, await service.ScheduleJitsiAsync(room.Room.Id, user.Id,
                new JitsiMeetingRequest(MeetingAndDigestTests.AmmanNow().AddMinutes(5))));
            Assert.NotNull((await service.JoinJitsiAsync(room.Room.Id, room.Users[1].Id, default)).Url);
            var mail = new ConcurrentMailSink();
            async Task RunAsync()
            {
                await using var context = fixture.CreateContext();
                var worker = new WeeklyDigest(context, MeetingAndDigestTests.Query(context), mail, Links, config,
                    NullLogger<WeeklyDigest>.Instance);
                await worker.DeliverDueAsync(MeetingAndDigestTests.Sunday(), default);
            }
            await Task.WhenAll(RunAsync(), RunAsync());
            var body = Assert.Single(mail.Bodies);
            Assert.Contains("Vote on the options", body);
            Assert.DoesNotContain("Option 1", body);
        }
        finally
        {
            await db.SiteSettings.ExecuteUpdateAsync(s => s.SetProperty(row => row.WeeklyDigest, false));
            await fixture.DeleteRoomAsync(room);
        }
    }

    private sealed class ConcurrentMailSink : IEmailSender
    {
        public ConcurrentQueue<string> Bodies { get; } = new();
        public Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default)
        {
            Bodies.Enqueue(htmlBody);
            return Task.CompletedTask;
        }
    }
}
