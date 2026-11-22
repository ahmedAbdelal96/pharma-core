using Microsoft.Extensions.Logging.Console;

namespace PharmaCore.Api.Common.Logging;

public static class LoggingExtensions
{
    public static ILoggingBuilder AddPharmaCoreLogging(this ILoggingBuilder logging)
    {
        logging.ClearProviders();
        logging.AddConsole(options => options.FormatterName = PharmaCoreConsoleFormatter.FormatterName);
        logging.AddConsoleFormatter<PharmaCoreConsoleFormatter, ConsoleFormatterOptions>();
        logging.Services
            .AddOptions<LoggingFileOptions>()
            .BindConfiguration(LoggingFileOptions.SectionName);
        logging.Services.AddSingleton<DailyFileLoggerProvider>();
        logging.Services.AddSingleton<ILoggerProvider>(services => services.GetRequiredService<DailyFileLoggerProvider>());
        return logging;
    }
}
