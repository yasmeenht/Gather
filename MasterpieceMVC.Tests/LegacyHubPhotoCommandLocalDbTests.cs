using MasterpieceMVC.Services.Partners;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Tests;

[Collection(VotingLocalDbCollection.Name)]
public class LegacyHubPhotoCommandLocalDbTests(VotingLocalDbFixture fixture)
{
    [WindowsLocalDbFact]
    public async Task CommandUsesExplicitDisposableDatabaseAndNeverCopiesAnUnownedFile()
    {
        await using var db = fixture.CreateContext();
        var staging = Directory.CreateTempSubdirectory("gather-hub-photo-command-");
        try
        {
            var source = staging.CreateSubdirectory("legacy-hub");
            var target = staging.CreateSubdirectory("protected-hub");
            var path = Path.Combine(source.FullName, Guid.NewGuid().ToString("N") + ".png");
            await File.WriteAllBytesAsync(path, [0x89, 0x50, 0x4e, 0x47]);
            using var output = new StringWriter();
            using var errors = new StringWriter();
            string[] args = [LegacyHubPhotoCommand.Flag, staging.FullName, "--copy"];

            Assert.Equal(1, await LegacyHubPhotoCommand.RunAsync(args, output, errors,
                @"Server=(localdb)\MSSQLLocalDB;Database=Gather;Integrated Security=True"));
            Assert.Empty(output.ToString());
            Assert.Equal(0, await LegacyHubPhotoCommand.RunAsync(args, output, errors, db.Database.GetConnectionString()));
            Assert.Contains("unverifiedOwner", output.ToString());
            Assert.Empty(target.GetFiles());
            Assert.True(File.Exists(path));
        }
        finally
        {
            staging.Delete(recursive: true);
        }
    }
}
