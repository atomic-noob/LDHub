using System.ComponentModel.DataAnnotations;

namespace LDHub.Models.ViewModels;

public record SelectOption(int Value, string Text);

public class ReportOptions
{
    public List<SelectOption> Regions { get; set; } = new();
    public List<SelectOption> Offices { get; set; } = new();
    public List<SelectOption> Divisions { get; set; } = new();
}

// ── IDP report ───────────────────────────────────────────────────
public class IdpFilter
{
    public int? RegionId { get; set; }
    public int? OfficeId { get; set; }
    public int? DivisionId { get; set; }
    public int? Year { get; set; }
    [DataType(DataType.Date)] public DateTime? StartDate { get; set; }
    [DataType(DataType.Date)] public DateTime? EndDate { get; set; }
    public string? Status { get; set; }              // Completed, Ongoing, Upcoming, Finished
    public string? ParticipantName { get; set; }
    public string? Position { get; set; }
    public string? TrainingTitle { get; set; }
    public string? TargetCompetency { get; set; }    // Basic, Intermediate, Advanced, Superior
    public string? CompetencyCode { get; set; }      // part of the competency code or name
}

public class IdpRow
{
    public int UserId { get; set; }
    public string FullName { get; set; } = "";
    public int? SalaryGrade { get; set; }
    public string TargetCompetency { get; set; } = "";
    public string Competency { get; set; } = "";
    public string Position { get; set; } = "";
    public string Region { get; set; } = "";
    public string Office { get; set; } = "";
    public string Division { get; set; } = "";
    public string TrainingTitle { get; set; } = "";
    public int? Hours { get; set; }
    public string DevelopmentActivity { get; set; } = "";
    public string Movs { get; set; } = "";
    public string SuccessIndicator { get; set; } = "";
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string Status { get; set; } = "";
}

public class IdpReportViewModel
{
    public IdpFilter Filter { get; set; } = new();
    public List<IdpRow> Rows { get; set; } = new();
    public bool Truncated { get; set; }
    public int RowLimit { get; set; }
    public ReportOptions Options { get; set; } = new();
}

// ── List of users ────────────────────────────────────────────────
public class UserListFilter
{
    public int? RegionId { get; set; }
    public int? OfficeId { get; set; }
    public int? DivisionId { get; set; }
    public string? Role { get; set; }
    public string? Status { get; set; }              // Active, Inactive
    public string? Type { get; set; }                // Internal, External
    public string? Search { get; set; }              // name, email or position
}

public class UserListRow
{
    public int UserId { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Contact { get; set; } = "";
    public string Position { get; set; } = "";
    public string Designation { get; set; } = "";
    public int? SalaryGrade { get; set; }
    public string Region { get; set; } = "";
    public string Office { get; set; } = "";
    public string Division { get; set; } = "";
    public string Roles { get; set; } = "";
    public bool IsExternal { get; set; }
    public string Organization { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTime Registered { get; set; }
}

public class UserListResult
{
    public List<UserListRow> Rows { get; set; } = new();
    public int Total { get; set; }
    public int Active { get; set; }
    public int Inactive { get; set; }
    public int External { get; set; }
    public bool Truncated { get; set; }
}

public class UserListReportViewModel
{
    public UserListFilter Filter { get; set; } = new();
    public UserListResult Result { get; set; } = new();
    public int RowLimit { get; set; }
    public ReportOptions Options { get; set; } = new();
}
