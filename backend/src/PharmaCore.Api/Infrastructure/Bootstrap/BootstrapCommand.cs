using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.Api.Infrastructure.Bootstrap;

public static class BootstrapCommand
{
    public static bool IsRequested(string[] args) => args.Any(item => string.Equals(item, "--bootstrap", StringComparison.OrdinalIgnoreCase));

    public static BootstrapRequest ReadRequest(string[] args)
    {
        var username = ReadArgument(args, "--username") ?? Environment.GetEnvironmentVariable("PHARMACORE_BOOTSTRAP_USERNAME") ?? ReadRequired("اسم المستخدم الأول: ");
        var displayName = ReadArgument(args, "--display-name") ?? Environment.GetEnvironmentVariable("PHARMACORE_BOOTSTRAP_DISPLAY_NAME") ?? ReadRequired("اسم المالك: ");
        var password = Environment.GetEnvironmentVariable("PHARMACORE_BOOTSTRAP_PASSWORD");
        if (string.IsNullOrWhiteSpace(password))
        {
            Console.Write("كلمة المرور الأولية (لن تظهر أثناء الكتابة): ");
            password = ReadSecret();
            Console.WriteLine();
        }
        return new BootstrapRequest(username, displayName, password);
    }

    public static string ReadPharmacyName(string[] args)
    {
        var name = ReadArgument(args, "--pharmacy-name") ?? Environment.GetEnvironmentVariable("PHARMACORE_BOOTSTRAP_PHARMACY_NAME");
        if (string.IsNullOrWhiteSpace(name)) name = ReadRequired("اسم الصيدلية: ");
        name = name.Trim();
        if (name.Length > 200) throw new InvalidOperationException("اسم الصيدلية لازم يكون 200 حرف أو أقل.");
        return name;
    }

    private static string? ReadArgument(string[] args, string name)
    {
        var index = Array.FindIndex(args, item => string.Equals(item, name, StringComparison.OrdinalIgnoreCase));
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    private static string ReadRequired(string prompt)
    {
        Console.Write(prompt);
        var value = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(value)) throw new InvalidOperationException("Bootstrap input is required.");
        return value.Trim();
    }

    private static string ReadSecret()
    {
        var buffer = new List<char>();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace && buffer.Count > 0) { buffer.RemoveAt(buffer.Count - 1); continue; }
            if (!char.IsControl(key.KeyChar)) buffer.Add(key.KeyChar);
        }
        return new string(buffer.ToArray());
    }
}
