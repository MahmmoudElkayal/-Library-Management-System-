using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.Repositories
{
    public class UnitOfWork : IUnitOfWork
    {
        private readonly LibraryDbContext context;

        public IBookRepository Books { get; }
        public IAuthorRepository Authors { get; }
        public ICategoryRepository Categories { get; }
        public IBorrowRepository Borrows { get; }
        public IFineRepository Fines { get; }

        public UnitOfWork(
            LibraryDbContext context,
            IBookRepository books,
            IAuthorRepository authors,
            ICategoryRepository categories,
            IBorrowRepository borrows,
            IFineRepository fines)
        {
            this.context = context;
            Books = books;
            Authors = authors;
            Categories = categories;
            Borrows = borrows;
            Fines = fines;
        }

        public Task<int> SaveChangesAsync(CancellationToken ct = default) =>
            context.SaveChangesAsync(ct);
    }
}
