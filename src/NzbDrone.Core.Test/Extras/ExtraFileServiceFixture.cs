using System.Collections.Generic;
using System.IO;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Books;
using NzbDrone.Core.Extras.Files;
using NzbDrone.Core.Extras.Others;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.Events;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.Extras
{
    [TestFixture]
    public class ExtraFileServiceFixture : CoreTest<OtherExtraFileService>
    {
        [TestCase(DeleteMediaFileReason.Manual, true)]
        [TestCase(DeleteMediaFileReason.Upgrade, true)]
        [TestCase(DeleteMediaFileReason.ManualOverride, false)]
        [TestCase(DeleteMediaFileReason.NoLinkedEpisodes, false)]
        public void should_only_delete_extra_files_when_the_book_file_is_gone(DeleteMediaFileReason reason, bool deleted)
        {
            var author = new Author { Id = 1, Path = "/library/Author".AsOsAgnostic() };
            var bookFile = new BookFile { Id = 42, Author = author, Path = Path.Combine(author.Path, "Book.epub") };
            var extraPath = Path.Combine(author.Path, "Book.nfo");

            Mocker.GetMock<IExtraFileRepository<OtherExtraFile>>()
                .Setup(s => s.GetFilesByBookFile(42))
                .Returns(new List<OtherExtraFile> { new OtherExtraFile { RelativePath = "Book.nfo" } });
            Mocker.GetMock<IDiskProvider>().Setup(s => s.FileExists(extraPath)).Returns(true);
            Mocker.GetMock<IDiskProvider>().Setup(s => s.GetParentFolder(It.IsAny<string>())).Returns<string>(Path.GetDirectoryName);

            Subject.Handle(new BookFileDeletedEvent(bookFile, reason));

            Mocker.GetMock<IRecycleBinProvider>().Verify(v => v.DeleteFile(extraPath, It.IsAny<string>()), Times.Exactly(deleted ? 1 : 0));
        }
    }
}
