using LDHub.Data;
using LDHub.Helpers;
using LDHub.Models;
using LDHub.Models.ViewModels;
using LDHub.Services;
using Microsoft.EntityFrameworkCore;

namespace LDHub.Tests;

public class ReportServiceTests
{
    private static readonly DateTime Today = new(2026, 6, 15);

    // Region 1 has office 1 and division 1; region 2 has office 2.
    //   Ana Cruz  SG 8  region 1   Active     Ben Reyes SG 12 region 2 Active
    //   Cid Lopez SG 20 region 1   Active     Dan Tan   SG 26 region 1 INACTIVE
    // Trainings: 1 finished (May 2026), 2 ongoing, 3 upcoming, 4 old (2025)
    private static AppDbContext Seed()
    {
        var db = TestDb.Create();

        db.Regions.Add(new Region { RegionId = 1, RegionName = "Region 1", RegionCode = "R1" });
        db.Regions.Add(new Region { RegionId = 2, RegionName = "Region 2", RegionCode = null });
        db.Offices.Add(new Office { OfficeId = 1, OfficeName = "Office 1", OfficeCode = "O1", RegionId = 1 });
        db.Offices.Add(new Office { OfficeId = 2, OfficeName = "Office 2", RegionId = 2 });
        db.Divisions.Add(new Division { DivisionId = 1, DivisionName = "Division 1", DivisionCode = "D1", OfficeId = 1 });
        db.Competencies.Add(new Competency { Id = 1, CompetencyCode = "C-01", CompetencyName = "Communication", CompetencyTitle = "t" });

        User U(int id, string first, string last, int sg, int region, string status = "Active")
        {
            var u = TestDb.NewUser(id, regionId: region);
            u.FirstName = first; u.LastName = last; u.SalaryGrade = sg; u.Status = status;
            u.Position = "Planner"; u.OfficeId = region == 1 ? 1 : 2;
            if (region == 1) u.DivisionId = 1;
            return u;
        }
        db.Users.Add(U(1, "Ana", "Cruz", 8, 1));
        db.Users.Add(U(2, "Ben", "Reyes", 12, 2));
        db.Users.Add(U(3, "Cid", "Lopez", 20, 1));
        db.Users.Add(U(4, "Dan", "Tan", 26, 1, status: "Inactive"));

        Training T(int id, string title, DateTime start, DateTime end, int? competency = null)
        {
            var t = TestDb.NewTraining(id);
            t.TrainingTitle = title; t.StartDate = start; t.EndDate = end;
            t.TrainingHrs = 8; t.DevelopmentAct = "Workshop"; t.MOVs = "Certificate"; t.SuccessIndicator = "Passed";
            t.CompetencyId = competency;
            return t;
        }
        db.Trainings.Add(T(1, "Writing Skills", new DateTime(2026, 5, 10), new DateTime(2026, 5, 20), competency: 1));
        db.Trainings.Add(T(2, "Leadership", new DateTime(2026, 6, 14), new DateTime(2026, 6, 16)));
        db.Trainings.Add(T(3, "Planning", new DateTime(2026, 7, 1), new DateTime(2026, 7, 3)));
        db.Trainings.Add(T(4, "Old Training", new DateTime(2025, 3, 1), new DateTime(2025, 3, 5)));

        void P(int trainingId, int userId, string status) =>
            db.TrainingParticipants.Add(new TrainingParticipant { TrainingId = trainingId, UserId = userId, CompletionStatus = status });
        P(1, 1, EnrollmentStatus.Completed);   // Ana  finished + completed
        P(2, 1, EnrollmentStatus.Enrolled);    // Ana  ongoing
        P(2, 2, EnrollmentStatus.Enrolled);    // Ben  ongoing
        P(3, 3, EnrollmentStatus.Enrolled);    // Cid  upcoming
        P(1, 3, EnrollmentStatus.Enrolled);    // Cid  finished, not completed
        P(1, 4, EnrollmentStatus.Completed);   // Dan  (inactive: must not appear)
        P(4, 2, EnrollmentStatus.Completed);   // Ben  old 2025 training

        db.SaveChanges();
        return db;
    }

    private static async Task<List<IdpRow>> Idp(AppDbContext db, IdpFilter? f = null) =>
        (await new ReportService(db).GetIdpAsync(f ?? new IdpFilter(), Today)).Rows;

