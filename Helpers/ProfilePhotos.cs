namespace LDHub.Helpers;

/// <summary>Saving and showing profile pictures.</summary>
public static class ProfilePhotos
{
    public const string Folder = "/uploads/profile-photos/";
    public const string LegacyFolder = "/uploads/photos/";

    /// <summary>
    /// Web path for a stored photo value, or null when there is none.
    /// Photos saved by this version are stored as a full path ("/uploads/profile-photos/x.jpg");
    /// photos brought over from the old system are stored as a bare file name ("x.jpg").
    /// </summary>
    public static string? Url(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored)) return null;

        stored = stored.Trim();
        return stored.StartsWith('/') ? stored : LegacyFolder + stored;
    }

    /// <summary>Saves an already-validated image under wwwroot/uploads/profile-photos and returns its web path.</summary>
    public static async Task<string> SaveAsync(IFormFile photo, string webRootPath)
    {
        var folder = Path.Combine(webRootPath, "uploads", "profile-photos");
        Directory.CreateDirectory(folder);

        var fileName = $"{Guid.NewGuid():N}{Path.GetExtension(photo.FileName).ToLowerInvariant()}";
        await using (var stream = new FileStream(Path.Combine(folder, fileName), FileMode.Create))
        {
            await photo.CopyToAsync(stream);
        }

        return Folder + fileName;
    }
}
