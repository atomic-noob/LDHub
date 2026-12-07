using LDHub.Helpers;

namespace LDHub.Tests;

public class ReportRulesTests
{
    [Theory]
    [InlineData(0, "Basic")]
    [InlineData(9, "Basic")]
    [InlineData(10, "Intermediate")]
    [InlineData(16, "Intermediate")]
    [InlineData(17, "Advanced")]
    [InlineData(23, "Advanced")]
    [InlineData(24, "Superior")]
    [InlineData(30, "Superior")]
    [InlineData(-1, "N/A")]
    public void Target_competency_follows_the_salary_grade(int grade, string expected)
    {
        Assert.Equal(expected, ReportRules.TargetCompetency(grade));
    }

    [Fact]
    public void A_missing_salary_grade_is_not_applicable()
    {
        Assert.Equal("N/A", ReportRules.TargetCompetency(null));
    }

    private static readonly DateTime Today = new(2026, 6, 15);

    [Fact]
    public void A_completed_enrollment_always_shows_completed()
    {
        Assert.Equal("Completed",
            ReportRules.TrainingStatus("Completed", new DateTime(2026, 7, 1), new DateTime(2026, 7, 3), Today));
    }

    [Theory]
    [InlineData("2026-06-14", "2026-06-16", "Ongoing")]
    [InlineData("2026-06-15", "2026-06-15", "Ongoing")]     // one-day training happening today
    [InlineData("2026-06-10", "2026-06-15", "Ongoing")]     // last day is today
    [InlineData("2026-07-01", "2026-07-03", "Upcoming")]
    [InlineData("2026-05-10", "2026-05-20", "Finished")]
    public void Status_comes_from_the_dates_when_not_completed(string start, string end, string expected)
    {
        Assert.Equal(expected,
            ReportRules.TrainingStatus("Enrolled", DateTime.Parse(start), DateTime.Parse(end), Today));
    }

    [Fact]
    public void A_training_with_no_dates_counts_as_finished()
    {
        Assert.Equal("Finished", ReportRules.TrainingStatus("Enrolled", null, null, Today));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("Plain text", "\"Plain text\"")]
    [InlineData("He said \"hi\"", "\"He said \"\"hi\"\"\"")]
    [InlineData("line one\nline two", "\"line one line two\"")]
    public void Csv_cells_are_quoted_and_cleaned(string? value, string expected)
    {
        Assert.Equal(expected, ReportRules.CsvCell(value));
    }

    [Theory]
    [InlineData("=SUM(A1:A9)")]
    [InlineData("+1234")]
    [InlineData("-5")]
    [InlineData("@cmd")]
    public void Csv_cells_that_look_like_formulas_are_made_harmless(string value)
    {
        Assert.Equal("\"'" + value + "\"", ReportRules.CsvCell(value));
    }
}
