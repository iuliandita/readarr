using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Books;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.CustomFormats;
using NzbDrone.Core.Extras;
using NzbDrone.Core.Extras.Files;
using NzbDrone.Core.Extras.Others;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.BookImport;
using NzbDrone.Core.Organizer;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.RootFolders;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;
using NzbDrone.Test.Common.AutoMoq;

namespace NzbDrone.Core.Test.MediaFiles
{
    // Runs the real import, upgrade, move and transfer code on real files. Only the database is mocked.
    [TestFixture]
    public class ImportUpgradeOnDiskFixture : CoreTest<ImportApprovedBooks>
    {
        private Author _author;
        private Book _book;
        private Edition _edition;
        private string _bookFolder;
        private string _downloadFolder;

        [SetUp]
        public void Setup()
        {
            var root = Path.Combine(TempFolder, "library");
            _bookFolder = Path.Combine(root, "Author", "Book");
            _downloadFolder = Path.Combine(TempFolder, "download");
            Directory.CreateDirectory(_bookFolder);
            Directory.CreateDirectory(_downloadFolder);

            _author = new Author
            {
                Id = 1,
                Path = Path.Combine(root, "Author"),
                QualityProfile = new QualityProfile { Items = Qualities.QualityFixture.GetDefaultQualities() }
            };
            _book = new Book { Id = 1, ForeignBookId = "1", Author = _author, BookFiles = new List<BookFile>() };
            _edition = new Edition { Id = 1, ForeignEditionId = "1", Book = _book, Monitored = true };
            _book.Editions = new List<Edition> { _edition };

            Mocker.SetConstant(Mocker.Resolve<IDiskProvider>(FileSystemType.Actual));
            Mocker.SetConstant<IDiskTransferService>(Mocker.Resolve<DiskTransferService>());
            Mocker.SetConstant<IRecycleBinProvider>(Mocker.Resolve<RecycleBinProvider>());

            Mocker.GetMock<IBuildFileNames>()
                .Setup(s => s.BuildBookFileName(It.IsAny<Author>(), It.IsAny<Edition>(), It.IsAny<BookFile>(), It.IsAny<NamingConfig>(), It.IsAny<List<CustomFormat>>()))
                .Returns<Author, Edition, BookFile, NamingConfig, List<CustomFormat>>((a, e, f, n, c) => $"Book - {f.Part}");
            Mocker.GetMock<IBuildFileNames>()
                .Setup(s => s.BuildBookFilePath(It.IsAny<Author>(), It.IsAny<Edition>(), It.IsAny<string>(), It.IsAny<string>()))
                .Returns<Author, Edition, string, string>((a, e, name, extension) => Path.Combine(_bookFolder, name + extension));
            Mocker.GetMock<IBuildFileNames>()
                .Setup(s => s.BuildBookPath(It.IsAny<Author>()))
                .Returns(_bookFolder);

            Mocker.SetConstant<IMoveBookFiles>(Mocker.Resolve<BookFileMovingService>());

            Mocker.GetMock<IRootFolderService>()
                .Setup(s => s.GetBestRootFolder(It.IsAny<string>()))
                .Returns(new RootFolder { Path = root });
            Mocker.GetMock<IEditionService>()
                .Setup(s => s.SetMonitored(It.IsAny<Edition>()))
                .Returns(new List<Edition> { _edition });

            Mocker.SetConstant<IUpgradeMediaFiles>(Mocker.Resolve<UpgradeMediaFileService>());
        }

        private string GivenLibraryFile(string name, bool tracked = true)
        {
            var path = Path.Combine(_bookFolder, name);
            File.WriteAllText(path, "old " + name);

            if (tracked)
            {
                _book.BookFiles.Value.Add(new BookFile { Id = _book.BookFiles.Value.Count + 1, EditionId = 1, Path = path, Quality = new QualityModel(Quality.MP3) });
            }

            return path;
        }

        private ImportDecision<LocalBook> GivenDownload(string name, int part = 1)
        {
            var path = Path.Combine(_downloadFolder, name);
            File.WriteAllText(path, "new " + name);

            return new ImportDecision<LocalBook>(new LocalBook
            {
                Author = _author,
                Book = _book,
                Edition = _edition,
                Part = part,
                Path = path,
                Quality = new QualityModel(Quality.MP3),
                FileTrackInfo = new ParsedTrackInfo()
            });
        }

        [Test]
        public void should_keep_every_new_part_when_upgrading_a_multi_part_audiobook()
        {
            GivenLibraryFile("Book - 1.mp3");
            GivenLibraryFile("Book - 2.mp3");
            GivenLibraryFile("Book - 3.mp3");

            var results = Subject.Import(new List<ImportDecision<LocalBook>> { GivenDownload("a.mp3", 1), GivenDownload("b.mp3", 2), GivenDownload("c.mp3", 3) }, true);

            results.Should().OnlyContain(r => r.Result == ImportResultType.Imported);
            Directory.GetFiles(_bookFolder).OrderBy(x => x).Select(File.ReadAllText)
                .Should().Equal("new a.mp3", "new b.mp3", "new c.mp3");

            // the disk provider has no mount information in tests
            ExceptionVerification.IgnoreWarns();
        }

