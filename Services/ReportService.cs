using System.Text;
using LDHub.Data;
using LDHub.Helpers;
using LDHub.Models.ViewModels;
using LDHub.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace LDHub.Services;

/// <summary>Data for the Administrator reports: the IDP report and the list of users.</summary>
public class ReportService : IReportService
{
    private readonly AppDbContext _db;

    public ReportService(AppDbContext db)
    {
        _db = db;
    }

    // ── filter dropdowns ─────────────────────────────────────────
    public async Task<ReportOptions> GetOptionsAsync()
    {
        var regions = await _db.Regions.AsNoTracking().OrderBy(r => r.RegionName).ToListAsync();
        var offices = await _db.Offices.AsNoTracking().OrderBy(o => o.OfficeName).ToListAsync();
        var divisions = await _db.Divisions.AsNoTracking().OrderBy(d => d.DivisionName).ToListAsync();

        return new ReportOptions
        {
            Regions   = regions.Select(r => new SelectOption(r.RegionId, WithCode(r.RegionName, r.RegionCode))).ToList(),
            Offices   = offices.Select(o => new SelectOption(o.OfficeId, WithCode(o.OfficeName, o.OfficeCode))).ToList(),
            Divisions = divisions.Select(d => new SelectOption(d.DivisionId, WithCode(d.DivisionName, d.DivisionCode))).ToList()
        };
    }

    private static string WithCode(string? name, string? code) =>
        string.IsNullOrWhiteSpace(code) ? name ?? "" : $"{name} ({code})";

