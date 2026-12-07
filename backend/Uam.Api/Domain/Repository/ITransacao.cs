namespace Uam.Api.Domain.Repository;

public interface ITransacao : IAsyncDisposable
{
    Task CommitAsync();
}
