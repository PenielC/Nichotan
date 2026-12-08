using AwesomeAssertions;
using Nichotan.Application.Applications;
using Nichotan.Domain.Applications;

namespace Nichotan.Tests.Unit;

/// <summary>Turning what a scan reader found into form answers (BR-4.22). All the data here is made up.</summary>
public class PaperFormMapperTests
{
    private static readonly DateOnly Today = new(2026, 12, 8);

    private static ScannedField F(string key, string? value, double? confidence = 0.95) => new(key, value, confidence);

    private static ScannedTable Table(params string[][] rows) =>
        new(rows.SelectMany((cells, r) => cells.Select((text, c) => new ScannedCell(r, c, text))).ToList());

    private static FormScanResult Map(IEnumerable<ScannedField> fields, params ScannedTable[] tables) => PaperFormMapper.Map(new ScannedDocument(fields.ToList(), tables), Today);

    [Fact]
    public void Printed_labels_fill_the_matching_fields()
    {
        var result = Map([
            F("First name", "Chipo"),
            F("Middle name(s)", "Anne"),
            F("Last or family name:", "Testperson"),
            F("Birthdate (dd/mm/yyyy)", "07/04/2007"),
            F("Country of citizenship", "Kenya"),
            F("Home address", "12 Example Street\nUnit 4"),
            F("City", "Nairobi"),
            F("Country", "Kenya"),
            F("Email", "chipo. test @example.test"),
            F("Phone number", "0700 000 000", 0.6),
            F("Next of kin (full name)", "Grace Testperson"),
            F("Start year", "2027"),
        ]);

        var d = result.Data;
        d.Personal.FirstName.Should().Be("Chipo");
        d.Personal.MiddleNames.Should().Be("Anne");
        d.Personal.LastName.Should().Be("Testperson");
        d.Personal.BirthDate.Should().Be(new DateOnly(2007, 4, 7), "dates on the form are written day first");
        d.Personal.CitizenshipCountry.Should().Be("Kenya");
        d.Contact.HomeAddress.Should().Be("12 Example Street Unit 4");
        d.Contact.Country.Should().Be("Kenya");
        d.Contact.Email.Should().Be("chipo.test@example.test", "handwriting read with gaps can't be an email");
        d.Contact.Phone.Should().Be("0700 000 000", "phone numbers are left as written; staff add the country code");
        d.Contact.NextOfKinName.Should().Be("Grace Testperson");
        d.Program.StartYear.Should().Be(2027);
        result.Answers.Should().ContainEquivalentOf(new ScannedAnswer("contact.phone", 0.6));
        result.Answers.Select(a => a.Path).Should().NotContain("personal.gender");
    }

    [Fact]
    public void Ticked_boxes_choose_the_option_after_the_tick()
    {
        var result = Map([
            F("Gender", ":unselected: Male :selected: Female"),
            F("Destination country", ":selected: Canada :unselected: Germany"),
            F("Program level", ":unselected: Bachelor's degree :unselected: Diploma :selected: Post Graduate Diploma/Certificate"),
            F("Start term", ":unselected: Winter (Jan-Apr) :unselected: Summer (May-Aug) :selected: Fall (Sep-Dec)"),
        ]);

        result.Data.Personal.Gender.Should().Be(Gender.Female);
        result.Data.Program.DestinationCountry.Should().Be(DestinationCountry.Canada);
        result.Data.Program.ProgramLevel.Should().Be(ProgramLevel.PostGraduateDiplomaOrCertificate);
        result.Data.Program.StartTerm.Should().Be(StartTerm.Fall);
    }

    [Fact]
    public void Nothing_ticked_or_unreadable_answers_are_left_for_staff()
    {
        var result = Map([F("Gender", ":unselected: Male :unselected: Female"), F("Birthdate", "the 31st"), F("Start term", "soon"), F("Shoe size", "42"), F("City", "   ")]);

        result.Data.Personal.Gender.Should().BeNull();
        result.Data.Personal.BirthDate.Should().BeNull();
        result.Data.Program.StartTerm.Should().BeNull();
        result.Answers.Should().BeEmpty();
    }

