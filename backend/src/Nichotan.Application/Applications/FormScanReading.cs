using System.Globalization;
using System.Text.RegularExpressions;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Nichotan.Application.Common;
using Nichotan.Application.Documents;
using Nichotan.Domain.Applications;
using Nichotan.Domain.Audit;
using Nichotan.Domain.Common;
using Nichotan.Domain.Documents;

namespace Nichotan.Application.Applications;

// Reading a scanned paper form to pre-fill the staff entry page (BR-4.22). The reader only suggests answers: staff check
// every field against the scan before saving, and nothing is saved by reading.

// ─────────────────────────── What a reader returns ───────────────────────────

/// <summary>A label and the text next to it. Confidence runs from 0 to 1; null when the reader gives none.</summary>
public record ScannedField(string Key, string? Value, double? Confidence);

/// <param name="Row">From 0; row 0 is normally the header.</param>
public record ScannedCell(int Row, int Column, string Text);

public record ScannedTable(IReadOnlyList<ScannedCell> Cells);

/// <summary>What a reader found in a scan, in reading order, independent of the reading service used.</summary>
/// <param name="Lines">Every line of text, for answers the reader doesn't pair with their label (e.g. "Year .2027.").</param>
public record ScannedDocument(IReadOnlyList<ScannedField> Fields, IReadOnlyList<ScannedTable> Tables, IReadOnlyList<string>? Lines = null)
{
    public static ScannedDocument Combine(IEnumerable<ScannedDocument> pages)
    {
        var all = pages.ToList();
        return new ScannedDocument(all.SelectMany(p => p.Fields).ToList(), all.SelectMany(p => p.Tables).ToList(), all.SelectMany(p => p.Lines ?? []).ToList());
    }
}

/// <summary>Reads text, labelled fields and tables from a scanned form (Azure Document Intelligence in production).</summary>
public interface IFormScanReader
{
    /// <summary>False when no reading service is configured. The paper form page then works as plain manual entry.</summary>
    bool IsAvailable { get; }

    /// <exception cref="DomainException">The service failed or couldn't read the file.</exception>
    Task<ScannedDocument> ReadAsync(Stream content, string contentType, CancellationToken cancellationToken);
}

/// <summary>Used when no reading service is configured.</summary>
public class NoFormScanReader : IFormScanReader
{
    public bool IsAvailable => false;

    public Task<ScannedDocument> ReadAsync(Stream content, string contentType, CancellationToken cancellationToken) =>
        throw new DomainException("Reading scans isn't set up. Enter the answers by hand.");
}

// ─────────────────────────── Mapping to the form ───────────────────────────

/// <summary>One answer read from the scan. The path is the form field's, in lower case (e.g. "personal.firstname", "academic.highschools.0.name").</summary>
public record ScannedAnswer(string Path, double? Confidence);

/// <param name="Data">The answers read, with everything else empty.</param>
/// <param name="Answers">Which fields were read, and how sure the reader was.</param>
public record FormScanResult(ApplicationFormData Data, IReadOnlyList<ScannedAnswer> Answers);

/// <summary>
/// Turns what a reader found into form answers. Works with labels as printed on the Nichotan paper form (the prebuilt
/// layout model), and with a custom model whose field names are the form paths themselves (e.g. "personal.firstName").
/// Anything it can't place or parse is left out, for staff to enter by hand.
/// </summary>
public static partial class PaperFormMapper
{
    private const int MaxText = 200;

