namespace PharmaCore.Api.Common.Logging;

public static class LoggingExtensions
{
    public static ILoggingBuilder AddPharmaCoreLogging(this ILoggingBuilder logging)
    {
        logging.AddJsonConsole(options =>
        {
            options.IncludeScopes = true;
            options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fff'Z'";
        });

        return logging;
    }
}
