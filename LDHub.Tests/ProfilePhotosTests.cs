using LDHub.Helpers;
using LDHub.Models;
using LDHub.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace LDHub.Tests;

public class ProfilePhotosTests
{
    // ── which web address a stored photo value points to ─────────
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void No_photo_gives_no_address(string? stored)
    {
        Assert.Null(ProfilePhotos.Url(stored));
    }

    [Fact]
    public void A_bare_file_name_from_the_old_system_points_to_the_old_photos_folder()
    {
        Assert.Equal("/uploads/photos/trainee_abc123.jpg", ProfilePhotos.Url("trainee_abc123.jpg"));
    }

    [Fact]
    public void A_full_path_saved_by_this_version_is_used_as_it_is()
    {
        Assert.Equal("/uploads/profile-photos/abc.png", ProfilePhotos.Url("/uploads/profile-photos/abc.png"));
    }

    // ── saving a new photo ───────────────────────────────────────
    [Fact]
    public async Task A_new_photo_is_written_to_the_profile_photos_folder_with_a_safe_name()
    {
        var webRoot = Path.Combine(Path.GetTempPath(), "ldhub-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var bytes = new byte[] { 1, 2, 3, 4, 5 };
            var file = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "profilePhoto", "My Selfie.JPG");

            var path = await ProfilePhotos.SaveAsync(file, webRoot);

            Assert.StartsWith("/uploads/profile-photos/", path);
            Assert.EndsWith(".jpg", path);                    // extension in lower case
            Assert.DoesNotContain("Selfie", path);            // the user's file name is not reused
            var onDisk = Path.Combine(webRoot, "uploads", "profile-photos", Path.GetFileName(path));
            Assert.Equal(bytes, await File.ReadAllBytesAsync(onDisk));
        }
        finally
        {
            if (Directory.Exists(webRoot)) Directory.Delete(webRoot, true);
        }
    }

    [Fact]
    public async Task Two_uploads_never_share_a_file_name()
    {
        var webRoot = Path.Combine(Path.GetTempPath(), "ldhub-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            IFormFile Make() => new FormFile(new MemoryStream(new byte[] { 9 }), 0, 1, "profilePhoto", "same.png");

            var first = await ProfilePhotos.SaveAsync(Make(), webRoot);
            var second = await ProfilePhotos.SaveAsync(Make(), webRoot);

            Assert.NotEqual(first, second);
        }
        finally
        {
            if (Directory.Exists(webRoot)) Directory.Delete(webRoot, true);
        }
    }

    // ── the registration photo becomes the profile photo ─────────
    private static PendingParticipant Pending(string? photoPath, string? legacyPhoto = null) => new()
    {
        ParticipantId = 1,
        FirstName = "New",
        LastName = "Person",
        Email = "new.person@example.com",
        Password = "hashed",
        Gender = "F",
        Position = "Analyst",
        Status = RecordStatus.Inactive,
        PhotoPath = photoPath,
        Photo = legacyPhoto
    };

    [Fact]
    public async Task Approving_a_registration_keeps_its_photo_as_the_profile_photo()
    {
        using var db = TestDb.Create();
        var pending = Pending("/uploads/profile-photos/reg.jpg");
        db.PendingParticipants.Add(pending);
        await db.SaveChangesAsync();

        await new UserApprovalService(db, new FakeEmailService()).ApproveAsync(pending, removePending: true);

        Assert.Equal("/uploads/profile-photos/reg.jpg", (await db.Users.SingleAsync()).Photo);
    }

    [Fact]
    public async Task An_old_style_photo_name_is_carried_over_when_there_is_no_new_one()
    {
        using var db = TestDb.Create();
        var pending = Pending(null, "old_photo.jpg");
        db.PendingParticipants.Add(pending);
        await db.SaveChangesAsync();

        await new UserApprovalService(db, new FakeEmailService()).ApproveAsync(pending, removePending: false);

        Assert.Equal("old_photo.jpg", (await db.Users.SingleAsync()).Photo);
    }

    [Fact]
    public async Task A_registration_without_a_photo_gives_a_user_without_one()
    {
        using var db = TestDb.Create();
        var pending = Pending(null);
        db.PendingParticipants.Add(pending);
        await db.SaveChangesAsync();

        await new UserApprovalService(db, new FakeEmailService()).ApproveAsync(pending, removePending: true);

        Assert.Null((await db.Users.SingleAsync()).Photo);
    }
}
