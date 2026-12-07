namespace StockApp.Api.Auditing
{
    /// <summary>
    /// Catches every unhandled exception of the API, writes it to the Error Log and answers with
    /// HTTP 500 and { "message": "..." } (the web app shows that message). Register it first in the pipeline.
    /// </summary>
    public sealed class ExceptionLoggingMiddleware(RequestDelegate next, IErrorLogger errors)
    {
        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await next(context);
            }
            catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
            {
                // The browser cancelled the request (page change, new search). Not an error.
            }
            catch (Exception ex)
            {
                var traceId = context.TraceIdentifier;
                await errors.LogAsync(
                    "Api", "Error", ex.Message, ex.GetType().FullName, ex.ToString(),
                    context.Request.Path + context.Request.QueryString, context.Request.Method, 500,
                    context.User.FindFirst("sub")?.Value, traceId);

                if (context.Response.HasStarted) throw;

                context.Response.Clear();
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                await context.Response.WriteAsJsonAsync(new
                {
                    message = $"An unexpected error occurred. Reference: {traceId}",
                });
            }
        }
    }
}