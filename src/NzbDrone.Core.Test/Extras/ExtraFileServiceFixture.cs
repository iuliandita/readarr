using System.Collections.Generic;
using System.IO;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Books;
using NzbDrone.Core.Books.Events;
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
        private BookFile _bookFile;
        private string _extraPath;

        [SetUp]
        public void Setup()
        {
            var author = new Author { Id = 1, Path = "/library/Author".AsOsAgnostic() };
            _bookFile = new BookFile { Id = 42, Author = author, Path = Path.Combine(author.Path, "Book.epub") };
            _extraPath = Path.Combine(author.Path, "Book.nfo");

            Mocker.GetMock<IExtraFileRepository<OtherExtraFile>>()
                .Setup(s => s.GetFilesByBookFile(42))
                .Returns(new List<OtherExtraFile> { new OtherExtraFile { RelativePath = "Book.nfo" } });
            Mocker.GetMock<IDiskProvider>().Setup(s => s.FileExists(_extraPath)).Returns(true);
            Mocker.GetMock<IDiskProvider>().Setup(s => s.GetParentFolder(It.IsAny<string>())).Returns<string>(Path.GetDirectoryName);
        }

        [TestCase(DeleteMediaFileReason.Manual, true)]
        [TestCase(DeleteMediaFileReason.Upgrade, true)]
        [TestCase(DeleteMediaFileReason.ManualOverride, false)]
        [TestCase(DeleteMediaFileReason.NoLinkedEpisodes, false)]
        public void should_only_delete_extra_files_when_the_book_file_is_gone(DeleteMediaFileReason reason, bool deleted)
        {
            Subject.Handle(new BookFileDeletedEvent(_bookFile, reason));

            Mocker.GetMock<IRecycleBinProvider>().Verify(v => v.DeleteFile(_extraPath, It.IsAny<string>()), Times.Exactly(deleted ? 1 : 0));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void should_delete_extra_files_with_the_files_of_a_deleted_book(bool deleteFiles)
        {
            var book = new Book { BookFiles = new List<BookFile> { _bookFile } };

            Subject.HandleAsync(new BookDeletedEvent(book, deleteFiles, false));

            var times = Times.Exactly(deleteFiles ? 1 : 0);
            Mocker.GetMock<IRecycleBinProvider>().Verify(v => v.DeleteFile(_extraPath, It.IsAny<string>()), times);
            Mocker.GetMock<IExtraFileRepository<OtherExtraFile>>().Verify(v => v.DeleteForBookFile(42), times);
        }
    }
}