    private static string[] Keys(IEnumerable<IdpRow> rows) =>
        rows.Select(r => $"{r.FullName.Split(' ').Last()}:{r.TrainingTitle}").ToArray();

    // ── IDP report ───────────────────────────────────────────────
    [Fact]
    public async Task Inactive_users_never_appear()
    {
        using var db = Seed();

        var rows = await Idp(db);

        Assert.DoesNotContain(rows, r => r.UserId == 4);
        Assert.Equal(6, rows.Count);
    }

    [Fact]
    public async Task Rows_are_ordered_by_last_name_then_newest_training_first()
    {
        using var db = Seed();

        var rows = await Idp(db);

        Assert.Equal(new[]
        {
            "Cruz:Leadership", "Cruz:Writing Skills",   // Ana, newest first
            "Lopez:Planning", "Lopez:Writing Skills",   // Cid
            "Reyes:Leadership", "Reyes:Old Training"    // Ben
        }, Keys(rows));
    }

    [Fact]
    public async Task A_row_carries_the_training_details_and_competency()
    {
        using var db = Seed();

        var row = (await Idp(db, new IdpFilter { TrainingTitle = "Writing", ParticipantName = "Ana" })).Single();

        Assert.Equal("Ana Cruz", row.FullName);
        Assert.Equal(8, row.SalaryGrade);
        Assert.Equal("Basic", row.TargetCompetency);
        Assert.Equal("C-01 : Communication", row.Competency);
        Assert.Equal("Region 1 (R1)", row.Region);
        Assert.Equal("Office 1 (O1)", row.Office);
        Assert.Equal("Division 1 (D1)", row.Division);
        Assert.Equal(8, row.Hours);
        Assert.Equal("Workshop", row.DevelopmentActivity);
        Assert.Equal("Certificate", row.Movs);
        Assert.Equal("Passed", row.SuccessIndicator);
        Assert.Equal("Completed", row.Status);
    }

    [Fact]
    public async Task A_missing_division_shows_not_applicable()
    {
        using var db = Seed();

        var row = (await Idp(db, new IdpFilter { ParticipantName = "Ben", TrainingTitle = "Leadership" })).Single();

        Assert.Equal("N/A", row.Division);
        Assert.Equal("Region 2", row.Region);        // no code, so no brackets
    }

    [Fact]
    public async Task The_region_filter_keeps_only_that_region()
    {
        using var db = Seed();

        var rows = await Idp(db, new IdpFilter { RegionId = 2 });

        Assert.All(rows, r => Assert.Equal("Reyes", r.FullName.Split(' ').Last()));
    }

    [Theory]
    [InlineData("Completed", new[] { "Cruz:Writing Skills", "Reyes:Old Training" })]
    [InlineData("Ongoing", new[] { "Cruz:Leadership", "Reyes:Leadership" })]
    [InlineData("Upcoming", new[] { "Lopez:Planning" })]
    [InlineData("Finished", new[] { "Lopez:Writing Skills" })]
    public async Task The_status_filter_matches_the_status_column(string status, string[] expected)
    {
        using var db = Seed();

        var rows = await Idp(db, new IdpFilter { Status = status });

        Assert.Equal(expected.OrderBy(x => x), Keys(rows).OrderBy(x => x));
        Assert.All(rows, r => Assert.Equal(status, r.Status));
    }

    [Theory]
    [InlineData("Basic", "Cruz")]
    [InlineData("Intermediate", "Reyes")]
    [InlineData("Advanced", "Lopez")]
    public async Task The_target_competency_filter_uses_the_salary_grade(string level, string lastName)
    {
        using var db = Seed();

        var rows = await Idp(db, new IdpFilter { TargetCompetency = level });

        Assert.NotEmpty(rows);
        Assert.All(rows, r => Assert.Equal(lastName, r.FullName.Split(' ').Last()));
    }

    [Fact]
    public async Task Superior_matches_nobody_here_because_that_user_is_inactive()
    {
        using var db = Seed();

        Assert.Empty(await Idp(db, new IdpFilter { TargetCompetency = "Superior" }));
    }

    [Fact]
    public async Task The_name_filter_finds_part_of_a_name()
    {
        using var db = Seed();

        var rows = await Idp(db, new IdpFilter { ParticipantName = "Reyes" });

        Assert.All(rows, r => Assert.Equal("Reyes", r.FullName.Split(' ').Last()));
        Assert.Equal(2, rows.Count);
    }

