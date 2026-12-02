namespace ECommerce.Domain.Exceptions;

/// <summary>The caller is signed in but may not access the resource (HTTP 403).</summary>
public class ForbiddenAccessException : Exception
{
    public ForbiddenAccessException(string message) : base(message)
    {
    }
}
