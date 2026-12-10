using Microsoft.AspNetCore.Http;

namespace LibraryManagementSystem.Interfaces
{
    public interface IFileStorageService
    {
        Task<string> SaveImageAsync(IFormFile file, string subfolder, CancellationToken ct = default);
        void DeleteImage(string? fileName, string subfolder);
    }
}
