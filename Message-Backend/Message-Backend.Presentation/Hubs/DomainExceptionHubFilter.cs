using Message_Backend.Domain.Exceptions;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace Message_Backend.Presentation.Hubs;

/// <summary>Turns domain errors into HubExceptions so the client gets the message (and nothing else).</summary>
public class DomainExceptionHubFilter : IHubFilter
{
    private readonly ILogger<DomainExceptionHubFilter> _logger;

    public DomainExceptionHubFilter(ILogger<DomainExceptionHubFilter> logger) => _logger = logger;

    public async ValueTask<object?> InvokeMethodAsync(HubInvocationContext context,
        Func<HubInvocationContext, ValueTask<object?>> next)
    {
        try
        {
            return await next(context);
        }
        catch (DomainException e)
        {
            throw new HubException(e.Message);
        }
        catch (Exception e) when (e is not HubException)
        {
            _logger.LogError(e, "Hub method {Method} failed", context.HubMethodName);
            throw new HubException("Something went wrong. Please try again.");
        }
    }
}
