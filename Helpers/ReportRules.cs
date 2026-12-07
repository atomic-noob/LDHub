namespace LDHub.Helpers;

/// <summary>Small rules shared by the Administrator reports.</summary>
public static class ReportRules
{
    /// <summary>Target competency level from the salary grade: Basic 0-9, Intermediate 10-16, Advanced 17-23, Superior 24+.</summary>
    public static string TargetCompetency(int? salaryGrade) => salaryGrade switch
    {
        null   => "N/A",
        >= 24  => "Superior",
        >= 17  => "Advanced",
        >= 10  => "Intermediate",
        >= 0   => "Basic",
        _      => "N/A"
    };

    /// <summary>Completed, Ongoing, Upcoming or Finished, as the IDP shows it.</summary>
    public static string TrainingStatus(string? completionStatus, DateTime? start, DateTime? end, DateTime today)
    {
        if (completionStatus == EnrollmentStatus.Completed) return "Completed";

        var day = today.Date;
        if (start.HasValue && end.HasValue && start.Value.Date <= day && day <= end.Value.Date) return "Ongoing";
        if (start.HasValue && start.Value.Date > day) return "Upcoming";
        return "Finished";
    }

    /// <summary>
    /// One CSV cell. Text that starts like a spreadsheet formula (=, +, -, @) gets a leading quote
    /// so Excel shows it as text instead of running it.
    /// </summary>
    public static string CsvCell(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";

        var text = value.Replace("\r", " ").Replace("\n", " ");
        if (text[0] is '=' or '+' or '-' or '@' or '\t') text = "'" + text;

        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
}
