using System;
using System.Collections.Generic;
using System.IO;
using Moq;
using NUnit.Framework;
using NzbDrone.Common;
using NzbDrone.Common.Disk;
using NzbDrone.Common.EnvironmentInfo;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Backup;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.Backup
{
    [TestFixture]
    public class BackupServiceFixture : CoreTest<BackupService>
    {
        private string _oldBackup;

        [SetUp]
        public void Setup()
        {
            WithTempAsAppPath();
            Mocker.GetMock<IAppFolderInfo>().SetupGet(s => s.TempFolder).Returns(TempFolder);

            var backupFolder = Path.Combine(TempFolder, "backups");
            _oldBackup = Path.Combine(backupFolder, "scheduled", "readarr_backup_v0.1.0.0_2020.01.01_00.00.00.zip");

            Mocker.GetMock<IConfigService>().SetupGet(s => s.BackupFolder).Returns(backupFolder);
            Mocker.GetMock<IConfigService>().SetupGet(s => s.BackupRetention).Returns(7);
            Mocker.GetMock<IDiskProvider>().Setup(s => s.FolderWritable(It.IsAny<string>())).Returns(true);
            Mocker.GetMock<IDiskProvider>().Setup(s => s.GetFiles(It.IsAny<string>(), false)).Returns(new List<string>());
            Mocker.GetMock<IDiskProvider>().Setup(s => s.GetFiles(Path.GetDirectoryName(_oldBackup), false)).Returns(new[] { _oldBackup });
            Mocker.GetMock<IDiskProvider>().Setup(s => s.FileGetLastWrite(_oldBackup)).Returns(DateTime.UtcNow.AddDays(-30));
        }

        [Test]
        public void should_delete_old_backups_after_a_new_one_is_made()
        {
            Subject.Backup(BackupType.Scheduled);

            Mocker.GetMock<IDiskProvider>().Verify(v => v.DeleteFile(_oldBackup), Times.Once());
        }

        [Test]
        public void should_keep_old_backups_when_the_new_one_fails()
        {
            Mocker.GetMock<IArchiveService>()
                .Setup(s => s.CreateZip(It.IsAny<string>(), It.IsAny<IEnumerable<string>>()))
                .Throws(new IOException("disk full"));

            Assert.Throws<IOException>(() => Subject.Backup(BackupType.Scheduled));

            Mocker.GetMock<IDiskProvider>().Verify(v => v.DeleteFile(_oldBackup), Times.Never());
        }

        [Test]
        public void should_not_restore_a_config_file_as_the_database()
        {
            var appFolder = Mocker.Resolve<IAppFolderInfo>();

            Subject.Restore("readarr_backup_restore.xml");

            Mocker.GetMock<IDiskProvider>().Verify(v => v.MoveFile("readarr_backup_restore.xml", appFolder.GetConfigPath(), true), Times.Once());
            Mocker.GetMock<IDiskProvider>().Verify(v => v.MoveFile(It.IsAny<string>(), appFolder.GetDatabaseRestore(), It.IsAny<bool>()), Times.Never());
        }
    }
}
