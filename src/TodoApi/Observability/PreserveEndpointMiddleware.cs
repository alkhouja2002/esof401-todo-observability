namespace TodoApi.Observability;

/// <summary>
/// UseExceptionHandler clears the selected endpoint before it writes the 500 response. Placed between
/// UseHttpMetrics and UseExceptionHandler, this puts the endpoint back, so failed requests keep their
/// route label in Prometheus (endpoint="/api/todos/{id:int}" instead of endpoint="").
/// </summary>
public sealed class PreserveEndpointMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var endpoint = context.GetEndpoint();

        await next(context);

        if (context.GetEndpoint() is null && endpoint is not null)
        {
            context.SetEndpoint(endpoint);
        }
    }
}
