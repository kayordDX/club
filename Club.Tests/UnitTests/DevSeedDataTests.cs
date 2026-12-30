using System.Text.Json;
using Club.Data;

namespace UnitTests;

public class DevSeedDataTests
{
    [Fact]
    public void RealmUsers_MatchDevelopmentSeedUsers()
    {
        var repoRoot = FindRepoRoot();
        var realmPath = Path.Combine(repoRoot, "Club.AppHost", "keycloak", "realms", "kayord.json");
        using var document = JsonDocument.Parse(File.ReadAllText(realmPath));
        var realmUsers = document.RootElement.GetProperty("users").EnumerateArray().ToList();

        foreach (var seedUser in DevSeedData.Users)
        {
            var realmUser = Assert.Single(realmUsers, user => user.GetProperty("id").GetString() == seedUser.Id.ToString());
            Assert.Equal(seedUser.UserName, realmUser.GetProperty("username").GetString());
            Assert.Equal(seedUser.Email, realmUser.GetProperty("email").GetString());
            Assert.True(realmUser.GetProperty("emailVerified").GetBoolean());
            Assert.True(realmUser.GetProperty("enabled").GetBoolean());
            Assert.Empty(realmUser.GetProperty("requiredActions").EnumerateArray());

            var credential = Assert.Single(realmUser.GetProperty("credentials").EnumerateArray());
            Assert.Equal("password", credential.GetProperty("type").GetString());
            Assert.Equal(DevSeedData.Password, credential.GetProperty("value").GetString());
            Assert.False(credential.GetProperty("temporary").GetBoolean());
        }
    }

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "Club.AppHost")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException($"Could not locate the repository root from {AppContext.BaseDirectory}.");
    }
}
