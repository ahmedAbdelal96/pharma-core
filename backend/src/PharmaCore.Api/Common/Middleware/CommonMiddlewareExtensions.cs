namespace PharmaCore.Api.Common.Middleware;

public static class CommonMiddlewareExtensions
{
    public static WebApplication UseCommonMiddleware(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseMiddleware<CorrelationIdMiddleware>();
        return app;
    }
}
