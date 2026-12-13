namespace Message_Backend.Domain.Exceptions;

/// <summary>The request breaks a validation or business rule (HTTP 400).</summary>
public class InvalidRequestException : DomainException
{
    public InvalidRequestException(string message) : base(message) {}
}
