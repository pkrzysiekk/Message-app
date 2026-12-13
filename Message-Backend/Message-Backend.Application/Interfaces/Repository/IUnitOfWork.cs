namespace Message_Backend.Application.Interfaces.Repository;

public interface IUnitOfWork
{
    /// <summary>Runs the work in one database transaction (retried as a whole on transient failures).</summary>
    Task ExecuteInTransaction(Func<Task> work);
}
