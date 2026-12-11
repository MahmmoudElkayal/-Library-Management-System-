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
        public IReservationRepository Reservations { get; }

        public UnitOfWork(
            LibraryDbContext context,
            IBookRepository books,
            IAuthorRepository authors,
            ICategoryRepository categories,
            IBorrowRepository borrows,
            IFineRepository fines,
            IReservationRepository reservations)
        {
            this.context = context;
            Books = books;
            Authors = authors;
            Categories = categories;
            Borrows = borrows;
            Fines = fines;
            Reservations = reservations;
        }

        public Task<int> SaveChangesAsync(CancellationToken ct = default) =>
            context.SaveChangesAsync(ct);
    }
}