    [Fact]
    public async Task The_competency_filter_searches_code_and_name()
    {
        using var db = Seed();

        Assert.Equal(new[] { "Cruz:Writing Skills", "Lopez:Writing Skills" },
            Keys(await Idp(db, new IdpFilter { CompetencyCode = "C-01" })));
        Assert.Equal(2, (await Idp(db, new IdpFilter { CompetencyCode = "Communication" })).Count);
        Assert.Empty(await Idp(db, new IdpFilter { CompetencyCode = "ZZZ" }));
    }

    [Fact]
    public async Task The_year_filter_uses_the_training_start_date()
    {
        using var db = Seed();

        Assert.Equal(new[] { "Reyes:Old Training" }, Keys(await Idp(db, new IdpFilter { Year = 2025 })));
        Assert.Equal(5, (await Idp(db, new IdpFilter { Year = 2026 })).Count);
    }

    [Fact]
    public async Task The_date_range_filters_start_and_end_dates()
    {
        using var db = Seed();

        var from = await Idp(db, new IdpFilter { StartDate = new DateTime(2026, 6, 1) });
        Assert.Equal(new[] { "Cruz:Leadership", "Lopez:Planning", "Reyes:Leadership" }, Keys(from));

        var until = await Idp(db, new IdpFilter { EndDate = new DateTime(2026, 6, 16) });
        Assert.DoesNotContain(until, r => r.TrainingTitle == "Planning");   // ends July 3
        Assert.Contains(until, r => r.TrainingTitle == "Leadership");        // ends exactly on the date
    }

    [Fact]
    public async Task A_long_report_is_cut_at_the_row_limit_and_says_so()
    {
        using var db = Seed();

        var (rows, truncated) = await new ReportService(db).GetIdpAsync(new IdpFilter(), Today, rowLimit: 2);

        Assert.Equal(2, rows.Count);
        Assert.True(truncated);
    }

    [Fact]
    public async Task A_report_within_the_limit_is_not_marked_truncated()
    {
        using var db = Seed();

        var (_, truncated) = await new ReportService(db).GetIdpAsync(new IdpFilter(), Today, rowLimit: 100);

        Assert.False(truncated);
    }

    // ── list of users ────────────────────────────────────────────
    private static AppDbContext SeedUsers()
    {
        var db = Seed();
        db.Users.Add(new User
        {
            UserId = 5, FirstName = "Eva", LastName = "Sme", Email = "eva@partner.org", Password = "x",
            Gender = "F", Position = "Trainer", Status = "Active", IsExternal = true, Organization = "Partner Org"
        });
        db.UserRoles.Add(new UserRole { UserId = 1, Role = "Employee" });
        db.UserRoles.Add(new UserRole { UserId = 1, Role = "Raam" });
        db.UserRoles.Add(new UserRole { UserId = 2, Role = "Employee" });
        db.UserRoles.Add(new UserRole { UserId = 5, Role = "ResourcePerson" });
        db.SaveChanges();
        return db;
    }

    [Fact]
    public async Task The_user_list_includes_everyone_ordered_by_name_with_counts()
    {
        using var db = SeedUsers();

        var result = await new ReportService(db).GetUsersAsync(new UserListFilter());

        Assert.Equal(new[] { "Ana Cruz", "Cid Lopez", "Ben Reyes", "Eva Sme", "Dan Tan" }, result.Rows.Select(r => r.FullName).ToArray());
        Assert.Equal(5, result.Total);
        Assert.Equal(4, result.Active);
        Assert.Equal(1, result.Inactive);
        Assert.Equal(1, result.External);
    }

    [Fact]
    public async Task A_users_roles_are_listed_together()
    {
        using var db = SeedUsers();

        var ana = (await new ReportService(db).GetUsersAsync(new UserListFilter { Search = "Ana" })).Rows.Single();

        Assert.Equal("Employee, Raam", ana.Roles);
        Assert.Equal("Region 1 (R1)", ana.Region);
    }

    [Theory]
    [InlineData("Raam", new[] { "Ana Cruz" })]
    [InlineData("Employee", new[] { "Ana Cruz", "Ben Reyes" })]
    [InlineData("ResourcePerson", new[] { "Eva Sme" })]
    public async Task The_role_filter_matches_users_who_hold_that_role(string role, string[] expected)
    {
        using var db = SeedUsers();

        var rows = (await new ReportService(db).GetUsersAsync(new UserListFilter { Role = role })).Rows;

        Assert.Equal(expected, rows.Select(r => r.FullName).ToArray());
    }

