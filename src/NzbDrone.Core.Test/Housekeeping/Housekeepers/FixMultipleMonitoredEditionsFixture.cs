using System.Linq;
using FizzWare.NBuilder;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Books;
using NzbDrone.Core.Housekeeping.Housekeepers;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.Housekeeping.Housekeepers
{
    [TestFixture]
    public class FixMultipleMonitoredEditionsFixture : DbTest<FixMultipleMonitoredEditions, Edition>
    {
        [Test]
        public void should_leave_one_monitored_edition_per_book()
        {
            var editions = Builder<Edition>.CreateListOfSize(5)
                                           .All()
                                           .With(e => e.Monitored = true)
                                           .TheFirst(3)
                                           .With(e => e.BookId = 1)
                                           .TheNext(1)
                                           .With(e => e.BookId = 2)
                                           .TheNext(1)
                                           .With(e => e.BookId = 3)
                                           .With(e => e.Monitored = false)
                                           .BuildListOfNew();

            Db.InsertMany(editions);
            Subject.Clean();
            AllStoredModels.Where(e => e.Monitored).Select(e => e.BookId).Should().BeEquivalentTo(new[] { 1, 2 });
        }
    }
}
