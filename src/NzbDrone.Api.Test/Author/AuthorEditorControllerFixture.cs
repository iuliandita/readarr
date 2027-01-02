using System.Collections.Generic;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Books;
using NzbDrone.Test.Common;
using Readarr.Api.V1.Author;

namespace NzbDrone.Api.Test.Author
{
    [TestFixture]
    public class AuthorEditorControllerFixture : TestBase<AuthorEditorController>
    {
        [TestCase(true)]
        [TestCase(false)]
        public void should_pass_the_delete_files_choice_on(bool deleteFiles)
        {
            Subject.DeleteAuthor(new AuthorEditorResource { AuthorIds = new List<int> { 1, 2 }, DeleteFiles = deleteFiles });

            Mocker.GetMock<IAuthorService>()
                .Verify(v => v.DeleteAuthor(It.IsIn(1, 2), deleteFiles, It.IsAny<bool>()), Times.Exactly(2));
        }
    }
}
