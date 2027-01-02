using FizzWare.NBuilder;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Books;
using NzbDrone.Core.Books.Events;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.RootFolders;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.MusicTests
{
    // Deletes a book from a real database, with the handlers in the order the event aggregator runs them.
    [TestFixture]
    public class DeleteBookWithFilesFixture : DbTest<BookService, Book>
    {
        private Author _author;
        private Book _book;
        private string _path;

        [SetUp]
        public void Setup()
        {
            _path = @"C:\Test\Author\Book.epub".AsOsAgnostic();

            // ids differ on purpose, so that a mix-up between book and edition ids shows
            Db.Insert(Builder<Edition>.CreateNew().With(e => e.Id = 0).With(e => e.BookId = 99).Build());

            var metadata = Builder<AuthorMetadata>.CreateNew().With(a => a.Id = 0).Build();
            Db.Insert(metadata);
            _author = Builder<Author>.CreateNew().With(a => a.Id = 0).With(a => a.AuthorMetadataId = metadata.Id).Build();
            Db.Insert(_author);

            _book = Builder<Book>.CreateNew().With(b => b.Id = 0).With(b => b.AuthorMetadataId = metadata.Id).Build();
            Db.Insert(_book);

            var edition = Builder<Edition>.CreateNew().With(e => e.Id = 0).With(e => e.BookId = _book.Id).With(e => e.ForeignEditionId = "2").Build();
            Db.Insert(edition);

            Db.Insert(Builder<BookFile>.CreateNew()
                .With(f => f.Id = 0)
                .With(f => f.EditionId = edition.Id)
                .With(f => f.Path = _path)
                .With(f => f.Quality = new QualityModel(Quality.EPUB))
                .Build());

            Mocker.SetConstant<IBookRepository>(Mocker.Resolve<BookRepository>());
            Mocker.SetConstant<IEditionRepository>(Mocker.Resolve<EditionRepository>());
            Mocker.SetConstant<IMediaFileRepository>(Mocker.Resolve<MediaFileRepository>());
            Mocker.SetConstant<IMediaFileService>(Mocker.Resolve<MediaFileService>());

            Mocker.GetMock<IDiskProvider>().Setup(s => s.FileExists(_path)).Returns(true);

            Mocker.GetMock<IRootFolderService>()
                .Setup(s => s.GetBestRootFolder(It.IsAny<string>()))
                .Returns(new RootFolder());

            Mocker.GetMock<IEventAggregator>()
                .Setup(s => s.PublishEvent(It.IsAny<BookDeletedEvent>()))
                .Callback<BookDeletedEvent>(message =>
                {
                    Mocker.Resolve<EditionService>().Handle(message);
                    Mocker.Resolve<MediaFileDeletionService>().HandleAsync(message);
                    ((MediaFileService)Mocker.Resolve<IMediaFileService>()).HandleAsync(message);
                });
        }

        [Test]
        public void should_delete_the_files_and_their_rows_when_asked()
        {
            Subject.DeleteBook(_book.Id, true);

            Mocker.GetMock<IRecycleBinProvider>().Verify(v => v.DeleteFile(_path, It.IsAny<string>()), Times.Once());
            Db.All<BookFile>().Should().BeEmpty();
        }

        [Test]
        public void should_delete_the_rows_of_files_that_are_already_gone()
        {
            Mocker.GetMock<IDiskProvider>().Setup(s => s.FileExists(_path)).Returns(false);

            Subject.DeleteBook(_book.Id, true);

            Mocker.GetMock<IRecycleBinProvider>().Verify(v => v.DeleteFile(It.IsAny<string>(), It.IsAny<string>()), Times.Never());
            Db.All<BookFile>().Should().BeEmpty();
        }

        [Test]
        public void should_unlink_the_files_when_the_author_is_deleted()
        {
            Subject.Handle(new AuthorDeletedEvent(_author, false, false));

            Db.All<BookFile>().Should().ContainSingle().Which.EditionId.Should().Be(0);
        }

        [Test]
        public void should_keep_and_unlink_the_files_otherwise()
        {
            Subject.DeleteBook(_book.Id, false);

            Mocker.GetMock<IRecycleBinProvider>().Verify(v => v.DeleteFile(It.IsAny<string>(), It.IsAny<string>()), Times.Never());
            Db.All<BookFile>().Should().ContainSingle().Which.EditionId.Should().Be(0);
        }
    }
}
