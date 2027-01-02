using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Blocklisting;
using NzbDrone.Core.Download.History;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.MusicTests
{
    [TestFixture]
    public class MoveRecordsToAuthorFixture : DbTest
    {
        [Test]
        public void should_move_the_download_history_of_one_author()
        {
            Mocker.SetConstant<IDownloadHistoryRepository>(Mocker.Resolve<DownloadHistoryRepository>());
            Db.InsertMany(new List<DownloadHistory>
            {
                new DownloadHistory { AuthorId = 1, DownloadId = "a", SourceTitle = "a", Date = DateTime.UtcNow },
                new DownloadHistory { AuthorId = 2, DownloadId = "b", SourceTitle = "b", Date = DateTime.UtcNow }
            });

            Mocker.Resolve<DownloadHistoryService>().MoveToAuthor(1, 3);

            Db.All<DownloadHistory>().OrderBy(h => h.DownloadId).Select(h => h.AuthorId).Should().Equal(3, 2);
        }

        [Test]
        public void should_move_the_blocklist_of_one_author()
        {
            Mocker.SetConstant<IBlocklistRepository>(Mocker.Resolve<BlocklistRepository>());
            Db.InsertMany(new List<Blocklist>
            {
                new Blocklist { AuthorId = 1, BookIds = new List<int> { 1 }, SourceTitle = "a", Quality = new QualityModel(Quality.MP3), Date = DateTime.UtcNow },
                new Blocklist { AuthorId = 2, BookIds = new List<int> { 2 }, SourceTitle = "b", Quality = new QualityModel(Quality.MP3), Date = DateTime.UtcNow }
            });

            Mocker.Resolve<BlocklistService>().MoveToAuthor(1, 3);

            Db.All<Blocklist>().OrderBy(b => b.SourceTitle).Select(b => b.AuthorId).Should().Equal(3, 2);
        }
    }
}