    // Printed labels, normalised to lower-case letters only, and the field each one fills.
    private static readonly Dictionary<string, string> Labels = new()
    {
        ["firstname"] = "personal.firstname",
        ["firstnames"] = "personal.firstname",
        ["givenname"] = "personal.firstname",
        ["givennames"] = "personal.firstname",
        ["middlename"] = "personal.middlenames",
        ["middlenames"] = "personal.middlenames",
        ["middlenamess"] = "personal.middlenames",
        ["lastorfamilyname"] = "personal.lastname",
        ["lastname"] = "personal.lastname",
        ["familyname"] = "personal.lastname",
        ["surname"] = "personal.lastname",
        ["gender"] = "personal.gender",
        ["sex"] = "personal.gender",
        ["birthdate"] = "personal.birthdate",
        ["dateofbirth"] = "personal.birthdate",
        ["countryofcitizenship"] = "personal.citizenshipcountry",
        ["citizenship"] = "personal.citizenshipcountry",
        ["nationality"] = "personal.citizenshipcountry",
        ["homeaddress"] = "contact.homeaddress",
        ["address"] = "contact.homeaddress",
        ["city"] = "contact.city",
        ["country"] = "contact.country",
        ["email"] = "contact.email",
        ["emailaddress"] = "contact.email",
        ["phone"] = "contact.phone",
        ["phonenumber"] = "contact.phone",
        ["cellnumber"] = "contact.phone",
        ["alternativephone"] = "contact.alternativephone",
        ["alternativephonenumber"] = "contact.alternativephone",
        ["alternativenumber"] = "contact.alternativephone",
        ["alternative"] = "contact.alternativephone",
        ["nextofkin"] = "contact.nextofkinname",
        // The Nichotan paper form prints "Next of keen contact (Full Name)", "Next of kin contact email" and "Next of kin phone (optional)".
        ["nextofkeencontactfullname"] = "contact.nextofkinname",
        ["nextofkincontactfullname"] = "contact.nextofkinname",
        ["nextofkincontactemail"] = "contact.nextofkinemail",
        ["nextofkinphoneoptional"] = "contact.nextofkinphone",
        ["year"] = "program.startyear",
        ["nextofkinfullname"] = "contact.nextofkinname",
        ["nextofkinname"] = "contact.nextofkinname",
        ["nextofkinemail"] = "contact.nextofkinemail",
        ["nextofkinphone"] = "contact.nextofkinphone",
        ["nextofkinphonenumber"] = "contact.nextofkinphone",
        ["destinationcountry"] = "program.destinationcountry",
        ["programlevel"] = "program.programlevel",
        ["programmelevel"] = "program.programlevel",
        ["startyear"] = "program.startyear",
        ["startterm"] = "program.startterm",
        ["institution"] = "program.institutions",
        ["institutionuniversitycollege"] = "program.institutions",
        ["universitycollege"] = "program.institutions",
        ["programchoice"] = "program.programchoices",
        ["programmechoice"] = "program.programchoices",
    };

    private const int MaxInstitutions = 5;
    private const int MaxProgramChoices = 2;
    private const int MaxHighSchools = 2;
    private const int MaxPostSecondary = 3;

    /// <param name="today">Used to tell 20xx from 19xx in two-digit years.</param>
    public static FormScanResult Map(ScannedDocument scan, DateOnly today)
    {
        var data = new ApplicationFormData();
        var answers = new Dictionary<string, double?>();
        var lists = new Dictionary<string, SortedDictionary<int, (string Text, double? Confidence)>>();

        foreach (var field in scan.Fields)
        {
            var text = Clean(field.Value);
            if (text.Length == 0) continue;

            // A tick box on its own: the label is the option, the value says whether it's ticked ("Female" → ":selected:").
            if (IsMark(text))
            {
                if (text.Equals(":selected:", StringComparison.OrdinalIgnoreCase) && OptionOf(field.Key) is { } option && !answers.ContainsKey(option.Path)
                    && Set(data, option.Path, option.Text, today))
                {
                    answers[option.Path] = field.Confidence;
                }
                continue;
            }

            var (path, index) = PathOf(field.Key);
            if (path is null) continue;
            if (path is "program.institutions" or "program.programchoices")
            {
                var list = lists.TryGetValue(path, out var l) ? l : lists[path] = [];
                // A printed list can come back as one value: "1 ... First University 2 ... Second College 3 4 5".
                var numbered = Numbered(text);
                if (numbered.Count > 0 && index is null)
                {
                    foreach (var (n, item) in numbered) list.TryAdd(n, (item, field.Confidence));
                    continue;
                }
                var slot = index ?? (list.Count == 0 ? 0 : list.Keys.Max() + 1);
                list.TryAdd(slot, (ListItem(text), field.Confidence));
                continue;
            }
            if (answers.ContainsKey(path)) continue; // The first reading of a label wins; later ones are usually repeats.
            if (Set(data, path, text, today)) answers[path] = field.Confidence;
        }

        // Answers the reader didn't pair with their label, found in the plain lines instead.
        foreach (var line in scan.Lines ?? [])
        {
            if (!answers.ContainsKey("program.startyear") && YearLine().Match(line) is { Success: true } year && Set(data, "program.startyear", year.Groups[1].Value, today))
            {
                answers["program.startyear"] = null;
            }
        }

        Fill(data.Program.Institutions, lists.GetValueOrDefault("program.institutions"), MaxInstitutions, "program.institutions", answers);
        Fill(data.Program.ProgramChoices, lists.GetValueOrDefault("program.programchoices"), MaxProgramChoices, "program.programchoices", answers);

        foreach (var table in scan.Tables) ReadTable(table, data, answers, today);

        return new FormScanResult(data, answers.Select(a => new ScannedAnswer(a.Key, a.Value)).ToList());
    }