    // ── IDP report ───────────────────────────────────────────────
    public async Task<(List<IdpRow> Rows, bool Truncated)> GetIdpAsync(IdpFilter f, DateTime today, int rowLimit = ReportLimits.Rows)
    {
        var day = today.Date;
        var tomorrow = day.AddDays(1);

        var q = _db.TrainingParticipants.AsNoTracking()
            .Where(tp => tp.User!.Status == RecordStatus.Active);

        if (f.RegionId.HasValue)   { var v = f.RegionId.Value;   q = q.Where(tp => tp.User!.RegionId == v); }
        if (f.OfficeId.HasValue)   { var v = f.OfficeId.Value;   q = q.Where(tp => tp.User!.OfficeId == v); }
        if (f.DivisionId.HasValue) { var v = f.DivisionId.Value; q = q.Where(tp => tp.User!.DivisionId == v); }

        if (f.Year.HasValue)
        {
            var year = f.Year.Value;
            q = q.Where(tp => tp.Training!.StartDate != null && tp.Training.StartDate.Value.Year == year);
        }

        if (f.StartDate.HasValue)
        {
            var from = f.StartDate.Value.Date;
            q = q.Where(tp => tp.Training!.StartDate >= from);
        }

        if (f.EndDate.HasValue)
        {
            var until = f.EndDate.Value.Date.AddDays(1);
            q = q.Where(tp => tp.Training!.EndDate < until);
        }

        // The status filter matches what the Status column shows
        switch (f.Status)
        {
            case "Completed":
                q = q.Where(tp => tp.CompletionStatus == EnrollmentStatus.Completed);
                break;
            case "Ongoing":
                q = q.Where(tp => tp.CompletionStatus != EnrollmentStatus.Completed
                               && tp.Training!.StartDate < tomorrow && tp.Training.EndDate >= day);
                break;
            case "Upcoming":
                q = q.Where(tp => tp.CompletionStatus != EnrollmentStatus.Completed
                               && tp.Training!.StartDate >= tomorrow);
                break;
            case "Finished":
                q = q.Where(tp => tp.CompletionStatus != EnrollmentStatus.Completed
                               && tp.Training!.EndDate < day);
                break;
        }

        if (!string.IsNullOrWhiteSpace(f.ParticipantName))
        {
            var name = f.ParticipantName.Trim();
            q = q.Where(tp => (tp.User!.FirstName + " " + tp.User.LastName + " " + (tp.User.MiddleName ?? "")).Contains(name));
        }

        if (!string.IsNullOrWhiteSpace(f.Position))
        {
            var position = f.Position.Trim();
            q = q.Where(tp => tp.User!.Position.Contains(position));
        }

        if (!string.IsNullOrWhiteSpace(f.TrainingTitle))
        {
            var title = f.TrainingTitle.Trim();
            q = q.Where(tp => tp.Training!.TrainingTitle.Contains(title));
        }

        switch (f.TargetCompetency)
        {
            case "Basic":        q = q.Where(tp => tp.User!.SalaryGrade >= 0 && tp.User.SalaryGrade <= 9);   break;
            case "Intermediate": q = q.Where(tp => tp.User!.SalaryGrade >= 10 && tp.User.SalaryGrade <= 16); break;
            case "Advanced":     q = q.Where(tp => tp.User!.SalaryGrade >= 17 && tp.User.SalaryGrade <= 23); break;
            case "Superior":     q = q.Where(tp => tp.User!.SalaryGrade >= 24);                              break;
        }

        if (!string.IsNullOrWhiteSpace(f.CompetencyCode))
        {
            var text = f.CompetencyCode.Trim();
            q = q.Where(tp => _db.Competencies.Any(c => c.Id == tp.Training!.CompetencyId
                                                     && (c.CompetencyCode + " : " + c.CompetencyName).Contains(text)));
        }

        var raw = await q
            .OrderBy(tp => tp.User!.LastName)
            .ThenBy(tp => tp.UserId)
            .ThenByDescending(tp => tp.Training!.StartDate)
            .Select(tp => new
            {
                tp.UserId,
                tp.CompletionStatus,
                First = tp.User!.FirstName,
                Middle = tp.User.MiddleName,
                Last = tp.User.LastName,
                tp.User.SalaryGrade,
                tp.User.Position,
                RegionName = tp.User.Region != null ? tp.User.Region.RegionName : null,
                RegionCode = tp.User.Region != null ? tp.User.Region.RegionCode : null,
                OfficeName = tp.User.Office != null ? tp.User.Office.OfficeName : null,
                OfficeCode = tp.User.Office != null ? tp.User.Office.OfficeCode : null,
                DivisionName = tp.User.Division != null ? tp.User.Division.DivisionName : null,
                DivisionCode = tp.User.Division != null ? tp.User.Division.DivisionCode : null,
                Title = tp.Training!.TrainingTitle,
                Hours = tp.Training.TrainingHrs,
                Activity = tp.Training.DevelopmentAct,
                Movs = tp.Training.MOVs,
                Indicator = tp.Training.SuccessIndicator,
                Start = tp.Training.StartDate,
                End = tp.Training.EndDate,
                Competency = _db.Competencies
                    .Where(c => c.Id == tp.Training.CompetencyId)
                    .Select(c => c.CompetencyCode + " : " + c.CompetencyName)
                    .FirstOrDefault()
            })
            .Take(rowLimit + 1)
            .ToListAsync();

        var truncated = raw.Count > rowLimit;

        var rows = raw.Take(rowLimit).Select(r => new IdpRow
        {
            UserId = r.UserId,
            FullName = string.Join(" ", new[] { r.First, r.Middle, r.Last }.Where(s => !string.IsNullOrWhiteSpace(s))),
            SalaryGrade = r.SalaryGrade,
            TargetCompetency = ReportRules.TargetCompetency(r.SalaryGrade),
            Competency = r.Competency ?? "",
            Position = r.Position ?? "",
            Region = WithCode(r.RegionName ?? "N/A", r.RegionCode),
            Office = WithCode(r.OfficeName ?? "N/A", r.OfficeCode),
            Division = WithCode(r.DivisionName ?? "N/A", r.DivisionCode),
            TrainingTitle = r.Title,
            Hours = r.Hours,
            DevelopmentActivity = r.Activity ?? "",
            Movs = r.Movs ?? "",
            SuccessIndicator = r.Indicator ?? "",
            StartDate = r.Start,
            EndDate = r.End,
            Status = ReportRules.TrainingStatus(r.CompletionStatus, r.Start, r.End, day)
        }).ToList();

        return (rows, truncated);
    }

    // ── list of users ────────────────────────────────────────────
    public async Task<UserListResult> GetUsersAsync(UserListFilter f, int rowLimit = ReportLimits.Rows)
    {
        var q = _db.Users.AsNoTracking().AsQueryable();

        if (f.RegionId.HasValue)   { var v = f.RegionId.Value;   q = q.Where(u => u.RegionId == v); }
        if (f.OfficeId.HasValue)   { var v = f.OfficeId.Value;   q = q.Where(u => u.OfficeId == v); }
        if (f.DivisionId.HasValue) { var v = f.DivisionId.Value; q = q.Where(u => u.DivisionId == v); }

        if (!string.IsNullOrWhiteSpace(f.Status))
        {
            var status = f.Status;
            q = q.Where(u => u.Status == status);
        }

        if (f.Type == "Internal") q = q.Where(u => !u.IsExternal);
        if (f.Type == "External") q = q.Where(u => u.IsExternal);

        if (!string.IsNullOrWhiteSpace(f.Role))
        {
            var role = f.Role;
            q = q.Where(u => u.UserRoles.Any(r => r.Role == role));
        }

        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var text = f.Search.Trim();
            q = q.Where(u => (u.FirstName + " " + u.LastName + " " + (u.MiddleName ?? "")).Contains(text)
                          || u.Email.Contains(text)
                          || u.Position.Contains(text));
        }

