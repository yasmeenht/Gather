using System.ComponentModel.DataAnnotations;
using MasterpieceMVC.Models.ViewModels.Rooms;

namespace MasterpieceMVC.Tests;

/// <summary>Exercise 6: one valid model, then one test per rule in PreferencesViewModel.</summary>
public class PreferencesViewModelTests
{
    private static readonly DateOnly RoomStart = new(2026, 12, 20);
    private static readonly DateOnly RoomEnd = new(2026, 12, 22);

    // A submitted answer that breaks no rule; each test changes one thing.
    private static PreferencesViewModel ValidModel() => new()
    {
        Budget = 20,
        Submit = true,
        Slots =
        [
            new SlotInput { Date = new DateOnly(2026, 12, 20), FromHour = 18, ToHour = 22 },
            new SlotInput { Date = new DateOnly(2026, 12, 21), FromHour = 9, ToHour = 24 }
        ]
    };

    private static List<ValidationResult> Errors(PreferencesViewModel model) =>
        model.Validate(new ValidationContext(model)).ToList();

    [Fact]
    public void ValidModel_HasNoErrors()
    {
        var model = ValidModel();

        Assert.Empty(Errors(model));
        Assert.Empty(model.ValidateRoomDates(RoomStart, RoomEnd));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Budget_ZeroOrLess_IsAnError(decimal budget)
    {
        var model = ValidModel();
        model.Budget = budget;

        var error = Assert.Single(Errors(model));
        Assert.Contains(nameof(PreferencesViewModel.Budget), error.MemberNames);
    }

    [Fact]
    public void Submit_WithoutSlots_IsAnError()
    {
        var model = ValidModel();
        model.Slots.Clear();

        var error = Assert.Single(Errors(model));
        Assert.Contains(nameof(PreferencesViewModel.Slots), error.MemberNames);
    }

    [Fact]
    public void Draft_WithoutSlots_IsAllowed()
    {
        var model = ValidModel();
        model.Submit = false;
        model.Slots.Clear();

        Assert.Empty(Errors(model));
    }

    [Fact]
    public void Slot_StartingBefore9_IsAnError()
    {
        var model = ValidModel();
        model.Slots[0].FromHour = 8;

        Assert.Single(Errors(model));
    }

    [Fact]
    public void Slot_EndingAfter24_IsAnError()
    {
        var model = ValidModel();
        model.Slots[0].ToHour = 25;

        Assert.Single(Errors(model));
    }

    [Theory]
    [InlineData(20, 20)]
    [InlineData(21, 19)]
    public void Slot_NotEndingAfterItStarts_IsAnError(byte from, byte to)
    {
        var model = ValidModel();
        model.Slots[0].FromHour = from;
        model.Slots[0].ToHour = to;

        Assert.Single(Errors(model));
    }

    [Fact]
    public void SameDayTwice_IsAnError()
    {
        var model = ValidModel();
        model.Slots[1].Date = model.Slots[0].Date;

        var error = Assert.Single(Errors(model));
        Assert.Contains("twice", error.ErrorMessage);
    }

    [Theory]
    [InlineData(19)]
    [InlineData(23)]
    public void Slot_OutsideRoomDates_IsAnError(int day)
    {
        var model = ValidModel();
        model.Slots[0].Date = new DateOnly(2026, 12, day);

        Assert.Single(model.ValidateRoomDates(RoomStart, RoomEnd));
    }

    [Fact]
    public void Slot_OnRoomStartAndEnd_IsAllowed()
    {
        var model = ValidModel();
        model.Slots[0].Date = RoomStart;
        model.Slots[1].Date = RoomEnd;

        Assert.Empty(model.ValidateRoomDates(RoomStart, RoomEnd));
    }
}
