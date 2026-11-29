namespace PaperFlow.Web.Tests.Validation
{
    using System.ComponentModel.DataAnnotations;
    using NUnit.Framework;
    using PaperFlow.Services.Models.Papers;
    using PaperFlow.Services.Models.Reading;
    using PaperFlow.Web.ViewModels.Papers;
    using PaperFlow.Web.ViewModels.Account;


[TestFixture]
public sealed class PaperViewModelValidationTests
{
    private static List<ValidationResult> Validate(object value)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(value, new ValidationContext(value), results, validateAllProperties: true);
        return results;
    }

    [TestCase("Alice, Bob, alice")]
    [TestCase("Alice,,Bob")]
    [TestCase("Alice,")]
    public void Create_InvalidAuthorList_ReportsValidationErrors(string names)
    {
        var model = new PaperCreateViewModel { Title = "A valid research paper", Authors = names };
        Assert.That(Validate(model), Is.Not.Empty);
    }

    [Test]
    public void Create_ValidMetadata_PassesValidation()
    {
        var model = new PaperCreateViewModel
        {
            Title = "A valid research paper",
            Authors = "Alice, Bob",
            Categories = "Robotics, AI",
            PublicationUrl = "https://example.org/paper"
        };
        Assert.That(Validate(model), Is.Empty);
    }

    [TestCase("ftp://example.org/file")]
    [TestCase("javascript:alert(1)")]
    [TestCase("not a url")]
    public void Edit_UnsafePublicationUrl_IsRejected(string url)
    {
        var model = new PaperEditViewModel { Title = "Valid paper title", PublicationUrl = url };
        Assert.That(Validate(model), Is.Not.Empty);
    }

    [Test]
    public void Edit_ValidHttpAndHttpsUrls_AreAccepted()
    {
        var model = new PaperEditViewModel
        {
            Title = "Valid paper title",
            PublicationUrl = "https://example.org/a",
            PdfUrl = "http://example.org/file.pdf"
        };
        Assert.That(Validate(model), Is.Empty);
    }

    [Test]
    public void Edit_ToDto_RemovesWhitespaceAndDuplicateAuthors()
    {
        var model = new PaperEditViewModel
        {
            Id = 20,
            Title = "Edited",
            Authors = " Alice , Bob, alice ",
            Categories = "Robot, AI, robot"
        };
        PaperEditDto dto = model.ToDto();
        Assert.Multiple(() =>
        {
            Assert.That(dto.Id, Is.EqualTo(20));
            Assert.That(dto.Authors, Is.EqualTo(new[] { "Alice", "Bob" }));
            Assert.That(dto.Categories, Is.EqualTo(new[] { "Robot", "AI" }));
        });
    }

    [Test]
    public void Edit_FromDto_RecreatesCommaSeparatedLists()
    {
        var dto = new PaperEditDto
        {
            Id = 20,
            Title = "A title",
            Authors = ["Alice", "Bob"],
            Categories = ["AI", "Robotics"]
        };
        var model = PaperEditViewModel.FromDto(dto);
        Assert.That(model.Authors, Is.EqualTo("Alice, Bob"));
        Assert.That(model.Categories, Is.EqualTo("AI, Robotics"));
    }

    [TestCase(11, 10, "Reading")]
    [TestCase(1, null, "Reading")]
    [TestCase(0, null, "Invalid")]
    public void Reading_InvalidProgressOrStatus_IsRejected(int current, int? total, string status)
    {
        var model = new PaperReadingEditViewModel
        {
            PaperId = 1,
            Status = status,
            CurrentPage = current,
            TotalPages = total
        };
        Assert.That(Validate(model), Is.Not.Empty);
    }

    [Test]
    public void Reading_CompletedWithCurrentPageAndNoTotal_IsAllowed()
    {
        var model = new PaperReadingEditViewModel { PaperId = 1, Status = "Completed", CurrentPage = 3 };
        Assert.That(Validate(model), Is.Empty);
    }

    [Test]
    public void Reading_RoundTrip_PreservesFields()
    {
        var dto = new PaperReadingDto
        {
            PaperId = 9,
            Title = "Paper",
            Status = "Reading",
            TotalPages = 30,
            CurrentPage = 10,
            Rating = 4
        };
        var model = PaperReadingEditViewModel.FromDto(dto);
        var roundTrip = model.ToDto();
        Assert.That(roundTrip.PaperId, Is.EqualTo(9));
        Assert.That(roundTrip.CurrentPage, Is.EqualTo(10));
        Assert.That(roundTrip.TotalPages, Is.EqualTo(30));
        Assert.That(roundTrip.Rating, Is.EqualTo(4));
    }

    [Test]
    public void Search_SimpleModeWithoutKeywords_IsInvalid()
    {
        var model = new PaperSearchViewModel { Advanced = false, Query = "   " };
        Assert.That(Validate(model), Is.Not.Empty);
    }

    [Test]
    public void Search_AdvancedModeWithReversedDateRange_IsInvalid()
    {
        var model = new PaperSearchViewModel
        {
            Advanced = true,
            SubmittedFrom = new DateOnly(2026, 11, 10),
            SubmittedTo = new DateOnly(2026, 11, 1)
        };
        Assert.That(Validate(model), Is.Not.Empty);
    }

    [Test]
    public void Search_NoSelectedProviders_IsInvalid()
    {
        var model = new PaperSearchViewModel { SelectedSources = [] };
        Assert.That(Validate(model), Is.Not.Empty);
    }

    [Test]
    public void LibraryQuery_InvalidPagingAndSort_AreNormalized()
    {
        var query = new PaperLibraryQuery { Search = "  robotics  ", Sort = "DROP TABLE", Page = -5, PageSize = 1000 };
        query.Normalize();
        Assert.Multiple(() =>
        {
            Assert.That(query.Search, Is.EqualTo("robotics"));
            Assert.That(query.Page, Is.EqualTo(1));
            Assert.That(query.PageSize, Is.EqualTo(10));
            Assert.That(query.Sort, Is.EqualTo("added_desc"));
        });
    }

    [Test]
    public void Account_InvalidPhone_IsRejected()
    {
        var model = new ProfileViewModel { PhoneNumber = "THIS-IS-NOT-A-PHONE-NUMBER" };
        Assert.That(Validate(model), Is.Not.Empty);
    }

    [Test]
    public void Account_MismatchingNewPasswords_AreRejected()
    {
        var model = new ChangePasswordViewModel
        {
            CurrentPassword = "OldSecret12!",
            NewPassword = "NewSecret12!",
            ConfirmPassword = "Different12!"
        };
        Assert.That(Validate(model), Is.Not.Empty);
    }
}

}