    [Fact]
    public void Institutions_and_programmes_keep_their_order_and_limits()
    {
        var result = Map([
            F("Institution (University/College) 2", "Second College"),
            F("Institution (University/College) 1", "First University"),
            F("Program choice", "Nursing"),
            F("Program choice", "Midwifery"),
            F("Program choice", "Pharmacy"),
        ]);

        result.Data.Program.Institutions.Should().Equal("First University", "Second College");
        result.Data.Program.ProgramChoices.Should().Equal(["Nursing", "Midwifery"], "the form has room for two choices");
        result.Answers.Select(a => a.Path).Should().Contain(["program.institutions.0", "program.institutions.1", "program.programchoices.1"]);
    }

    [Fact]
    public void A_custom_model_names_fields_by_their_form_path()
    {
        var result = Map([
            F("personal.firstName", "Tendai"),
            F("personal.gender", "Male"),
            F("program.institutions.0", "Example Institute"),
            F("academic.highSchools.0.name", "Example High"),
            F("academic.highSchools.0.started", "01/2019"),
            F("academic.postSecondary.0.credentialAwarded", "Certificate in Testing"),
        ]);

        result.Data.Personal.FirstName.Should().Be("Tendai");
        result.Data.Personal.Gender.Should().Be(Gender.Male);
        result.Data.Program.Institutions.Should().Equal("Example Institute");
        result.Data.Academic.HighSchools.Single().Should().BeEquivalentTo(new HighSchoolEntry { Name = "Example High", Started = "2019-01" });
        result.Data.Academic.PostSecondary.Single().CredentialAwarded.Should().Be("Certificate in Testing");
    }

    [Fact]
    public void School_tables_become_academic_history()
    {
        var highSchools = Table(
            ["Name", "Province, Country", "Attended", "Grade"],
            ["Example Secondary", "Coast, Kenya", "01/21 - 11/24", ":selected: Less than 12 :unselected: 12 or equivalent"],
            ["Sample Academy", "", "2017-01 to 2020-12", "12"],
            ["Third School", "", "", ""]);
        var postSecondary = Table(
            ["Institution", "Province, Country", "Attended", "Credential awarded"],
            ["Example College", "Kenya", "02/2025", ""]);
        var unrelated = Table(["Item", "Amount"], ["Fees", "100"]);

        var result = Map([], highSchools, postSecondary, unrelated);

        result.Data.Academic.HighSchools.Should().BeEquivalentTo(new[]
        {
            new HighSchoolEntry { Name = "Example Secondary", ProvinceCountry = "Coast, Kenya", Started = "2021-01", Completed = "2024-11", Grade = HighSchoolGrade.LessThan12 },
            new HighSchoolEntry { Name = "Sample Academy", Started = "2017-01", Completed = "2020-12", Grade = HighSchoolGrade.TwelveOrEquivalent },
        }, o => o.WithStrictOrdering(), "the form has room for two high schools");
        result.Data.Academic.PostSecondary.Single().Should().BeEquivalentTo(new PostSecondaryEntry { Institution = "Example College", ProvinceCountry = "Kenya", Started = "2025-02" });
        result.Answers.Should().Contain(new ScannedAnswer("academic.highschools.0.grade", null), "table cells carry no confidence");
    }

