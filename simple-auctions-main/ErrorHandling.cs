namespace SimpleAuctions;

// Error handling for the whole API. Used by Program.cs and by the integration tests,
// so that the tests check the same error handling as the real API.
public static class ErrorHandling
{
    // Rule B6 ("text instead of a number"): when the JSON in a request can not be read,
    // for example { "year": "tjugotjugo" }, ASP.NET throws a BadHttpRequestException.
    // Without this, the exception handler turns it into 500 Internal Server Error.
    // Here the status code from the exception is used instead, which is 400 Bad Request.
    // All other exceptions still give 500.
    public static void UseApiExceptionHandler(this WebApplication app)
    {
        ExceptionHandlerOptions options = new ExceptionHandlerOptions();
        options.StatusCodeSelector = exception =>
        {
            if (exception is BadHttpRequestException badRequest)
                return badRequest.StatusCode;

            return StatusCodes.Status500InternalServerError;
        };
        app.UseExceptionHandler(options);
    }
}
