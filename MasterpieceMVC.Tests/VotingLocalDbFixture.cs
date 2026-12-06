using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MasterpieceMVC.Tests;

[CollectionDefinition(Name)]
public class VotingLocalDbCollection : ICollectionFixture<VotingLocalDbFixture>
{
    public const string Name = "SQL Server LocalDB voting";
}

public class VotingLocalDbFixture : IAsyncLifetime
{
    // Intentionally independent of appsettings and environment overrides.
    private const string ConnectionString =
        @"Server=(localdb)\MSSQLLocalDB;Database=Gather_Tests;Integrated Security=True;TrustServerCertificate=True";

    public GatherDbContext CreateContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<GatherDbContext>()
            .UseSqlServer(ConnectionString)
            .AddInterceptors(interceptors)
            .Options);

    public async Task InitializeAsync()
    {
        await using var db = CreateContext();
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    internal static async Task<VotingRoom> SeedRoomAsync(GatherDbContext db, int optionCount = 2)
    {
        var date = new DateOnly(2026, 12, 18);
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
        var place = new Place { Name = "Test venue", Category = "Restaurant" };
        var room = new Room
        {
            CreatedByUser = users[0],
            JoinCode = key[..16],
            Name = "Voting test",
            GatherType = "restaurant",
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
            JoinedAt = DateTime.UtcNow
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
