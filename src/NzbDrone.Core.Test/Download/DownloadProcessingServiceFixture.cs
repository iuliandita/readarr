using System.Collections.Generic;
using System.IO;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Download;
using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.Download
{
    [TestFixture]
    public class DownloadProcessingServiceFixture : CoreTest<DownloadProcessingService>
    {
        [Test]
        public void should_retry_an_import_that_threw()
        {
            var trackedDownload = new TrackedDownload
            {
                State = TrackedDownloadState.ImportPending,
                IsTrackable = true,
                DownloadItem = new DownloadClientItem { Title = "Author - Book" }
            };

            Mocker.GetMock<IConfigService>().SetupGet(s => s.EnableCompletedDownloadHandling).Returns(true);
            Mocker.GetMock<ITrackedDownloadService>().Setup(s => s.GetTrackedDownloads()).Returns(new List<TrackedDownload> { trackedDownload });
            Mocker.GetMock<ICompletedDownloadService>()
                .Setup(s => s.Import(trackedDownload))
                .Callback(() => trackedDownload.State = TrackedDownloadState.Importing)
                .Throws(new IOException("share is gone"));

            Subject.Execute(new ProcessMonitoredDownloadsCommand());

            trackedDownload.State.Should().Be(TrackedDownloadState.ImportPending);
            trackedDownload.Status.Should().Be(TrackedDownloadStatus.Warning);
            ExceptionVerification.ExpectedErrors(1);
        }
    }
}
