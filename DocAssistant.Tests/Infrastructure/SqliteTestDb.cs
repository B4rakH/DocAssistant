using DocAssistant.Gateway.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace DocAssistant.Tests.Infrastructure
{
    /// <summary>
    /// In-memory SQLite database for tests. The connection stays open for the
    /// lifetime of this object, so every context created from it sees the same data.
    /// </summary>
    public sealed class SqliteTestDb : IDisposable
    {
        private readonly SqliteConnection _connection;

        public SqliteTestDb()
        {
            _connection = new SqliteConnection("DataSource=:memory:;Foreign Keys=True");
            _connection.Open();

            using var context = CreateContext();
            context.Database.EnsureCreated();
        }

        public AppDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(_connection)
                .Options;

            return new AppDbContext(options);
        }

        public void Dispose() => _connection.Dispose();
    }
}