    [Fact]
    public void The_nichotan_paper_form_as_azure_reads_it()
    {
        // Shapes taken from Azure Document Intelligence reading a test copy of the Nichotan paper form (made-up answers).
        var result = PaperFormMapper.Map(new ScannedDocument(
            [
                F("Male", ":unselected:"), F("Female", ":selected:"),
                F("Birthdate: (dd/mm/yyyy)", "07 / 04 /2007"),
                F("Alternative :", "+254 700 000 002"),
                F("Next of keen contact (Full Name):", "Grace Testperson"),
                F("Next of kin contact email:", "grace.test@example.com"),
                F("Next of kin phone (optional):", "+254 700 000 003"),
                F("Institution (University/College)", "1 ... University of Example\n2 ... Sample. College\n3\n4\n5"),
                F("Program Choice:", "4\n5\n1 Nursing 2 Public.Health"),
                F("Winter (Jan-Apr)", ":unselected:"), F("Fall (Sep-Dec)", ":selected:"),
                F("Bachelor's degree", ":selected:"), F("Diploma", ":unselected:"),
                F("Signature of Applicant", "C. Testperson"),
            ],
            [Table(
                ["Name", "Province, Country", "Date Attended Start (mm/yyyy)", "Date Completed (mm/yyyy)", "Current or Completed Grade"],
                ["Example Secondary School", "Nairobi, Kenya", "01/2021", "11/2024", ":unselected:\n:selected:\n:unselected:\nLess than 12\n12 or equivalent (A level)"],
                ["", "", "", "", ":unselected:\n:unselected:\n:unselected:\nLess than 12\n12 or equivalent (A level)"])],
            ["Year .2027.", "Fall (Sep-Dec)"]), Today);

        var d = result.Data;
        d.Personal.Gender.Should().Be(Gender.Female);
        d.Personal.BirthDate.Should().Be(new DateOnly(2007, 4, 7));
        d.Contact.AlternativePhone.Should().Be("+254 700 000 002");
        d.Contact.NextOfKinName.Should().Be("Grace Testperson");
        d.Contact.NextOfKinEmail.Should().Be("grace.test@example.com");
        d.Contact.NextOfKinPhone.Should().Be("+254 700 000 003");
        d.Program.Institutions.Should().Equal("University of Example", "Sample College");
        d.Program.ProgramChoices.Should().Equal("Nursing", "Public Health");
        d.Program.StartYear.Should().Be(2027, "the year is only in a plain line");
        d.Program.StartTerm.Should().Be(StartTerm.Fall);
        d.Program.ProgramLevel.Should().Be(ProgramLevel.Bachelors);
        d.Academic.HighSchools.Single().Should().BeEquivalentTo(new HighSchoolEntry
        {
            Name = "Example Secondary School", ProvinceCountry = "Nairobi, Kenya", Started = "2021-01", Completed = "2024-11", Grade = HighSchoolGrade.TwelveOrEquivalent,
        });
    }

    [Fact]
    public void A_label_clipped_at_the_edge_still_counts_when_only_one_fits()
    {
        var result = Map([F("ernative", "+254 700 000 002"), F("ame", "Nobody")]);
        result.Data.Contact.AlternativePhone.Should().Be("+254 700 000 002");
        result.Answers.Should().ContainSingle("too short a tail could be anything");
    }

    [Theory]
    [InlineData("17/05/2004", "2004-05-17")]
    [InlineData("17-5-04", "2004-05-17")]
    [InlineData("17.05.95", "1995-05-17")]
    [InlineData("2004-05-17", "2004-05-17")]
    [InlineData("31/02/2004", null)]
    [InlineData("05/17/2004", null)]
    public void Dates_are_read_day_first(string text, string? expected) =>
        PaperFormMapper.DateOf(text, Today).Should().Be(expected is null ? null : DateOnly.Parse(expected));

    [Theory]
    [InlineData("01/25", "2025-01")]
    [InlineData("1/2019", "2019-01")]
    [InlineData("2022-09", "2022-09")]
    [InlineData("15/03/2021", "2021-03")]
    [InlineData("2021-03-15", "2021-03")]
    [InlineData("13/2020", null)]
    public void Months_are_read_as_year_and_month(string text, string? expected) => PaperFormMapper.MonthOf(text, Today).Should().Be(expected);
}
