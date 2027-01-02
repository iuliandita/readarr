using System.Collections.Generic;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Download;
using NzbDrone.Core.Notifications;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.NotificationTests
{
    [TestFixture]
    public class NotificationServiceFixture : CoreTest<NotificationService>
    {
        [TestCase(false, 1)]
        [TestCase(true, 0)]
        public void should_handle_a_failed_download_that_is_not_tracked(bool tagged, int sent)
        {
            var definition = new NotificationDefinition { Id = 1 };

            if (tagged)
            {
                definition.Tags.Add(1);
            }

            var notification = Mocker.GetMock<INotification>();
            notification.SetupGet(s => s.Definition).Returns(definition);
            Mocker.GetMock<INotificationFactory>()
                .Setup(s => s.OnDownloadFailureEnabled(It.IsAny<bool>()))
                .Returns(new List<INotification> { notification.Object });

            Subject.Handle(new DownloadFailedEvent { SourceTitle = "Author - Book" });

            notification.Verify(v => v.OnDownloadFailure(It.IsAny<DownloadFailedMessage>()), Times.Exactly(sent));
            Mocker.GetMock<INotificationStatusService>().Verify(v => v.RecordFailure(It.IsAny<int>(), It.IsAny<System.TimeSpan>()), Times.Never());
        }
    }
}
