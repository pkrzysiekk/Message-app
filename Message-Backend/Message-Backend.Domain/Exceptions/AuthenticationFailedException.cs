namespace Message_Backend.Domain.Exceptions;

/// <summary>Wrong credentials or a locked-out account (HTTP 401).</summary>
public class AuthenticationFailedException : DomainException
{
    public AuthenticationFailedException(string message) : base(message) {}
}
