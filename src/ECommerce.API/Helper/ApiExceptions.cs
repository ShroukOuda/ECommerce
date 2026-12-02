namespace ECommerce.API.Helper;

public class ApiExceptions : ResponseAPI
{
    public ApiExceptions(int statusCode, string message = null, string details = null) : base(statusCode, message)
    {
        Details = details;  
    }
    
    public string Details { get; set; }

    /// <summary>Per-field validation messages, keyed by property name. Null unless the error is a validation failure.</summary>
    public Dictionary<string, string[]>? Errors { get; set; }
    
}
