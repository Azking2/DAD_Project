using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ListLink.Desktop.Data;

public sealed class TerminalDbContextFactory : IDesignTimeDbContextFactory<TerminalDbContext>
{
    public TerminalDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<TerminalDbContext>()
            .UseSqlite($"Data Source={DatabasePath.GetPath()}")
            .Options;
        return new TerminalDbContext(options);
    }
}