        [Test]
        public void should_keep_the_old_file_when_another_file_occupies_the_destination()
        {
            var old = GivenLibraryFile("Book.mp3");
            var other = GivenLibraryFile("Book - 1.mp3", false);

            var results = Subject.Import(new List<ImportDecision<LocalBook>> { GivenDownload("a.mp3") }, true);

            results.Single().Errors.Should().Equal("Failed to import book, destination already exists.");
            File.Exists(old).Should().BeTrue();
            File.ReadAllText(other).Should().Be("old Book - 1.mp3");
            Mocker.GetMock<IMediaFileService>().Verify(v => v.Delete(It.IsAny<BookFile>(), It.IsAny<DeleteMediaFileReason>()), Times.Never());

            ExceptionVerification.IgnoreWarns();
        }

        [Test]
        public void should_keep_the_old_file_when_the_new_file_is_gone()
        {
            var old = GivenLibraryFile("Book - 1.mp3");
            var decision = GivenDownload("a.mp3");
            File.Delete(decision.Item.Path);

            var results = Subject.Import(new List<ImportDecision<LocalBook>> { decision }, true);

            results.Single().Result.Should().Be(ImportResultType.Skipped);
            File.Exists(old).Should().BeTrue();
            Mocker.GetMock<IMediaFileService>().Verify(v => v.Delete(It.IsAny<BookFile>(), It.IsAny<DeleteMediaFileReason>()), Times.Never());

            ExceptionVerification.IgnoreWarns();
        }

        [Test]
        public void should_import_the_file_when_its_tags_can_not_be_written()
        {
            Mocker.GetMock<IAudioTagService>()
                .Setup(s => s.WriteTags(It.IsAny<BookFile>(), It.IsAny<bool>(), It.IsAny<bool>()))
                .Throws(new InvalidOperationException());
            Mocker.SetConstant<IMetadataTagService>(Mocker.Resolve<MetadataTagService>());
            Mocker.SetConstant<IUpgradeMediaFiles>(Mocker.Resolve<UpgradeMediaFileService>());

            var results = Subject.Import(new List<ImportDecision<LocalBook>> { GivenDownload("a.mp3") }, true);

            results.Should().OnlyContain(r => r.Result == ImportResultType.Imported);
            Mocker.GetMock<IMediaFileService>().Verify(v => v.AddMany(It.Is<List<BookFile>>(f => f.Count == 1)), Times.Once());

            ExceptionVerification.IgnoreWarns();
        }

        [Test]
        public void should_keep_the_old_files_when_a_later_part_is_gone()
        {
            var old = GivenLibraryFile("Book.mp3");
            var decisions = new List<ImportDecision<LocalBook>> { GivenDownload("a.mp3", 1), GivenDownload("b.mp3", 2) };
            File.Delete(decisions[1].Item.Path);

            var results = Subject.Import(decisions, true);

            results.Should().NotContain(r => r.Result == ImportResultType.Imported);
            Directory.GetFiles(_bookFolder).Should().Equal(old);
            File.Exists(decisions[0].Item.Path).Should().BeTrue();

            ExceptionVerification.IgnoreWarns();
        }

        [Test]
        public void should_keep_the_old_file_when_the_new_parts_would_get_the_same_name()
        {
            var old = GivenLibraryFile("Old.mp3");
            Mocker.GetMock<IBuildFileNames>()
                .Setup(s => s.BuildBookFileName(It.IsAny<Author>(), It.IsAny<Edition>(), It.IsAny<BookFile>(), It.IsAny<NamingConfig>(), It.IsAny<List<CustomFormat>>()))
                .Returns("Book");

            var results = Subject.Import(new List<ImportDecision<LocalBook>> { GivenDownload("a.mp3", 1), GivenDownload("b.mp3", 2) }, true);

            results.Should().NotContain(r => r.Result == ImportResultType.Imported);
            Directory.GetFiles(_bookFolder).Should().Equal(old);

            ExceptionVerification.IgnoreWarns();
        }