    private static void Fill(List<string> target, SortedDictionary<int, (string Text, double? Confidence)>? found, int max, string path, Dictionary<string, double?> answers)
    {
        if (found is null) return;
        foreach (var (_, (text, confidence)) in found.Where(f => f.Key < max).Take(max))
        {
            answers[$"{path}.{target.Count}"] = confidence;
            target.Add(text);
        }
    }

    /// <summary>The field a key fills: a custom model's path (e.g. "academic.highSchools.0.name") or a printed label.</summary>
    private static (string? Path, int? Index) PathOf(string key)
    {
        if (key.Contains('.') && KnownPath().IsMatch(key.Trim().ToLowerInvariant()))
        {
            var path = key.Trim().ToLowerInvariant();
            var list = ListPath().Match(path);
            return list.Success ? (list.Groups[1].Value, int.Parse(list.Groups[2].Value, CultureInfo.InvariantCulture)) : (path, null);
        }

        var letters = new string(key.ToLowerInvariant().Where(char.IsAsciiLetterLower).ToArray());
        letters = DateHint().Replace(letters, string.Empty);
        if (!Labels.TryGetValue(letters, out var labelPath))
        {
            // The start of a label can be lost at the edge of a box ("Alternative" read as "ernative"): accept a clear tail.
            var tails = letters.Length >= 6 ? Labels.Where(l => l.Key.EndsWith(letters, StringComparison.Ordinal)).Select(l => l.Value).Distinct().ToList() : [];
            if (tails.Count != 1) return (null, null);
            labelPath = tails[0];
        }
        var number = Digits().Match(key);
        return number.Success && int.TryParse(number.Value, out var n) && n >= 1 ? (labelPath, n - 1) : (labelPath, null);
    }

    /// <summary>Sets one field from text. Returns false if the text couldn't be read as that field's kind of answer.</summary>
    private static bool Set(ApplicationFormData data, string path, string text, DateOnly today)
    {
        switch (path)
        {
            case "personal.firstname": data.Personal.FirstName = text; return true;
            case "personal.middlenames": data.Personal.MiddleNames = text; return true;
            case "personal.lastname": data.Personal.LastName = text; return true;
            case "personal.citizenshipcountry": data.Personal.CitizenshipCountry = text; return true;
            case "personal.gender": return (data.Personal.Gender = GenderOf(text)) is not null;
            case "personal.birthdate": return (data.Personal.BirthDate = DateOf(text, today)) is not null;
            case "contact.homeaddress": data.Contact.HomeAddress = text; return true;
            case "contact.city": data.Contact.City = text; return true;
            case "contact.country": data.Contact.Country = text; return true;
            case "contact.email": data.Contact.Email = EmailOf(text); return true;
            case "contact.phone": data.Contact.Phone = text; return true;
            case "contact.alternativephone": data.Contact.AlternativePhone = text; return true;
            case "contact.nextofkinname": data.Contact.NextOfKinName = text; return true;
            case "contact.nextofkinemail": data.Contact.NextOfKinEmail = EmailOf(text); return true;
            case "contact.nextofkinphone": data.Contact.NextOfKinPhone = text; return true;
            case "program.destinationcountry": return (data.Program.DestinationCountry = DestinationOf(text)) is not null;
            case "program.programlevel": return (data.Program.ProgramLevel = LevelOf(text)) is not null;
            case "program.startterm": return (data.Program.StartTerm = TermOf(text)) is not null;
            case "program.startyear": return (data.Program.StartYear = YearOf(text)) is not null;
            default: return SetAcademic(data, path, text, today);
        }
    }

