using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Rooms;

namespace MasterpieceMVC.Tests;

public class FinalPlanServiceTests
{
    private static readonly DateOnly Friday = new(2026, 12, 18);
    private static readonly TimeOnly Start = new(18, 0);
    private static ActivitySession Session() => new() { SessionDate = Friday, StartTime = Start };

    [Fact]
    public void MismatchedDate_ReturnsSessionDetailsInsteadOfOverwritingTheDate()
    {
        var request = new LockPlanRequest(1, Friday.AddDays(1), Start);
        var result = FinalPlanService.ResolveSchedule(request, Session(), [[new FreeSlot(Friday, 17, 21)]]);

        Assert.Contains("Fri 18 Dec at 18:00", result.Error);
        Assert.Null(result.Date);
        Assert.Null(result.Time);
    }

    [Fact]
    public void MemberChangedAvailability_RejectsTheWinningSession()
    {
        var request = new LockPlanRequest(1, Friday, Start);
        var result = FinalPlanService.ResolveSchedule(request, Session(),
            [[new FreeSlot(Friday, 17, 21)], [new FreeSlot(Friday.AddDays(1), 17, 21)]]);

        Assert.Contains("Not everyone is free", result.Error);
        Assert.Null(result.Date);
    }

    [Fact]
    public void MissingAvailability_CannotBeTreatedAsFree()
    {
        var request = new LockPlanRequest(1, Friday, Start);
        Assert.NotNull(FinalPlanService.ResolveSchedule(request, Session(), []).Error);
        Assert.NotNull(FinalPlanService.ResolveSchedule(request, Session(), [[new FreeSlot(Friday, 17, 21)], []]).Error);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SharedDay_UsesFixedSessionSchedule(bool specifyDate)
    {
        var request = new LockPlanRequest(1, specifyDate ? Friday : null, new TimeOnly(19, 0));
        var result = FinalPlanService.ResolveSchedule(request, Session(),
            [[new FreeSlot(Friday, 17, 21)], [new FreeSlot(Friday, 18, 22)]]);

        Assert.Null(result.Error);
        Assert.Equal(Friday, result.Date);
        Assert.Equal(Start, result.Time);
    }

    [Fact]
    public void FlexiblePlace_PreservesManagerDateAndTime()
    {
        var request = new LockPlanRequest(1, Friday.AddDays(1), new TimeOnly(12, 30));
        var result = FinalPlanService.ResolveSchedule(request, null, []);

        Assert.Null(result.Error);
        Assert.Equal(request.Date, result.Date);
        Assert.Equal(request.Time, result.Time);
    }
}
