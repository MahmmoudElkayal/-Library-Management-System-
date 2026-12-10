namespace LibraryManagementSystem.Interfaces
{
    public interface IUnitOfWork
    {
        IBookRepository Books { get; }
        IAuthorRepository Authors { get; }
        ICategoryRepository Categories { get; }
        IBorrowRepository Borrows { get; }
        IFineRepository Fines { get; }

        Task<int> SaveChangesAsync(CancellationToken ct = default);
    }
}
