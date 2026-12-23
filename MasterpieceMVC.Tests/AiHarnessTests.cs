using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Matching;

namespace MasterpieceMVC.Tests;

public class AiHarnessTests
{
    [Theory]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("""{"maxima":null}""")]
    [InlineData("""{"maxima":{"dates":20}}""")]
    [InlineData("""{"maxima":{"dates":20,"hours":20,"budget":15,"city":15,"interests":15,"setting":10,"setting":10}}""")]
    [InlineData("""{"maxima":{"dates":20,"hours":20,"budget":15,"city":15,"interests":15,"setting":10},"picks":[{}]}""")]
    [InlineData("""{"maxima":{"dates":20,"hours":20,"budget":15,"city":15,"interests":15,"setting":10.5}}""")]
    [InlineData("""{"maxima":{"dates":20,"hours":20,"budget":15,"city":15,"interests":15,"given":10}}""")]
    [InlineData("""{"maxima":{"dates":26,"hours":14,"budget":15,"city":15,"interests":15,"setting":10}}""")]
    [InlineData("""{"maxima":{"dates":20,"hours":20,"budget":15,"city":15,"interests":15,"setting":11}}""")]
    public void InvalidProviderOutputsDoNotSupplyWeights(string reply) =>
        Assert.Null(AiResponseValidator.ReadMaxima(reply, RoomMaxima.Defaults));

    [Fact]
    public void ValidAdjustmentPreservesThePointBudget()
    {
        var result = AiResponseValidator.ReadMaxima(
            """{"maxima":{"dates":20,"hours":20,"budget":15,"city":15,"interests":10,"setting":15}}""",
            RoomMaxima.Defaults);
        Assert.NotNull(result);
        Assert.Equal(95, result.Values.Sum());
        Assert.Equal(15, result["setting"]);
    }
}
