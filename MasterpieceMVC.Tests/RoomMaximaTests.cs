using MasterpieceMVC.Services.Matching;

namespace MasterpieceMVC.Tests;

public class RoomMaximaTests
{
    [Fact]
    public void NoWishesUseTheDefaults()
    {
        AssertMaxima(RoomMaxima.Calculate([]), [20, 20, 15, 15, 15, 10]);
    }

    [Fact]
    public void EveryoneAskingForOutdoorsRaisesSetting()
    {
        var indoorsOrOutdoors = Labels(("setting", "high"));
        AssertMaxima(RoomMaxima.Calculate([indoorsOrOutdoors, indoorsOrOutdoors, indoorsOrOutdoors]),
            [14, 14, 11, 11, 11, 34]);
    }

    [Fact]
    public void OneMembersThreeHighLabelsShareTenPoints()
    {
        AssertMaxima(RoomMaxima.Calculate([Labels(("budget", "high"), ("setting", "high"), ("interests", "high"))]),
            [17, 18, 17, 14, 17, 12]);
    }

    [Fact]
    public void OppositeWishesBothRaiseSetting()
    {
        var outdoors = Labels(("setting", "high"));
        var indoors = Labels(("setting", "high"));
        AssertMaxima(RoomMaxima.Calculate([outdoors, indoors]), [17, 17, 12, 12, 12, 25]);
    }

    [Fact]
    public void DontCareReducesThePartsWeight()
    {
        AssertMaxima(RoomMaxima.Calculate([Labels(("interests", "dont_care"))]), [20, 21, 16, 16, 11, 11]);
    }

    [Fact]
    public void MultipleDontCareLabelsShareTenPoints()
    {
        AssertMaxima(RoomMaxima.Calculate([Labels(("interests", "dont_care"), ("budget", "dont_care"), ("city", "dont_care"))]),
            [23, 22, 13, 13, 13, 11]);
    }

    [Fact]
    public void MediumLabelsCountWhileUnknownPartsAndLabelsAreIgnored()
    {
        AssertMaxima(RoomMaxima.Calculate([Labels(("setting", "medium"), ("weather", "high"), ("city", "urgent"))]),
            [20, 19, 14, 14, 14, 14]);
    }

    [Fact]
    public void AGroupThatClampsAllPartsStillHasNinetyFivePoints()
    {
        var member = RoomMaxima.Defaults.Keys.ToDictionary(part => part, _ => "high");
        AssertMaxima(RoomMaxima.Calculate(Enumerable.Repeat(member, 30)), [15, 16, 16, 16, 16, 16]);
    }

    private static IReadOnlyDictionary<string, string> Labels(params (string Part, string Value)[] labels) =>
        labels.ToDictionary(label => label.Part, label => label.Value);

    private static void AssertMaxima(IReadOnlyDictionary<string, int> actual, int[] expected)
    {
        Assert.Equal(6, actual.Count);
        Assert.All(actual.Values, value => Assert.InRange(value, 5, 35));
        Assert.Equal(95, actual.Values.Sum());
        Assert.Equal(expected, RoomMaxima.Defaults.Keys.Select(part => actual[part]));
    }
}
