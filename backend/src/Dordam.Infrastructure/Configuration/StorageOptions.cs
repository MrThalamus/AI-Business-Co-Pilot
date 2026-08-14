namespace Dordam.Infrastructure.Configuration;

public class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>Where uploads are written on disk in development.</summary>
    public string LocalRootPath { get; set; } = "uploads";

    /// <summary>URL prefix the frontend loads images from; maps to <see cref="LocalRootPath"/>.</summary>
    public string PublicPathPrefix { get; set; } = "/uploads";
}
