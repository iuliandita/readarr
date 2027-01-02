using System.Collections.Generic;
using System.IO.Abstractions.TestingHelpers;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Books;
using NzbDrone.Core.Download;
using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.MediaFiles.BookImport;
using NzbDrone.Core.MediaFiles.BookImport.Manual;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.RootFolders;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.MediaFiles
{
    [TestFixture]
    public class ManualImportServiceFixture : CoreTest<ManualImportService>
    {
        // book ids of the download, then "book id:file" of each chosen file, with ! for one that fails
        [TestCase("1,2", "1:a.mp3,1:b.mp3", false)]
        [TestCase("1", "1:a.mp3,1:!b.mp3", false)]
        [TestCase("1", "1:a.mp3,1:b.mp3", true)]
        [TestCase("1,2", "1:a.mp3,2:b.mp3", true)]
        public void should_only_complete_the_download_when_all_its_books_were_imported(string downloadBooks, string files, bool completed)
        {
            var fileSystem = new MockFileSystem(files.Split(',').ToDictionary(x => ("/drop/" + x.Split(':')[1]).AsOsAgnostic(), x => new MockFileData("audio")));
            var trackedDownload = new TrackedDownload
            {
                State = TrackedDownloadState.ImportFailed,
                DownloadItem = new DownloadClientItem { DownloadId = "id" },
                ImportItem = new DownloadClientItem { OutputPath = new OsPath("/drop".AsOsAgnostic()) },
                RemoteBook = new RemoteBook { Books = downloadBooks.Split(',').Select(x => new Book { Id = int.Parse(x) }).ToList() }
            };

            Mocker.GetMock<IAuthorService>().Setup(s => s.GetAuthor(1)).Returns(new Author { Id = 1, Path = "/library/Author".AsOsAgnostic() });
            Mocker.GetMock<IBookService>().Setup(s => s.GetBook(It.IsAny<int>())).Returns<int>(id => new Book { Id = id });
            Mocker.GetMock<IEditionService>().Setup(s => s.GetEditionByForeignEditionId(It.IsAny<string>())).Returns(new Edition());
            Mocker.GetMock<IRootFolderService>().Setup(s => s.GetBestRootFolder(It.IsAny<string>())).Returns(new RootFolder());
            Mocker.GetMock<IDiskProvider>().Setup(s => s.GetFileInfo(It.IsAny<string>())).Returns<string>(path => fileSystem.FileInfo.FromFileName(path));
            Mocker.GetMock<ITrackedDownloadService>().Setup(s => s.Find("id")).Returns(trackedDownload);
            Mocker.GetMock<IImportApprovedBooks>()
                .Setup(s => s.Import(It.IsAny<List<ImportDecision<LocalBook>>>(), It.IsAny<bool>(), It.IsAny<DownloadClientItem>(), It.IsAny<ImportMode>()))
                .Returns<List<ImportDecision<LocalBook>>, bool, DownloadClientItem, ImportMode>((decisions, r, d, m) =>
                    decisions.Select(x => x.Item.Path.Contains('!') ? new ImportResult(x, "failed") : new ImportResult(x)).ToList());

            Subject.Execute(new ManualImportCommand
            {
                Files = files.Split(',').Select(x => x.Split(':')).Select(x => new ManualImportFile
                {
                    AuthorId = 1,
                    BookId = int.Parse(x[0]),
                    Path = ("/drop/" + x[1]).AsOsAgnostic(),
                    DownloadId = "id"
                }).ToList()
            });

            trackedDownload.State.Should().Be(completed ? TrackedDownloadState.Imported : TrackedDownloadState.ImportFailed);
        }
    }
}
