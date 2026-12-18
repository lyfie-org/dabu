using Dabu.Core.Users;

namespace Dabu.Tests;

public sealed class ArchitectureTests
{
    [Theory]
    [InlineData(typeof(Program))]
    [InlineData(typeof(IUserStore))]
    public void OnlyTheDataProjectTalksToSqlite(Type typeInAssembly)
    {
        var references = typeInAssembly.Assembly.GetReferencedAssemblies().Select(reference => reference.Name);

        Assert.DoesNotContain("Microsoft.Data.Sqlite", references);
        Assert.DoesNotContain("Dapper", references);
    }
}
