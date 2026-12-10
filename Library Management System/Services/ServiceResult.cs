namespace LibraryManagementSystem.Services
{
    public class ServiceResult
    {
        public bool Succeeded { get; private set; }
        public bool IsNotFound { get; private set; }
        public bool IsWarning { get; private set; }
        public string? Message { get; private set; }

        public static ServiceResult Ok(string? message = null) =>
            new() { Succeeded = true, Message = message };

        public static ServiceResult OkWithWarning(string message) =>
            new() { Succeeded = true, IsWarning = true, Message = message };

        public static ServiceResult Fail(string message) =>
            new() { Succeeded = false, Message = message };

        public static ServiceResult NotFound(string message = "Record not found.") =>
            new() { Succeeded = false, IsNotFound = true, Message = message };
    }
}