    [Fact]
    public async Task The_status_and_type_filters_work()
    {
        using var db = SeedUsers();
        var service = new ReportService(db);

        var inactive = await service.GetUsersAsync(new UserListFilter { Status = "Inactive" });
        var external = await service.GetUsersAsync(new UserListFilter { Type = "External" });
        var internalOnly = await service.GetUsersAsync(new UserListFilter { Type = "Internal" });

        Assert.Equal(new[] { "Dan Tan" }, inactive.Rows.Select(r => r.FullName).ToArray());
        Assert.Equal(new[] { "Eva Sme" }, external.Rows.Select(r => r.FullName).ToArray());
        Assert.Equal(4, internalOnly.Rows.Count);
        Assert.Equal("Partner Org", external.Rows.Single().Organization);
    }

    [Fact]
    public async Task The_search_finds_by_name_email_or_position()
    {
        using var db = SeedUsers();
        var service = new ReportService(db);

        Assert.Equal("Cid Lopez", (await service.GetUsersAsync(new UserListFilter { Search = "Lopez" })).Rows.Single().FullName);
        Assert.Equal("Eva Sme", (await service.GetUsersAsync(new UserListFilter { Search = "partner.org" })).Rows.Single().FullName);
        Assert.Equal("Eva Sme", (await service.GetUsersAsync(new UserListFilter { Search = "Trainer" })).Rows.Single().FullName);
    }

    [Fact]
    public async Task The_counts_follow_the_filters()
    {
        using var db = SeedUsers();

        var result = await new ReportService(db).GetUsersAsync(new UserListFilter { RegionId = 1 });

        Assert.Equal(3, result.Total);       // Ana, Cid, Dan
        Assert.Equal(2, result.Active);
        Assert.Equal(1, result.Inactive);
        Assert.Equal(0, result.External);
    }

    [Fact]
    public async Task The_user_list_is_cut_at_the_row_limit_but_the_total_is_still_correct()
    {
        using var db = SeedUsers();

        var result = await new ReportService(db).GetUsersAsync(new UserListFilter(), rowLimit: 2);

        Assert.Equal(2, result.Rows.Count);
        Assert.True(result.Truncated);
        Assert.Equal(5, result.Total);
    }

    // ── filter dropdowns and CSV ─────────────────────────────────
    [Fact]
    public async Task The_dropdown_lists_show_the_code_in_brackets_when_there_is_one()
    {
        using var db = Seed();

        var options = await new ReportService(db).GetOptionsAsync();

        Assert.Equal(new[] { "Region 1 (R1)", "Region 2" }, options.Regions.Select(o => o.Text).ToArray());
        Assert.Equal(new[] { "Office 1 (O1)", "Office 2" }, options.Offices.Select(o => o.Text).ToArray());
        Assert.Equal(new[] { "Division 1 (D1)" }, options.Divisions.Select(o => o.Text).ToArray());
    }

    [Fact]
    public async Task The_idp_csv_has_a_header_the_rows_and_safe_cells()
    {
        using var db = Seed();
        var service = new ReportService(db);
        var rows = (await service.GetIdpAsync(new IdpFilter { TrainingTitle = "Writing", ParticipantName = "Ana" }, Today)).Rows;
        rows[0].FullName = "=HYPERLINK(\"x\")";

        var bytes = service.BuildIdpCsv(rows);
        var text = System.Text.Encoding.UTF8.GetString(bytes);

        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());      // byte-order mark for Excel
        Assert.Contains("\"Participant\",\"SG Level\"", text);
        Assert.Contains("\"'=HYPERLINK(\"\"x\"\")\"", text);                         // formula made harmless
        Assert.Contains("\"2026-05-10\"", text);
        Assert.Contains("\"Completed\"", text);
    }

    [Fact]
    public async Task The_users_csv_marks_external_users()
    {
        using var db = SeedUsers();
        var service = new ReportService(db);
        var result = await service.GetUsersAsync(new UserListFilter());

        var text = System.Text.Encoding.UTF8.GetString(service.BuildUsersCsv(result.Rows));

        Assert.Contains("\"External (SME)\"", text);
        Assert.Contains("\"Employee, Raam\"", text);
        Assert.Contains("\"Partner Org\"", text);
    }
}
