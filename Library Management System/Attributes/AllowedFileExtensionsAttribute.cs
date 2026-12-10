using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace LibraryManagementSystem.Attributes
{
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class AllowedFileExtensionsAttribute : ValidationAttribute
    {
        private readonly string[] _allowedExtensions;
        private readonly long _maxFileSizeInBytes;

        public AllowedFileExtensionsAttribute(string allowedExtensions = ".jpg,.jpeg,.png,.gif", long maxFileSizeInBytes = 2 * 1024 * 1024)
        {
            _allowedExtensions = allowedExtensions.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(e => e.Trim().ToLowerInvariant()).ToArray();
            _maxFileSizeInBytes = maxFileSizeInBytes;
        }

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            if (value is not IFormFile file)
            {
                return ValidationResult.Success;
            }

            if (file.Length == 0)
            {
                return new ValidationResult("Uploaded file cannot be empty.");
            }

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!_allowedExtensions.Contains(ext))
            {
                return new ValidationResult(ErrorMessage ?? $"Only the following file types are allowed: {string.Join(", ", _allowedExtensions)}");
            }

            if (file.Length > _maxFileSizeInBytes)
            {
                var maxMB = _maxFileSizeInBytes / (1024 * 1024);
                return new ValidationResult(ErrorMessage ?? $"File size must not exceed {maxMB}MB.");
            }

            if (!HasValidImageSignature(file, ext))
            {
                return new ValidationResult(ErrorMessage ?? "The uploaded file content does not match a valid image format.");
            }

            return ValidationResult.Success;
        }

        internal static bool HasValidImageSignature(IFormFile file, string extension)
        {
            byte[] header = new byte[8];
            using var stream = file.OpenReadStream();
            int bytesRead = 0;
            while (bytesRead < header.Length)
            {
                int read = stream.Read(header, bytesRead, header.Length - bytesRead);
                if (read == 0) break;
                bytesRead += read;
            }

            return extension switch
            {
                ".jpg" or ".jpeg" => bytesRead >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
                ".png" => bytesRead >= 8 &&
                          header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                          header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,
                ".gif" => bytesRead >= 6 &&
                          header[0] == 0x47 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x38 &&
                          (header[4] == 0x37 || header[4] == 0x39) && header[5] == 0x61,
                _ => false
            };
        }
    }
}