        [Test]
        public void should_keep_all_old_files_or_import_all_new_parts([Range(1, 40)] int seed)
        {
            var random = new Random(seed);
            var oldCount = random.Next(1, 5);
            var newCount = random.Next(1, 5);

            var old = Enumerable.Range(1, oldCount).Select(i => GivenLibraryFile($"Book - {i}.mp3")).ToList();
            var decisions = Enumerable.Range(1, newCount).Select(i => GivenDownload($"{i}.mp3", i)).ToList();

            if (random.Next(3) == 0)
            {
                File.Delete(decisions[random.Next(newCount)].Item.Path);
            }

            if (random.Next(3) == 0)
            {
                GivenLibraryFile($"Book - {oldCount + 1}.mp3", false);
            }

            var results = Subject.Import(decisions.OrderBy(d => random.Next()).ToList(), true);
            var imported = results.Count(r => r.Result == ImportResultType.Imported);

            if (imported == 0)
            {
                old.Should().OnlyContain(f => File.ReadAllText(f).StartsWith("old"));
            }
            else
            {
                imported.Should().Be(newCount);
                Enumerable.Range(1, newCount).Should().OnlyContain(i => File.ReadAllText(Path.Combine(_bookFolder, $"Book - {i}.mp3")) == $"new {i}.mp3");
            }

            ExceptionVerification.IgnoreWarns();
        }

        private List<OtherExtraFile> GivenExtraFilesAreImported(string extensions)
        {
            var saved = new List<OtherExtraFile>();

            Mocker.GetMock<IConfigService>().SetupGet(s => s.ImportExtraFiles).Returns(true);
            Mocker.GetMock<IConfigService>().SetupGet(s => s.ExtraFileExtensions).Returns(extensions);
            Mocker.GetMock<IOtherExtraFileService>()
                .Setup(s => s.Upsert(It.IsAny<OtherExtraFile>()))
                .Callback<OtherExtraFile>(saved.Add);
            Mocker.GetMock<IMediaFileService>()
                .Setup(s => s.AddMany(It.IsAny<List<BookFile>>()))
                .Callback<List<BookFile>>(files => files.ForEach(f => f.Id = 42));

            Mocker.SetConstant<IEnumerable<IManageExtraFiles>>(new IManageExtraFiles[] { Mocker.Resolve<OtherExtraService>() });
            Mocker.SetConstant<IExtraService>(Mocker.Resolve<ExtraService>());

            return saved;
        }

        [Test]
        public void should_link_an_extra_file_to_the_saved_book_file()
        {
            var saved = GivenExtraFilesAreImported("nfo");
            var decision = GivenDownload("a.mp3");
            File.WriteAllText(Path.Combine(_downloadFolder, "a.nfo"), "extra");

            Subject.Import(new List<ImportDecision<LocalBook>> { decision }, true);

            var target = Path.Combine(_bookFolder, "Book - 1.nfo");
            File.ReadAllText(target).Should().Be("extra");
            saved.Should().ContainSingle().Which.BookFileId.Should().Be(42);
            Mocker.GetMock<IMediaFileAttributeService>().Verify(v => v.SetFilePermissions(target), Times.Once());

            ExceptionVerification.IgnoreWarns();
        }

        [Test]
        public void should_not_replace_the_imported_book_with_an_extra_file()
        {
            var saved = GivenExtraFilesAreImported("mp3");
            var decision = GivenDownload("a.mp3");
            File.WriteAllText(Path.Combine(_downloadFolder, "a sample.mp3"), "extra");

            Subject.Import(new List<ImportDecision<LocalBook>> { decision }, true);

            File.ReadAllText(Path.Combine(_bookFolder, "Book - 1.mp3")).Should().Be("new a.mp3");
            saved.Should().BeEmpty();

            ExceptionVerification.IgnoreWarns();
        }

        [Test]
        public void should_import_every_file_of_an_audiobook_with_several_discs()
        {
            Directory.CreateDirectory(Path.Combine(_downloadFolder, "CD1"));
            Directory.CreateDirectory(Path.Combine(_downloadFolder, "CD2"));

            var decisions = new List<ImportDecision<LocalBook>>
            {
                GivenDownload(Path.Combine("CD2", "1.mp3"), 1),
                GivenDownload(Path.Combine("CD1", "1.mp3"), 1),
                GivenDownload(Path.Combine("CD1", "2.mp3"), 2)
            };

            var results = Subject.Import(decisions, true);

            results.Should().OnlyContain(r => r.Result == ImportResultType.Imported);
            Directory.GetFiles(_bookFolder).OrderBy(x => x).Select(File.ReadAllText)
                .Should().Equal("new " + Path.Combine("CD1", "1.mp3"), "new " + Path.Combine("CD1", "2.mp3"), "new " + Path.Combine("CD2", "1.mp3"));

            ExceptionVerification.IgnoreWarns();
        }

        [Test]
        public void should_import_one_copy_of_an_audiobook_file()
        {
            var results = Subject.Import(new List<ImportDecision<LocalBook>> { GivenDownload("a.mp3"), GivenDownload("copy of a.mp3") }, true);

            results.Should().ContainSingle(r => r.Result == ImportResultType.Imported);

            ExceptionVerification.IgnoreWarns();
        }
    }
}