    /// <summary>A custom model may name table cells directly, e.g. "academic.highschools.0.name".</summary>
    private static bool SetAcademic(ApplicationFormData data, string path, string text, DateOnly today)
    {
        var m = AcademicPath().Match(path);
        if (!m.Success) return false;
        var index = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        var name = m.Groups[3].Value;
        if (m.Groups[1].Value == "highschools")
        {
            if (index >= MaxHighSchools) return false;
            while (data.Academic.HighSchools.Count <= index) data.Academic.HighSchools.Add(new HighSchoolEntry());
            var h = data.Academic.HighSchools[index];
            switch (name)
            {
                case "name": h.Name = text; return true;
                case "provincecountry": h.ProvinceCountry = text; return true;
                case "started": return (h.Started = MonthOf(text, today)) is not null;
                case "completed": return (h.Completed = MonthOf(text, today)) is not null;
                case "grade": return (h.Grade = GradeOf(text)) is not null;
                default: return false;
            }
        }
        if (index >= MaxPostSecondary) return false;
        while (data.Academic.PostSecondary.Count <= index) data.Academic.PostSecondary.Add(new PostSecondaryEntry());
        var p = data.Academic.PostSecondary[index];
        switch (name)
        {
            case "institution": p.Institution = text; return true;
            case "provincecountry": p.ProvinceCountry = text; return true;
            case "started": return (p.Started = MonthOf(text, today)) is not null;
            case "completed": return (p.Completed = MonthOf(text, today)) is not null;
            case "credentialawarded": p.CredentialAwarded = text; return true;
            case "credentialawardedon": return (p.CredentialAwardedOn = MonthOf(text, today)) is not null;
            default: return false;
        }
    }

    // ─────────────────────────── Tables (schools attended) ───────────────────────────

    private enum Column { Name, ProvinceCountry, Attended, Started, Completed, Grade, Credential, CredentialOn }

    private static void ReadTable(ScannedTable table, ApplicationFormData data, Dictionary<string, double?> answers, DateOnly today)
    {
        if (table.Cells.Count == 0) return;
        var headerRow = table.Cells.Min(c => c.Row);
        var columns = new Dictionary<int, Column>();
        foreach (var cell in table.Cells.Where(c => c.Row == headerRow))
        {
            if (ColumnOf(cell.Text) is { } column) columns.TryAdd(cell.Column, column);
        }
        // The high-school table has a grade column, the post-secondary one a credential column. Anything else isn't ours.
        var highSchool = columns.ContainsValue(Column.Grade);
        var postSecondary = columns.ContainsValue(Column.Credential);
        if (highSchool == postSecondary || !columns.ContainsValue(Column.Name)) return;

        foreach (var row in table.Cells.Where(c => c.Row > headerRow).GroupBy(c => c.Row).OrderBy(g => g.Key))
        {
            string? RawCell(Column column) => row.FirstOrDefault(c => columns.TryGetValue(c.Column, out var k) && k == column)?.Text;
            string CellText(Column column) => Clean(RawCell(column));
            var name = CellText(Column.Name);
            if (name.Length == 0) continue;

            var (started, completed) = (MonthOf(CellText(Column.Started), today), MonthOf(CellText(Column.Completed), today));
            var attended = Months(CellText(Column.Attended), today);
            started ??= attended.ElementAtOrDefault(0);
            completed ??= attended.ElementAtOrDefault(1);

            if (highSchool)
            {
                if (data.Academic.HighSchools.Count >= MaxHighSchools) break;
                var entry = new HighSchoolEntry { Name = name, ProvinceCountry = NullIfEmpty(CellText(Column.ProvinceCountry)), Started = started, Completed = completed, Grade = GradeOf(RawCell(Column.Grade) ?? string.Empty) };
                Record($"academic.highschools.{data.Academic.HighSchools.Count}", entry.ProvinceCountry, entry.Started, entry.Completed, entry.Grade?.ToString(), answers);
                data.Academic.HighSchools.Add(entry);
            }
            else
            {
                if (data.Academic.PostSecondary.Count >= MaxPostSecondary) break;
                var entry = new PostSecondaryEntry
                {
                    Institution = name, ProvinceCountry = NullIfEmpty(CellText(Column.ProvinceCountry)), Started = started, Completed = completed,
                    CredentialAwarded = NullIfEmpty(CellText(Column.Credential)), CredentialAwardedOn = MonthOf(CellText(Column.CredentialOn), today),
                };
                var p = $"academic.postsecondary.{data.Academic.PostSecondary.Count}";
                answers[$"{p}.institution"] = null;
                if (entry.ProvinceCountry is not null) answers[$"{p}.provincecountry"] = null;
                if (entry.Started is not null) answers[$"{p}.started"] = null;
                if (entry.Completed is not null) answers[$"{p}.completed"] = null;
                if (entry.CredentialAwarded is not null) answers[$"{p}.credentialawarded"] = null;
                if (entry.CredentialAwardedOn is not null) answers[$"{p}.credentialawardedon"] = null;
                data.Academic.PostSecondary.Add(entry);
            }
        }
    }

