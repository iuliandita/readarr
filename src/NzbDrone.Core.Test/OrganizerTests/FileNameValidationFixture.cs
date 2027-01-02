using FluentAssertions;
using FluentValidation;
using NUnit.Framework;
using NzbDrone.Core.Organizer;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.OrganizerTests
{
    [TestFixture]
    public class FileNameValidationFixture : TestBase
    {
        private class FormatValidator : AbstractValidator<NamingConfig>
        {
            public FormatValidator()
            {
                RuleFor(c => c.StandardBookFormat).ValidBookFormat();
            }
        }

        [TestCase("{Book Title} - {Author Name}{ (PartNumber)}", true)]
        [TestCase("{Book Title}{ (PartNumber of PartCount)}", true)]
        [TestCase("{Book Title}{ (PartNumber:00)}", true)]
        [TestCase("{Original Title}", true)]
        [TestCase("{Book Title}{ (PartCount)}", false)]
        [TestCase("{Book Title}", false)]
        public void should_require_a_part_number(string format, bool valid)
        {
            new FormatValidator().Validate(new NamingConfig { StandardBookFormat = format }).IsValid.Should().Be(valid);
        }
    }
}
