namespace LibraryManagementSystem.Services
{
    public class ServiceResult
    {
        public bool Succeeded { get; protected set; }
        public bool IsNotFound { get; protected set; }
        public bool IsWarning { get; protected set; }
        public string? Message { get; protected set; }
        public string? FieldName { get; protected set; }

        public static ServiceResult Ok(string? message = null) =>
            new() { Succeeded = true, Message = message };

        public static ServiceResult OkWithWarning(string message) =>
            new() { Succeeded = true, IsWarning = true, Message = message };

        public static ServiceResult Fail(string message, string? fieldName = null) =>
            new() { Succeeded = false, Message = message, FieldName = fieldName };

        public static ServiceResult NotFound(string message = "Record not found.") =>
            new() { Succeeded = false, IsNotFound = true, Message = message };
    }

    public class ServiceResult<T> : ServiceResult
    {
        public T? Data { get; private set; }

        public static ServiceResult<T> Ok(T data, string? message = null) =>
            new() { Succeeded = true, Data = data, Message = message };

        public static new ServiceResult<T> Fail(string message, string? fieldName = null) =>
            new() { Succeeded = false, Message = message, FieldName = fieldName };

        public static new ServiceResult<T> NotFound(string message = "Record not found.") =>
            new() { Succeeded = false, IsNotFound = true, Message = message };
    }
}