    // Table cells carry no confidence of their own.
    private static void Record(string prefix, string? province, string? started, string? completed, string? grade, Dictionary<string, double?> answers)
    {
        answers[$"{prefix}.name"] = null;
        if (province is not null) answers[$"{prefix}.provincecountry"] = null;
        if (started is not null) answers[$"{prefix}.started"] = null;
        if (completed is not null) answers[$"{prefix}.completed"] = null;
        if (grade is not null) answers[$"{prefix}.grade"] = null;
    }

    private static Column? ColumnOf(string header)
    {
        var h = new string(header.ToLowerInvariant().Where(char.IsAsciiLetterLower).ToArray());
        if (h.Length == 0) return null;
        if (h.Contains("province") || h.Contains("country")) return Column.ProvinceCountry;
        if (h.Contains("grade")) return Column.Grade;
        if (h.Contains("credential") && (h.Contains("date") || h.EndsWith("on"))) return Column.CredentialOn;
        if (h.Contains("credential") || h.Contains("qualification")) return Column.Credential;
        if (h.Contains("attended") || h.Contains("dates")) return Column.Attended;
        if (h.Contains("start") || h == "from") return Column.Started;
        if (h.Contains("complet") || h.Contains("end") || h == "to") return Column.Completed;
        if (h.Contains("name") || h.Contains("school") || h.Contains("institution")) return Column.Name;
        return null;
    }

    // ─────────────────────────── Reading single answers ───────────────────────────

