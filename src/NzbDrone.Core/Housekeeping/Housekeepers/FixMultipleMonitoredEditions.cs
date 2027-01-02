using Dapper;
using NzbDrone.Core.Datastore;

namespace NzbDrone.Core.Housekeeping.Housekeepers
{
    public class FixMultipleMonitoredEditions : IHousekeepingTask
    {
        private readonly IMainDatabase _database;

        public FixMultipleMonitoredEditions(IMainDatabase database)
        {
            _database = database;
        }

        public void Clean()
        {
            using var mapper = _database.OpenConnection();

            if (_database.DatabaseType == DatabaseType.PostgreSQL)
            {
                mapper.Execute(@"UPDATE ""Editions""
                                SET ""Monitored"" = false
                                WHERE ""Monitored"" = true
                                AND ""Id"" NOT IN (
                                    SELECT MAX(""Id"")
                                    FROM ""Editions""
                                    WHERE ""Monitored"" = true
                                    GROUP BY ""BookId""
                                )");
            }
            else
            {
                mapper.Execute(@"UPDATE ""Editions""
                                SET ""Monitored"" = 0
                                WHERE ""Monitored"" = 1
                                AND ""Id"" NOT IN (
                                    SELECT MAX(""Id"")
                                    FROM ""Editions""
                                    WHERE ""Monitored"" = 1
                                    GROUP BY ""BookId""
                                )");
            }
        }
    }
}
