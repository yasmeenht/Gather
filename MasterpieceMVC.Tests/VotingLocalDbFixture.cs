using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace MasterpieceMVC.Tests;

[CollectionDefinition(Name)]
public class VotingLocalDbCollection : ICollectionFixture<VotingLocalDbFixture>
{
    public const string Name = "SQL Server LocalDB voting";
}

public class VotingLocalDbFixture : IAsyncLifetime
{
    // Intentionally independent of appsettings and environment overrides.
    private readonly string connectionString = TestConnection();
    private static string TestConnection()
    {
        var instance = Environment.GetEnvironmentVariable("GATHER_TEST_LOCALDB_INSTANCE") ?? "MSSQLLocalDB";
        if (instance.Length is 0 or > 64 || !instance.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'))
            throw new InvalidOperationException("Expected a LocalDB instance name.");
        return $@"Server=(localdb)\{instance};Database=Gather_Tests_{Guid.NewGuid():N};Integrated Security=True;TrustServerCertificate=True";
    }
    private bool created;

    public GatherDbContext CreateContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<GatherDbContext>()
            .UseSqlServer(connectionString)
            .AddInterceptors(interceptors)
            .Options);

    public async Task InitializeAsync()
    {
        await using var db = CreateContext();
        // CREATE fails on any collision. Only dispose a database this fixture actually created.
        var creator = db.GetService<Microsoft.EntityFrameworkCore.Storage.IRelationalDatabaseCreator>();
        await creator.CreateAsync();
        created = true;
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (!created) return;
        await using var db = CreateContext();
        await db.Database.EnsureDeletedAsync();
    }

    internal static async Task<VotingRoom> SeedRoomAsync(GatherDbContext db, int optionCount = 2)
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));
        var key = Guid.NewGuid().ToString("N");
        var users = Enumerable.Range(1, 3).Select(index =>
        {
            var email = $"voter{index}-{key}@example.test";
            return new ApplicationUser
            {
                Email = email,
                UserName = email,
                NormalizedEmail = email.ToUpperInvariant(),
                NormalizedUserName = email.ToUpperInvariant(),
                FullName = $"Voter {index}"
            };
        }).ToArray();
        var place = new Place { Name = "Test venue", Category = "Park", Kind = "destination", Status = "live", PriceFrom = 10 };
        var room = new Room
        {
            CreatedByUser = users[0],
            JoinCode = key[..16],
            Name = "Voting test",
            GatherType = "tourism",
            Stage = "vote",
            StartDate = date,
            EndDate = date
        };
        var members = users.Select((user, index) => new RoomMember
        {
            Room = room,
            User = user,
            Role = index == 0 ? "manager" : "member",
            Status = "joined",
            JoinedAt = DateTime.UtcNow,
            Preference = new Preference { Budget = 25, SubmittedAt = DateTime.UtcNow,
                PreferenceSlots = [new PreferenceSlot { AvailableOn = date, FromHour = 10, ToHour = 20 }] }
        }).ToArray();
        var recommendations = Enumerable.Range(1, 2).Select(rank => new Recommendation
        {
            Room = room,
            Place = place,
            Rank = (byte)rank,
            Title = $"Option {rank}",
            MatchScore = 80
        }).ToArray();
        var round = new VoteRound { Room = room, RoundNo = 1 };
        foreach (var recommendation in recommendations.Take(optionCount))
            round.VoteRoundOptions.Add(new VoteRoundOption { Room = room, Recommendation = recommendation });

        db.RoomMembers.AddRange(members);
        db.Recommendations.AddRange(recommendations);
        db.VoteRounds.Add(round);
        await db.SaveChangesAsync();

        return new VotingRoom(room, round, place, members, recommendations, users);
    }

    // CastAsync owns and commits its transaction. Its tests use committed seed data and remove only their own rows.
    internal async Task DeleteRoomAsync(VotingRoom seed)
    {
        await using var db = CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var roomId = seed.Room.Id;
        var userIds = seed.Users.Select(user => user.Id).ToArray();
        await db.Votes.Where(row => row.RoomId == roomId).ExecuteDeleteAsync();
        await db.VoteRoundOptions.Where(row => row.RoomId == roomId).ExecuteDeleteAsync();
        await db.VoteRounds.Where(row => row.RoomId == roomId).ExecuteDeleteAsync();
        await db.Recommendations.Where(row => row.RoomId == roomId).ExecuteDeleteAsync();
        await db.PreferenceSlots.Where(row => row.Preference.Member.RoomId == roomId).ExecuteDeleteAsync();
        await db.Preferences.Where(row => row.Member.RoomId == roomId).ExecuteDeleteAsync();
        await db.RoomMembers.Where(row => row.RoomId == roomId).ExecuteDeleteAsync();
        await db.Rooms.Where(row => row.Id == roomId).ExecuteDeleteAsync();
        await db.Places.Where(row => row.Id == seed.Place.Id).ExecuteDeleteAsync();
        await db.Users.Where(row => userIds.Contains(row.Id)).ExecuteDeleteAsync();
        await transaction.CommitAsync();
    }

    internal sealed record VotingRoom(Room Room, VoteRound Round, Place Place,
        RoomMember[] Members, Recommendation[] Recommendations, ApplicationUser[] Users)
    {
        internal Vote Ballot(int member, int option) => new()
        {
            RoomId = Room.Id,
            VoteRoundId = Round.Id,
            MemberId = Members[member].Id,
            RecommendationId = Recommendations[option].Id
        };
    }
}
