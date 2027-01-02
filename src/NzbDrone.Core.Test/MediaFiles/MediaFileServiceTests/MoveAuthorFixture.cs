using System.Linq;
using FizzWare.NBuilder;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Books;
using NzbDrone.Core.Books.Events;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.MediaFiles.MediaFileServiceTests
{
    [TestFixture]
    public class MoveAuthorFixture : DbTest<MediaFileService, BookFile>
    {
        [TestCase("", "")]
        [TestCase("", "/")]
        [TestCase("/", "")]
        [TestCase("/", "/")]
        public void should_update_the_paths_of_the_files_when_an_author_is_moved(string sourceEnd, string destinationEnd)
        {
            PosixOnly();

            Mocker.SetConstant<IMediaFileRepository>(Mocker.Resolve<MediaFileRepository>());
            Db.InsertMany(new[] { "/old/Author/Book/1.mp3", "/old/Author 2/Book/1.mp3" }
                .Select(path => Builder<BookFile>.CreateNew()
                    .With(f => f.Id = 0)
                    .With(f => f.Path = path)
                    .With(f => f.Quality = new QualityModel(Quality.MP3))
                    .Build())
                .ToList());

            Subject.Handle(new AuthorMovedEvent(new Author(), "/old/Author" + sourceEnd, "/new/Author" + destinationEnd));

            Db.All<BookFile>().Select(f => f.Path).Should().BeEquivalentTo("/new/Author/Book/1.mp3", "/old/Author 2/Book/1.mp3");
        }
    }
}