    /// <summary>Trims, joins lines and caps the length. Checkbox marks stay in, for the choice readers.</summary>
    private static string Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var joined = LeadingPunctuation().Replace(Whitespace().Replace(text, " "), string.Empty).Trim().TrimEnd('-', '_').Trim();
        return joined.Length > MaxText ? joined[..MaxText] : joined;
    }

    private static string? NullIfEmpty(string text) => text.Length == 0 ? null : text;

    private static bool IsMark(string text) => text.Equals(":selected:", StringComparison.OrdinalIgnoreCase) || text.Equals(":unselected:", StringComparison.OrdinalIgnoreCase);

    /// <summary>The field and answer a ticked box's own label stands for, e.g. "Fall (Sep-Dec)" → the start term.</summary>
    private static (string Path, string Text)? OptionOf(string label)
    {
        var w = Words(label).Trim();
        if (w is "male" or "female") return ("personal.gender", w);
        if (TermOf(label) is not null) return ("program.startterm", label);
        if (LevelOf(label) is not null) return ("program.programlevel", label);
        if (DestinationOf(label) is not null && w.Split(' ').Length == 1) return ("program.destinationcountry", label);
        return null;
    }

    /// <summary>Items of a numbered list, by position from 0: "1 ... First University 2 Second College 3" gives 0 and 1.</summary>
    private static List<(int Index, string Text)> Numbered(string text)
    {
        var marks = ListNumber().Matches(text);
        var items = new List<(int, string)>();
        for (var i = 0; i < marks.Count; i++)
        {
            var start = marks[i].Index + marks[i].Length;
            var end = i + 1 < marks.Count ? marks[i + 1].Index : text.Length;
            var item = ListItem(text[start..end]);
            if (item.Length > 0) items.Add((int.Parse(marks[i].Groups[1].Value, CultureInfo.InvariantCulture) - 1, item));
        }
        // Text before the first number isn't an item; without numbers, it's not a numbered list.
        return marks.Count > 0 && marks[0].Index < 3 || items.Count > 1 ? items : [];
    }

    /// <summary>An item with the dotted fill-in line removed: "... Sample. College ....." → "Sample College".</summary>
    private static string ListItem(string text) => Whitespace().Replace(Leader().Replace(text, " "), " ").Trim(' ', '.', '…', '-', '_');

    /// <summary>
    /// For a set of checkboxes the reader gives ":selected: Male :unselected: Female": the option after the ticked box.
    /// In a table cell the boxes can come first and the options after (":unselected: :selected: Less than 12 12 or equivalent"):
    /// then the nth box goes with the nth option. Without marks, the whole text.
    /// </summary>
    private static string ChosenText(string text)
    {
        if (!text.Contains(":selected:", StringComparison.OrdinalIgnoreCase))
        {
            // Boxes but none ticked: no answer, whatever the printed options say.
            return text.Contains(":unselected:", StringComparison.OrdinalIgnoreCase) ? string.Empty : text;
        }
        var parts = SelectionMark().Split(text);
        // Split keeps the marks: [before, mark, option, mark, option, ...].
        var between = Enumerable.Range(1, parts.Length / 2).Select(i => parts[2 * i]).ToList();
        if (between.Count > 1 && between.Take(between.Count - 1).All(string.IsNullOrWhiteSpace))
        {
            // All the boxes first, then the options, one per line.
            var options = between[^1].Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var ticked = Enumerable.Range(0, between.Count).FirstOrDefault(i => parts[2 * i + 1].Equals(":selected:", StringComparison.OrdinalIgnoreCase), -1);
            return ticked >= 0 && ticked < options.Length ? options[ticked] : string.Empty;
        }
        for (var i = 1; i + 1 < parts.Length; i += 2)
        {
            if (parts[i].Equals(":selected:", StringComparison.OrdinalIgnoreCase)) return parts[i + 1].Trim();
        }
        return string.Empty;
    }

    private static string Words(string text) => " " + new string(ChosenText(text).ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : ' ').ToArray()) + " ";

    private static Gender? GenderOf(string text)
    {
        var w = Words(text);
        if (w.Contains(" female ") || w.Trim() == "f") return Gender.Female;
        if (w.Contains(" male ") || w.Trim() == "m") return Gender.Male;
        return null;
    }

    private static DestinationCountry? DestinationOf(string text)
    {
        var w = Words(text);
        if (w.Contains(" canada ")) return DestinationCountry.Canada;
        if (w.Contains(" germany ") || w.Contains(" deutschland ")) return DestinationCountry.Germany;
        return null;
    }

    private static ProgramLevel? LevelOf(string text)
    {
        var w = Words(text);
        if (w.Contains("post grad") || w.Contains("postgrad")) return ProgramLevel.PostGraduateDiplomaOrCertificate;
        if (w.Contains("master") || w.Contains("graduate degree")) return ProgramLevel.Masters;
        if (w.Contains("bachelor")) return ProgramLevel.Bachelors;
        if (w.Contains("high school") || w.Contains("secondary")) return ProgramLevel.HighSchool;
        if (w.Contains("diploma")) return ProgramLevel.Diploma;
        if (w.Contains("certificate")) return ProgramLevel.Certificate;
        return null;
    }

    private static StartTerm? TermOf(string text)
    {
        var w = Words(text);
        if (w.Contains(" winter ") || w.Contains(" jan")) return StartTerm.Winter;
        if (w.Contains(" summer ") || w.Contains(" may")) return StartTerm.Summer;
        if (w.Contains(" fall ") || w.Contains(" autumn ") || w.Contains(" sep")) return StartTerm.Fall;
        return null;
    }

    private static HighSchoolGrade? GradeOf(string text)
    {
        var w = Words(text);
        if (w.Contains("less than") || text.Contains('<') || w.Contains(" below ")) return HighSchoolGrade.LessThan12;
        if (w.Contains(" 12 ") || w.Contains("equivalent")) return HighSchoolGrade.TwelveOrEquivalent;
        return null;
    }

    private static int? YearOf(string text) => FourDigitYear().Match(text) is { Success: true } m ? int.Parse(m.Value, CultureInfo.InvariantCulture) : null;

    private static string EmailOf(string text) => text.Replace(" ", string.Empty);

    /// <summary>Day first, as printed on the form ("dd/mm/yyyy"), or ISO. Two-digit years count back from today.</summary>
    public static DateOnly? DateOf(string text, DateOnly today)
    {
        var iso = IsoDate().Match(text);
        if (iso.Success) return Valid(int.Parse(iso.Groups[1].Value), int.Parse(iso.Groups[2].Value), int.Parse(iso.Groups[3].Value));
        var m = DayFirstDate().Match(text);
        if (!m.Success) return null;
        return Valid(FullYear(m.Groups[3].Value, today), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[1].Value));

        static DateOnly? Valid(int y, int mo, int d) => mo is >= 1 and <= 12 && d >= 1 && d <= DateTime.DaysInMonth(Math.Clamp(y, 1, 9999), mo) && y is >= 1900 and <= 2100 ? new DateOnly(y, mo, d) : null;
    }

    /// <summary>A month as "yyyy-MM", from "mm/yy", "mm/yyyy", "yyyy-mm" or a full date.</summary>
    public static string? MonthOf(string text, DateOnly today) => Months(text, today).FirstOrDefault();

    /// <summary>Every month mentioned, in order (an "Attended" cell holds two: from and to).</summary>
    private static List<string> Months(string text, DateOnly today)
    {
        var found = new List<string>();
        foreach (Match m in MonthPattern().Matches(text))
        {
            int year, month;
            if (m.Groups["iy"].Success) (year, month) = (int.Parse(m.Groups["iy"].Value), int.Parse(m.Groups["im"].Value));
            else (year, month) = (FullYear(m.Groups["y"].Value, today), int.Parse(m.Groups["m"].Value));
            if (month is >= 1 and <= 12 && year is >= 1900 and <= 2100) found.Add($"{year:D4}-{month:D2}");
        }
        return found;
    }

    /// <summary>"08" → 2008 and "95" → 1995, taking the latest year not more than 10 years after today.</summary>
    private static int FullYear(string digits, DateOnly today)
    {
        var y = int.Parse(digits, CultureInfo.InvariantCulture);
        if (digits.Length != 2) return y;
        var century = today.Year / 100 * 100;
        return century + y > today.Year + 10 ? century - 100 + y : century + y;
    }

    [GeneratedRegex(@"^(personal|contact|program|academic)\.[a-z0-9.]+$")]
    private static partial Regex KnownPath();

    [GeneratedRegex(@"^(program\.institutions|program\.programchoices)\.(\d+)$")]
    private static partial Regex ListPath();

    [GeneratedRegex(@"^academic\.(highschools|postsecondary)\.(\d+)\.([a-z]+)$")]
    private static partial Regex AcademicPath();

    [GeneratedRegex("(ddmmyyyy|ddmmyy|mmyyyy|yyyy)$")]
    private static partial Regex DateHint();

    [GeneratedRegex(@"\d+")]
    private static partial Regex Digits();

    // A list number standing on its own: "1", "2 ...", not the digits inside a name or year.
    [GeneratedRegex(@"(?<![\w/.-])([1-5])(?![\w/-])\.?")]
    private static partial Regex ListNumber();

    [GeneratedRegex(@"[.…]+")]
    private static partial Regex Leader();

    [GeneratedRegex(@"^\s*year\b\W*((?:19|20)\d{2})\b", RegexOptions.IgnoreCase)]
    private static partial Regex YearLine();

    // A stray ":" or "-" after the label, but not the start of a checkbox mark.
    [GeneratedRegex(@"^(?!\s*:(?:un)?selected:)[\s:\-_]+", RegexOptions.IgnoreCase)]
    private static partial Regex LeadingPunctuation();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex("(:selected:|:unselected:)", RegexOptions.IgnoreCase)]
    private static partial Regex SelectionMark();

    [GeneratedRegex(@"\b(19|20)\d{2}\b")]
    private static partial Regex FourDigitYear();

    [GeneratedRegex(@"\b(\d{4})[-/.](\d{1,2})[-/.](\d{1,2})\b")]
    private static partial Regex IsoDate();

    [GeneratedRegex(@"\b(\d{1,2})\s*[-/.]\s*(\d{1,2})\s*[-/.]\s*(\d{4}|\d{2})\b")]
    private static partial Regex DayFirstDate();

    // "2025-01" (or a full ISO date), or "01/25" / "1/2025" (with an optional day in front, which is ignored).
    [GeneratedRegex(@"\b(?:(?<iy>(?:19|20)\d{2})[-/.](?<im>\d{1,2})(?:[-/.]\d{1,2})?(?!\d)|(?:\d{1,2}[-/.])?(?<m>\d{1,2})[-/.](?<y>\d{4}|\d{2})(?!\d))")]
    private static partial Regex MonthPattern();
}

