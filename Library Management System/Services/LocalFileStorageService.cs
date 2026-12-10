using LibraryManagementSystem.Attributes;
using LibraryManagementSystem.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace LibraryManagementSystem.Services
{
    public class LocalFileStorageService : IFileStorageService
    {
        private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".gif" };
        private const long MaxFileSizeBytes = 2 * 1024 * 1024;

        private readonly IWebHostEnvironment env;
        private readonly ILogger<LocalFileStorageService> logger;

        public LocalFileStorageService(IWebHostEnvironment env, ILogger<LocalFileStorageService> logger)
        {
            this.env = env;
            this.logger = logger;
        }

        public async Task<string> SaveImageAsync(IFormFile file, string subfolder, CancellationToken ct = default)
        {
            if (file == null || file.Length == 0)
            {
                throw new InvalidOperationException("Uploaded file cannot be empty.");
            }

            if (file.Length > MaxFileSizeBytes)
            {
                throw new InvalidOperationException("File size must not exceed 2MB.");
            }

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AllowedExtensions.Contains(ext))
            {
                throw new InvalidOperationException($"Unsupported file extension '{ext}'.");
            }

            if (!AllowedFileExtensionsAttribute.HasValidImageSignature(file, ext))
            {
                throw new InvalidOperationException("The uploaded file content does not match a valid image format.");
            }

            var safeSubfolder = Path.GetFileName(subfolder);
            var targetDir = Path.Combine(env.WebRootPath, "images", safeSubfolder);
            Directory.CreateDirectory(targetDir);

            var fileName = $"{Guid.NewGuid():N}{ext}";
            var physicalPath = Path.Combine(targetDir, fileName);

            using (var stream = File.Create(physicalPath))
            {
                await file.CopyToAsync(stream, ct);
            }

            return fileName;
        }

        public void DeleteImage(string? fileName, string subfolder)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return;
            }

            try
            {
                var safeSubfolder = Path.GetFileName(subfolder);
                var safeFileName = Path.GetFileName(fileName);
                var physicalPath = Path.Combine(env.WebRootPath, "images", safeSubfolder, safeFileName);

                if (File.Exists(physicalPath))
                {
                    File.Delete(physicalPath);
                }
            }
            catch (IOException ex)
            {
                logger.LogWarning(ex, "Failed to delete image file {FileName} in {Subfolder}.", fileName, subfolder);
            }
            catch (UnauthorizedAccessException ex)
            {
                logger.LogWarning(ex, "Unauthorized to delete image file {FileName} in {Subfolder}.", fileName, subfolder);
            }
        }
    }
}