        var result = new UserListResult
        {
            Total    = await q.CountAsync(),
            Active   = await q.CountAsync(u => u.Status == RecordStatus.Active),
            Inactive = await q.CountAsync(u => u.Status == RecordStatus.Inactive),
            External = await q.CountAsync(u => u.IsExternal)
        };

        var raw = await q
            .OrderBy(u => u.LastName).ThenBy(u => u.FirstName)
            .Select(u => new
            {
                u.UserId,
                u.FirstName,
                u.MiddleName,
                u.LastName,
                u.Email,
                u.ContactNumber,
                u.Position,
                u.Designation,
                u.SalaryGrade,
                RegionName = u.Region != null ? u.Region.RegionName : null,
                RegionCode = u.Region != null ? u.Region.RegionCode : null,
                OfficeName = u.Office != null ? u.Office.OfficeName : null,
                OfficeCode = u.Office != null ? u.Office.OfficeCode : null,
                DivisionName = u.Division != null ? u.Division.DivisionName : null,
                DivisionCode = u.Division != null ? u.Division.DivisionCode : null,
                Roles = u.UserRoles.Select(r => r.Role).ToList(),
                u.IsExternal,
                u.Organization,
                u.Status,
                u.CreatedAt
            })
            .Take(rowLimit + 1)
            .ToListAsync();

        result.Truncated = raw.Count > rowLimit;
        result.Rows = raw.Take(rowLimit).Select(r => new UserListRow
        {
            UserId = r.UserId,
            FullName = string.Join(" ", new[] { r.FirstName, r.MiddleName, r.LastName }.Where(s => !string.IsNullOrWhiteSpace(s))),
            Email = r.Email,
            Contact = r.ContactNumber ?? "",
            Position = r.Position ?? "",
            Designation = r.Designation ?? "",
            SalaryGrade = r.SalaryGrade,
            Region = r.RegionName == null ? "" : WithCode(r.RegionName, r.RegionCode),
            Office = r.OfficeName == null ? "" : WithCode(r.OfficeName, r.OfficeCode),
            Division = r.DivisionName == null ? "" : WithCode(r.DivisionName, r.DivisionCode),
            Roles = string.Join(", ", r.Roles.OrderBy(x => x)),
            IsExternal = r.IsExternal,
            Organization = r.Organization ?? "",
            Status = r.Status,
            Registered = r.CreatedAt
        }).ToList();

        return result;
    }

    // ── CSV (opens in Excel; UTF-8 with a byte-order mark so accents show correctly) ──
    public byte[] BuildIdpCsv(IEnumerable<IdpRow> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", new[]
        {
            "Participant", "SG Level", "Target Competency", "Competency", "Position", "Region", "Office", "Division",
            "Training Title", "Hours", "Development Activity", "MOVs", "Success Indicator", "Start Date", "End Date", "Status"
        }.Select(ReportRules.CsvCell)));

        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(",", new[]
            {
                r.FullName, r.SalaryGrade?.ToString(), r.TargetCompetency, r.Competency, r.Position, r.Region, r.Office, r.Division,
                r.TrainingTitle, r.Hours?.ToString(), r.DevelopmentActivity, r.Movs, r.SuccessIndicator,
                r.StartDate?.ToString("yyyy-MM-dd"), r.EndDate?.ToString("yyyy-MM-dd"), r.Status
            }.Select(ReportRules.CsvCell)));
        }

        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    public byte[] BuildUsersCsv(IEnumerable<UserListRow> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", new[]
        {
            "Name", "Email", "Contact", "Position", "Designation", "SG", "Region", "Office", "Division",
            "Roles", "Type", "Organization", "Status", "Registered"
        }.Select(ReportRules.CsvCell)));

        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(",", new[]
            {
                r.FullName, r.Email, r.Contact, r.Position, r.Designation, r.SalaryGrade?.ToString(), r.Region, r.Office, r.Division,
                r.Roles, r.IsExternal ? "External (SME)" : "Internal", r.Organization, r.Status, r.Registered.ToString("yyyy-MM-dd")
            }.Select(ReportRules.CsvCell)));
        }

        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }
}