// ─────────────────────────── Endpoints ───────────────────────────

public record FormScanReadingResult(bool Available);

/// <summary>Whether the paper form page can offer "Read the scan".</summary>
public record GetFormScanReadingQuery : IQuery<FormScanReadingResult>;

public class GetFormScanReadingHandler(ICurrentUser current, IFormScanReader reader) : IQueryHandler<GetFormScanReadingQuery, FormScanReadingResult>
{
    public ValueTask<FormScanReadingResult> Handle(GetFormScanReadingQuery query, CancellationToken cancellationToken)
    {
        current.RequireAny(Guard.CaseWorkers);
        return ValueTask.FromResult(new FormScanReadingResult(reader.IsAvailable));
    }
}

/// <summary>Reads an uploaded scan of a paper application form and suggests answers. Saves nothing but the audit entry.</summary>
public record ReadPaperFormScanCommand(Guid DocumentId) : ICommand<FormScanResult>;

public class ReadPaperFormScanHandler(IAppDbContext db, ICurrentUser current, IAuditLog audit, IClock clock, IObjectStorage storage, IFormScanReader reader)
    : ICommandHandler<ReadPaperFormScanCommand, FormScanResult>
{
    // Formats the reading service accepts.
    private static readonly HashSet<string> Readable = new(StringComparer.OrdinalIgnoreCase) { "application/pdf", "image/jpeg", "image/png", "image/tiff", "image/bmp", "image/heif" };

    private const int MaxFiles = 10;

    public async ValueTask<FormScanResult> Handle(ReadPaperFormScanCommand command, CancellationToken cancellationToken)
    {
        current.RequireAny(Guard.CaseWorkers);
        if (!reader.IsAvailable) throw new DomainException("Reading scans isn't set up. Enter the answers by hand.");

        var document = await (from d in db.CandidateDocuments.AsNoTracking()
                              join t in db.DocumentTypes.AsNoTracking() on d.DocumentTypeId equals t.Id
                              where d.Id == command.DocumentId && t.Purpose == DocumentPurpose.PaperApplicationForm
                              select d).FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Scan not found.");

        var files = DocumentFiles.Live(await db.DocumentVersions.AsNoTracking().Where(v => v.DocumentId == document.Id).ToListAsync(cancellationToken));
        if (files.Count == 0) throw new DomainException("The scan has no files.");
        if (files.Count > MaxFiles) throw new DomainException($"The scan has more than {MaxFiles} files. Read it by hand.");
        if (files.FirstOrDefault(f => !Readable.Contains(f.ContentType)) is { } unreadable)
        {
            throw new DomainException($"{unreadable.FileName} can't be read automatically. Use a PDF, JPEG or PNG scan.");
        }

        // Recorded before reading: the scan goes to the reading service even if reading then fails.
        audit.Add(AuditAction.ApplicationFormScanRead, entityType: nameof(CandidateDocument), entityId: document.Id.ToString(), details: new { candidate = document.CandidateId, files = files.Count });
        await db.SaveChangesAsync(cancellationToken);

        var pages = new List<ScannedDocument>();
        foreach (var file in files)
        {
            await using var content = await storage.GetAsync(file.StorageKey, cancellationToken);
            pages.Add(await reader.ReadAsync(content, file.ContentType, cancellationToken));
        }
        return PaperFormMapper.Map(ScannedDocument.Combine(pages), DateOnly.FromDateTime(clock.UtcNow));
    }
}
