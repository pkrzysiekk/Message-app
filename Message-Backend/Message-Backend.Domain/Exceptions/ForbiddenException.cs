namespace Message_Backend.Domain.Exceptions;

/// <summary>The caller is authenticated but not allowed to perform the action (HTTP 403).</summary>
public class ForbiddenException : DomainException
{
    public ForbiddenException(string message) : base(message) {}
}
