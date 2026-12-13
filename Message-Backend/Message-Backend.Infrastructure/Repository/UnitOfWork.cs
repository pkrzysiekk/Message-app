using Message_Backend.Application.Interfaces.Repository;
using Message_Backend.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Message_Backend.Infrastructure.Repository;

public class UnitOfWork : IUnitOfWork
{
    private readonly MessageContext _context;

    public UnitOfWork(MessageContext context) => _context = context;

    public Task ExecuteInTransaction(Func<Task> work)
    {
        // With EnableRetryOnFailure a user transaction must run inside the execution strategy.
        var strategy = _context.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            await work();
            await transaction.CommitAsync();
        });
    }
}
