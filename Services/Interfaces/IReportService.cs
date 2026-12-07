using LDHub.Models.ViewModels;

namespace LDHub.Services.Interfaces;

public interface IReportService
{
    /// <summary>Dropdown lists (regions, offices, divisions) for the report filters.</summary>
    Task<ReportOptions> GetOptionsAsync();

    /// <summary>One row per participant and training. Only active users. Returns at most rowLimit rows.</summary>
    Task<(List<IdpRow> Rows, bool Truncated)> GetIdpAsync(IdpFilter filter, DateTime today, int rowLimit = ReportLimits.Rows);

    Task<UserListResult> GetUsersAsync(UserListFilter filter, int rowLimit = ReportLimits.Rows);

    byte[] BuildIdpCsv(IEnumerable<IdpRow> rows);
    byte[] BuildUsersCsv(IEnumerable<UserListRow> rows);
}

public static class ReportLimits
{
    public const int Rows = 5000;
}
