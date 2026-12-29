using System.Diagnostics;
using System.ComponentModel;
using System.IO.Compression;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using Npgsql;

namespace PharmaCore.Setup;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        try
        {
            if (args.Length > 0 && args[0] == "--start") return Launcher.Start();
            Application.Run(new SetupWizard());
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "تعذر تشغيل PharmaCore", MessageBoxButtons.OK, MessageBoxIcon.Error,
                MessageBoxDefaultButton.Button1, MessageBoxOptions.RightAlign | MessageBoxOptions.RtlReading);
            return 1;
        }
    }
}

internal sealed class SetupWizard : Form
{
    private readonly TextBox _host = Field("localhost");
    private readonly TextBox _port = Field("5432");
    private readonly TextBox _dbAdmin = Field("postgres");
    private readonly TextBox _dbPassword = Field("");
    private readonly TextBox _database = Field("pharmacore");
    private readonly TextBox _ownerUsername = Field("", "مثال: ahmed");
    private readonly TextBox _ownerName = Field("", "مثال: أحمد محمد");
    private readonly TextBox _pharmacyName = Field("", "مثال: صيدلية الشفاء");
    private readonly TextBox _ownerPassword = Field("", "أدخل كلمة المرور");
    private readonly TextBox _ownerPasswordAgain = Field("", "أعد كتابة كلمة المرور");
    private readonly Label _status = new() { AutoSize = false, Height = 28, Text = "", ForeColor = Color.FromArgb(15, 118, 110), TextAlign = ContentAlignment.MiddleRight, RightToLeft = RightToLeft.Yes };
    private readonly RoundedPanel _card = new() { Location = new Point(16, 108), Size = new Size(788, 596), Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right, BackColor = Color.White, BorderColor = Color.FromArgb(225, 225, 225), CornerRadius = 16, Padding = new Padding(18) };
    private readonly Panel _body = new() { Dock = DockStyle.Fill, BackColor = Color.White, RightToLeft = RightToLeft.No };
    private readonly FlowLayoutPanel _content = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = false, RightToLeft = RightToLeft.No, BackColor = Color.White };
    private readonly Label _pageTitle = new() { AutoSize = false, Height = 34, Font = new Font("Segoe UI", 14, FontStyle.Bold), ForeColor = Color.FromArgb(30, 41, 59), TextAlign = ContentAlignment.MiddleRight, RightToLeft = RightToLeft.Yes };
    private readonly Label _pageDescription = new() { AutoSize = false, Height = 46, Font = new Font("Segoe UI", 10), ForeColor = Color.FromArgb(71, 85, 105), TextAlign = ContentAlignment.TopRight, RightToLeft = RightToLeft.Yes };
    private readonly Button _back = new() { Text = "السابق", Width = 104, Height = 38, FlatStyle = FlatStyle.Flat };
    private readonly Button _next = new() { Text = "التالي", Width = 112, Height = 38, FlatStyle = FlatStyle.Flat };
    private readonly Button _cancel = new() { Text = "إلغاء", Width = 104, Height = 38, FlatStyle = FlatStyle.Flat };
    private readonly FlowLayoutPanel _buttons = new() { Width = 370, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, RightToLeft = RightToLeft.No, BackColor = Color.Transparent };
    private int _page;

    public SetupWizard()
    {
        Text = "تثبيت PharmaCore";
        ClientSize = new Size(820, 720); MinimumSize = new Size(820, 720); MaximumSize = new Size(820, 720);
        StartPosition = FormStartPosition.CenterScreen;
        // Keep WinForms layout coordinates stable. Apply RTL to Arabic text controls only;
        // mirroring parent panels as well causes double-mirroring and misplaced captions.
        RightToLeft = RightToLeft.No; RightToLeftLayout = false;
        BackColor = Color.FromArgb(250, 250, 250); Font = new Font("Segoe UI", 10);
        _dbPassword.UseSystemPasswordChar = true;
        _ownerPassword.UseSystemPasswordChar = true;
        _ownerPasswordAgain.UseSystemPasswordChar = true;
        _pharmacyName.MaxLength = 200;

        var header = new Panel { Dock = DockStyle.Top, Height = 92, BackColor = Color.FromArgb(15, 118, 110), Padding = new Padding(30, 0, 30, 0) };
        var brand = new Label { Text = "PharmaCore", Dock = DockStyle.Left, Width = 210, ForeColor = Color.White, Font = new Font("Segoe UI", 17, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft, RightToLeft = RightToLeft.No };
        var title = new Label { Text = "تثبيت البرنامج", Dock = DockStyle.Right, Width = 420, ForeColor = Color.White, Font = new Font("Segoe UI", 18, FontStyle.Bold), TextAlign = ContentAlignment.MiddleRight, RightToLeft = RightToLeft.Yes };
        header.Controls.Add(brand); header.Controls.Add(title);
        _body.Controls.Add(_content);

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 72, BackColor = Color.White, Padding = new Padding(0, 12, 0, 8) };
        var divider = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(229, 231, 235) };
        _buttons.Dock = DockStyle.Right;
        StyleButton(_next, Color.FromArgb(15, 118, 110), Color.White);
        StyleButton(_back, Color.White, Color.FromArgb(51, 65, 85));
        StyleButton(_cancel, Color.White, Color.FromArgb(51, 65, 85));
        // In an Arabic wizard, the primary action sits at the right edge.
        _buttons.Controls.AddRange([_cancel, _back, _next]);
        footer.Controls.Add(_buttons); footer.Controls.Add(divider);
        _card.Controls.Add(_body); _card.Controls.Add(footer);
        Controls.Add(_card); Controls.Add(header);
        _next.Click += async (_, _) => await NextAsync();
        _back.Click += (_, _) => { _page = Math.Max(0, _page - 1); RenderPage(); };
        _cancel.Click += (_, _) => Close();
        RenderPage();
    }

    private static TextBox Field(string value, string placeholder = "") => new() { Text = value, PlaceholderText = placeholder, Width = 620, Font = new Font("Segoe UI", 10), BorderStyle = BorderStyle.FixedSingle, RightToLeft = RightToLeft.No };

    private static void StyleButton(Button button, Color background, Color foreground)
    {
        button.BackColor = background; button.ForeColor = foreground; button.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225); button.FlatAppearance.BorderSize = 1;
        button.Margin = new Padding(6, 2, 6, 2); button.Font = new Font("Segoe UI", 10, FontStyle.Bold); button.Cursor = Cursors.Hand;
    }

    private void RenderPage()
    {
        _dbPassword.UseSystemPasswordChar = true;
        _ownerPassword.UseSystemPasswordChar = true;
        _ownerPasswordAgain.UseSystemPasswordChar = true;
        _content.Controls.Clear();
        _content.Controls.Add(_pageTitle);
        _content.Controls.Add(_pageDescription);
        _pageTitle.Margin = new Padding(0, 4, 0, 0);
        _pageDescription.Margin = new Padding(0, 2, 0, 10);
        var contentWidth = Math.Max(560, _content.ClientSize.Width - 2);
        _pageTitle.Width = contentWidth;
        _pageDescription.Width = contentWidth;

        void Add(string label, TextBox input, string? help = null, bool password = false, bool rounded = false)
        {
            var group = new Panel { Width = contentWidth, Height = rounded ? (help is null ? 78 : 106) : (help is null ? 72 : 96), Margin = new Padding(0, 0, 0, 4), BackColor = Color.White, RightToLeft = RightToLeft.No };
            var caption = new Label { Text = label, AutoSize = false, Bounds = new Rectangle(0, 0, contentWidth, 24), TextAlign = ContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = Color.FromArgb(75, 75, 75), RightToLeft = RightToLeft.Yes };
            group.Controls.Add(caption);
            if (rounded)
            {
                var field = new RoundedPanel { Location = new Point(0, 28), Size = new Size(contentWidth, 42), BackColor = Color.White, BorderColor = Color.FromArgb(218, 218, 218), CornerRadius = 21 };
                input.BorderStyle = BorderStyle.None;
                input.RightToLeft = RightToLeft.Yes;
                input.TextAlign = HorizontalAlignment.Right;
                input.Location = new Point(12, 6);
                input.Height = 30;
                input.Width = contentWidth - (password ? 58 : 24);
                input.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                field.Controls.Add(input);
                if (password)
                {
                    var reveal = new PasswordRevealButton(input) { Location = new Point(contentWidth - 44, 3), Size = new Size(36, 36) };
                    reveal.FlatAppearance.BorderSize = 0;
                    reveal.BackColor = Color.White;
                    field.Controls.Add(reveal);
                }
                group.Controls.Add(field);
            }
            else
            {
                input.Width = contentWidth - (password ? 38 : 0);
                input.Location = new Point(0, 28); input.Height = 34; input.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                group.Controls.Add(input);
                if (password)
                    group.Controls.Add(new PasswordRevealButton(input) { Location = new Point(contentWidth - 38, 28), Size = new Size(38, 34) });
            }
            if (help is not null)
            {
                var helpTop = rounded ? 74 : 64;
                var helpHeight = rounded ? 28 : 24;
                group.Controls.Add(new Label { Text = help, AutoSize = false, Bounds = new Rectangle(0, helpTop, contentWidth, helpHeight), TextAlign = ContentAlignment.MiddleRight, ForeColor = Color.FromArgb(125, 125, 125), Font = new Font("Segoe UI", 8.5f), RightToLeft = RightToLeft.Yes });
            }
            _content.Controls.Add(group);
        }
        void AddPair(string firstLabel, TextBox first, string secondLabel, TextBox second)
        {
            var half = (contentWidth - 16) / 2;
            var pair = new Panel { Width = contentWidth, Height = 72, Margin = new Padding(0, 0, 0, 4), BackColor = Color.White, RightToLeft = RightToLeft.No };
            void AddHalf(string label, TextBox input, int x)
            {
                input.Width = half; input.Height = 34; input.Location = new Point(x, 28); input.RightToLeft = RightToLeft.No;
                var caption = new Label { Text = label, Bounds = new Rectangle(x, 0, half, 25), TextAlign = ContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = Color.FromArgb(51, 65, 85), RightToLeft = RightToLeft.Yes };
                pair.Controls.Add(caption); pair.Controls.Add(input);
            }
            AddHalf(firstLabel, first, half + 16);
            AddHalf(secondLabel, second, 0);
            _content.Controls.Add(pair);
        }

        if (_page == 0)
        {
            _pageTitle.Text = "اتصال قاعدة البيانات";
            _pageDescription.Text = "اكتب يوزر وباسورد قاعدة البيانات الموجودة على الجهاز. غالبًا اليوزر postgres. دول غير بيانات حساب مالك PharmaCore.";
            AddPair("عنوان الخادم", _host, "المنفذ", _port); Add("يوزر قاعدة البيانات", _dbAdmin);
            Add("باسورد قاعدة البيانات", _dbPassword, "بيتستخدم وقت التثبيت بس، ومش بيتحفظ على الجهاز.", password: true);
            Add("اسم قاعدة PharmaCore", _database);
        }
        else if (_page == 1)
        {
            _pageTitle.Text = "بيانات الصيدلية وحساب المالك";
            _pageDescription.Text = "هنجهّز المخزن الأساسي ودرج النقدية والصلاحيات تلقائيًا. اكتب اسم الصيدلية وحساب الدخول؛ كلمة المرور ٨ أحرف على الأقل وفيها حرف ورقم.";
            Add("اسم الصيدلية", _pharmacyName, rounded: true);
            Add("الاسم بالكامل", _ownerName, rounded: true);
            Add("اسم المستخدم (Username)", _ownerUsername, rounded: true);
            Add("كلمة المرور (Password)", _ownerPassword, password: true, rounded: true);
            Add("تأكيد كلمة المرور", _ownerPasswordAgain, password: true, rounded: true);
        }
        else
        {
            _pageTitle.Text = "مراجعة التثبيت";
            _pageDescription.Text = "بعد الضغط على تثبيت، هنجهّز قاعدة PharmaCore وننشئ حساب المالك ونفتح شاشة الدخول.";
            var summary = new Label { AutoSize = false, Width = contentWidth, Height = 118, TextAlign = ContentAlignment.MiddleRight, RightToLeft = RightToLeft.Yes, Padding = new Padding(16), BackColor = Color.FromArgb(240, 253, 250), ForeColor = Color.FromArgb(15, 79, 70), Font = new Font("Segoe UI", 10), Text = $"قاعدة البيانات:  {_database.Text}\nالصيدلية:  {_pharmacyName.Text}\nالمخزن الأساسي:  الصيدلية — درج نقدية افتراضي برصيد صفر\nالصلاحيات:  جاهزة لحساب المالك\nاسم الدخول:  {_ownerUsername.Text}" };
            _content.Controls.Add(summary);
            _status.Text = ""; _status.Margin = new Padding(0, 14, 0, 0); _status.Width = contentWidth;
            _content.Controls.Add(_status);
        }
        _buttons.Controls.Clear();
        if (_page == 1)
        {
            _buttons.Dock = DockStyle.Left;
            _buttons.Controls.AddRange([_next, _back, _cancel]);
        }
        else
        {
            _buttons.Dock = DockStyle.Right;
            _buttons.Controls.AddRange([_cancel, _back, _next]);
        }
        _back.Enabled = _page > 0;
        _next.Text = _page < 2 ? "التالي" : "تثبيت";
    }

    private async Task NextAsync()
    {
        if (_page == 0)
        {
            if (_host.Text.Trim() is not ("localhost" or "127.0.0.1" or "::1")) { Error("التثبيت المحلي بيقبل PostgreSQL على نفس الجهاز فقط."); return; }
            if (!int.TryParse(_port.Text, out var port) || port is < 1 or > 65535) { Error("اكتب رقم منفذ صحيح."); return; }
            if (!System.Text.RegularExpressions.Regex.IsMatch(_database.Text, "^[a-z][a-z0-9_]{1,30}$") || _database.Text is "pharmacore_dev" || _database.Text.StartsWith("pharmacore_test_") || _database.Text.StartsWith("pharmacore_restore_")) { Error("اسم القاعدة غير مسموح. استخدم اسمًا جديدًا مثل pharmacore."); return; }
            try
            {
                var cs = AdminConnection("postgres");
                await using var db = new NpgsqlConnection(cs);
                await db.OpenAsync();
                var version = await new NpgsqlCommand("SHOW server_version_num", db).ExecuteScalarAsync();
                if (int.Parse((string)version!) / 10000 < 17) throw new InvalidOperationException("يلزم PostgreSQL 17 أو أحدث.");
                var trigram = await new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM pg_available_extensions WHERE name = 'pg_trgm')", db).ExecuteScalarAsync();
                if (!(bool)trigram!) throw new InvalidOperationException("امتداد pg_trgm مش موجود ضمن إضافات PostgreSQL المثبتة.");
                try
                {
                    using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 5080);
                    listener.Start(); listener.Stop();
                }
                catch (SocketException) { throw new InvalidOperationException("المنفذ المحلي 5080 مستخدم بالفعل. اقفل البرنامج اللي بيستخدمه وجرب تاني."); }
                var exists = await new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM pg_database WHERE datname = @name)", db) { Parameters = { new NpgsqlParameter("name", _database.Text) } }.ExecuteScalarAsync();
                if ((bool)exists!) throw new InvalidOperationException("قاعدة بالاسم ده موجودة بالفعل. اختار اسمًا جديدًا عشان المثبّت ما يلمسش بيانات موجودة.");
                _page = 1; RenderPage();
            }
            catch (Exception ex) { Error(ConnectionErrorMessage(ex)); }
        }
        else if (_page == 1)
        {
            if (string.IsNullOrWhiteSpace(_pharmacyName.Text) || string.IsNullOrWhiteSpace(_ownerUsername.Text) || string.IsNullOrWhiteSpace(_ownerName.Text) || _ownerPassword.Text.Length < 8 || !_ownerPassword.Text.Any(char.IsLetter) || !_ownerPassword.Text.Any(char.IsDigit) || _ownerPassword.Text != _ownerPasswordAgain.Text) { Error("اكتب اسم الصيدلية والمالك واسم الدخول، وتأكد إن كلمة المرور 8 أحرف على الأقل وفيها حرف ورقم والتأكيد مطابق."); return; }
            _page = 2; RenderPage();
        }
        else await InstallAsync();
    }

    private async Task InstallAsync()
    {
        var input = new InstallInput(_host.Text.Trim(), int.Parse(_port.Text), _dbAdmin.Text.Trim(), _dbPassword.Text,
            _database.Text, _ownerUsername.Text.Trim(), _ownerName.Text.Trim(), _ownerPassword.Text, _pharmacyName.Text.Trim());
        Toggle(false); _status.Text = "جاري تثبيت PharmaCore…";
        try { await Task.Run(() => InstallCore(input)); MessageBox.Show("تم تثبيت PharmaCore. هيفتح البرنامج دلوقتي.", "اكتمل التثبيت", MessageBoxButtons.OK, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1, MessageBoxOptions.RightAlign | MessageBoxOptions.RtlReading); Launcher.Start(); Close(); }
        catch (Exception ex) { Error("التثبيت ماكملش: " + ex.Message); Toggle(true); }
        finally { _dbPassword.Clear(); _ownerPassword.Clear(); _ownerPasswordAgain.Clear(); }
    }

    private void InstallCore(InstallInput input)
    {
        var admin = new NpgsqlConnectionStringBuilder { Host = input.Host, Port = input.Port, Database = "postgres", Username = input.DbAdmin, Password = input.DbPassword, Timeout = 10 }.ConnectionString;
        var dbName = input.Database;
        var roleApp = "pharmacore_app"; var roleMigrate = "pharmacore_migrator"; var roleBackup = "pharmacore_backup";
        var appPassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var migratePassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var backupPassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var createdRoles = new List<string>(); var createdDatabase = false;
        var installRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "PharmaCore");
        var dataRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PharmaCore", "data");
        var previousInstallArtifacts = new[] { "active-release.txt", "PharmaCore.Setup.exe" }
            .Any(file => File.Exists(Path.Combine(installRoot, file)))
            || new[] { "runtime-settings.json", "runtime.connection.dpapi", "migration.connection.dpapi", "backup.connection.dpapi" }
                .Any(file => File.Exists(Path.Combine(dataRoot, file)));
        if (previousInstallArtifacts || Directory.Exists(Path.Combine(installRoot, "releases")))
            throw new InvalidOperationException("فيه تثبيت PharmaCore موجود بالفعل. استخدم مسار التحديث بدل التثبيت الأول.");
        var payloadRoot = ExtractPayload();
        using var payloadManifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(payloadRoot, "release-manifest.json")));
        var releaseCommit = payloadManifest.RootElement.GetProperty("Commit").GetString()!;
        var installedRelease = Path.Combine(installRoot, "releases", releaseCommit);
        try
        {
            using (var conn = new NpgsqlConnection(admin))
            {
                conn.Open();
                foreach (var role in new[] { roleApp, roleMigrate, roleBackup })
                {
                    using var check = new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = @name)", conn);
                    check.Parameters.AddWithValue("name", role);
                    if ((bool)check.ExecuteScalar()!) throw new InvalidOperationException($"الحساب {role} موجود مسبقًا. المثبّت هيحافظ على الموجود.");
                }
                CreateRole(conn, roleApp, appPassword); createdRoles.Add(roleApp);
                CreateRole(conn, roleMigrate, migratePassword); createdRoles.Add(roleMigrate);
                CreateRole(conn, roleBackup, backupPassword); createdRoles.Add(roleBackup);
                using var createDb = new NpgsqlCommand($"CREATE DATABASE \"{dbName}\" OWNER \"{roleMigrate}\" ENCODING 'UTF8' TEMPLATE template0", conn);
                createDb.ExecuteNonQuery(); createdDatabase = true;
            }

            var migratorCs = Connection(input.Host, input.Port, roleMigrate, migratePassword, dbName);
            var apiPath = Path.Combine(payloadRoot, "api", "PharmaCore.Api.exe");
            RunApi(apiPath, "--apply-migrations", migratorCs, null, null, null);
            using (var conn = new NpgsqlConnection(migratorCs))
            {
                conn.Open();
                var grants = new[]
                {
                    $"REVOKE ALL ON DATABASE \"{dbName}\" FROM PUBLIC",
                    $"GRANT CONNECT ON DATABASE \"{dbName}\" TO \"{roleApp}\", \"{roleBackup}\"",
                    $"GRANT USAGE ON SCHEMA public TO \"{roleApp}\", \"{roleBackup}\"",
                    $"GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO \"{roleApp}\"",
                    $"GRANT SELECT ON ALL TABLES IN SCHEMA public TO \"{roleBackup}\"",
                    $"GRANT USAGE, SELECT, UPDATE ON ALL SEQUENCES IN SCHEMA public TO \"{roleApp}\"",
                    $"GRANT SELECT ON ALL SEQUENCES IN SCHEMA public TO \"{roleBackup}\"",
                    $"ALTER DEFAULT PRIVILEGES FOR ROLE \"{roleMigrate}\" IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO \"{roleApp}\"",
                    $"ALTER DEFAULT PRIVILEGES FOR ROLE \"{roleMigrate}\" IN SCHEMA public GRANT SELECT ON TABLES TO \"{roleBackup}\"",
                    $"ALTER DEFAULT PRIVILEGES FOR ROLE \"{roleMigrate}\" IN SCHEMA public GRANT USAGE, SELECT, UPDATE ON SEQUENCES TO \"{roleApp}\"",
                    $"ALTER DEFAULT PRIVILEGES FOR ROLE \"{roleMigrate}\" IN SCHEMA public GRANT SELECT ON SEQUENCES TO \"{roleBackup}\"",
                    $"ALTER DEFAULT PRIVILEGES FOR ROLE \"{roleMigrate}\" IN SCHEMA public GRANT USAGE ON TYPES TO \"{roleApp}\", \"{roleBackup}\""
                };
                foreach (var sql in grants) { using var grant = new NpgsqlCommand(sql, conn); grant.ExecuteNonQuery(); }
            }

            var runtimeCs = Connection(input.Host, input.Port, roleApp, appPassword, dbName);
            RunApi(apiPath, "--bootstrap", runtimeCs, input.OwnerUsername, input.OwnerName, input.OwnerPassword, input.PharmacyName);
            InstallPayload(payloadRoot, runtimeCs, migratorCs, Connection(input.Host, input.Port, roleBackup, backupPassword, dbName));
        }
        catch
        {
            if (createdDatabase)
            {
                using var conn = new NpgsqlConnection(admin); conn.Open();
                using var dropDb = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{dbName}\" WITH (FORCE)", conn); dropDb.ExecuteNonQuery();
            }
            if (createdRoles.Count > 0)
            {
                using var conn = new NpgsqlConnection(admin); conn.Open();
                foreach (var role in createdRoles.AsEnumerable().Reverse()) { using var dropRole = new NpgsqlCommand($"DROP ROLE IF EXISTS \"{role}\"", conn); dropRole.ExecuteNonQuery(); }
            }
            if (!Directory.Exists(payloadRoot))
            {
                var activePath = Path.Combine(installRoot, "active-release.txt");
                if (File.Exists(activePath) && File.ReadAllText(activePath).Trim().Equals(Path.Combine("releases", releaseCommit), StringComparison.OrdinalIgnoreCase)) File.Delete(activePath);
                if (Directory.Exists(installedRelease)) Directory.Delete(installedRelease, true);
                foreach (var file in new[] { "runtime-settings.json", "runtime.connection.dpapi", "migration.connection.dpapi", "backup.connection.dpapi" })
                {
                    var path = Path.Combine(dataRoot, file);
                    if (File.Exists(path)) File.Delete(path);
                }
                var launcher = Path.Combine(installRoot, "PharmaCore.Setup.exe");
                if (File.Exists(launcher)) File.Delete(launcher);
            }
            throw;
        }
        finally { if (Directory.Exists(payloadRoot)) Directory.Delete(payloadRoot, true); }
    }

    private static void CreateRole(NpgsqlConnection conn, string role, string password)
    {
        using var cmd = new NpgsqlCommand($"CREATE ROLE \"{role}\" LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD '{password}'", conn); cmd.ExecuteNonQuery();
    }

    private static string Connection(string host, int port, string username, string password, string database) => new NpgsqlConnectionStringBuilder { Host = host, Port = port, Database = database, Username = username, Password = password, Timeout = 10 }.ConnectionString;
    private string AdminConnection(string database) => new NpgsqlConnectionStringBuilder { Host = _host.Text.Trim(), Port = int.Parse(_port.Text), Database = database, Username = _dbAdmin.Text.Trim(), Password = _dbPassword.Text, Timeout = 10 }.ConnectionString;

    private static void RunApi(string api, string command, string connection, string? username, string? displayName, string? password, string? pharmacyName = null)
    {
        if (!File.Exists(api)) throw new FileNotFoundException("ملفات PharmaCore ناقصة من حزمة التثبيت.");
        var start = new ProcessStartInfo(api) { WorkingDirectory = Path.GetDirectoryName(api)!, UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
        start.ArgumentList.Add(command);
        start.Environment["ConnectionStrings__PharmaCore"] = connection;
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        if (password is not null)
        {
            start.Environment["PHARMACORE_BOOTSTRAP_PASSWORD"] = password;
            start.Environment["PHARMACORE_BOOTSTRAP_USERNAME"] = username;
            start.Environment["PHARMACORE_BOOTSTRAP_DISPLAY_NAME"] = displayName;
            start.Environment["PHARMACORE_BOOTSTRAP_PHARMACY_NAME"] = pharmacyName;
        }
        using var process = Process.Start(start) ?? throw new InvalidOperationException("ماقدرتش أشغّل تهيئة PharmaCore.");
        if (!process.WaitForExit(120_000)) { process.Kill(true); throw new TimeoutException("تهيئة قاعدة PharmaCore أخدت وقت أطول من المتوقع."); }
        if (process.ExitCode != 0) throw new InvalidOperationException("تهيئة قاعدة البيانات أو حساب المالك فشلت. راجع PostgreSQL وتأكد إن المنفذ متاح.");
    }

    private string ExtractPayload()
    {
        var resource = typeof(SetupWizard).Assembly.GetManifestResourceStream("PharmaCore.Payload.zip")
            ?? throw new InvalidOperationException("حزمة البرنامج مش موجودة داخل Setup.exe.");
        var temp = Path.Combine(Path.GetTempPath(), "PharmaCoreSetup_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            using (resource) using (var archive = new ZipArchive(resource, ZipArchiveMode.Read))
            {
                foreach (var entry in archive.Entries)
                {
                    var dest = Path.GetFullPath(Path.Combine(temp, entry.FullName));
                    if (!dest.StartsWith(temp + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("مسار ملف غير صالح داخل حزمة التثبيت.");
                    if (entry.FullName.EndsWith('/')) { Directory.CreateDirectory(dest); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!); entry.ExtractToFile(dest, true);
                }
            }
            using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(temp, "release-manifest.json")));
            if (manifest.RootElement.GetProperty("Product").GetString() != "PharmaCore" || manifest.RootElement.GetProperty("RuntimeIdentifier").GetString() != "win-x64") throw new InvalidDataException("حزمة التثبيت غير متوافقة مع PharmaCore أو ويندوز 64 بت.");
            var commit = manifest.RootElement.GetProperty("Commit").GetString()!;
            if (!System.Text.RegularExpressions.Regex.IsMatch(commit, "^[0-9a-f]{40}$")) throw new InvalidDataException("رقم إصدار حزمة التثبيت غير صالح.");
            foreach (var file in manifest.RootElement.GetProperty("Files").EnumerateArray())
            {
                var rel = file.GetProperty("Path").GetString()!.Replace('/', Path.DirectorySeparatorChar);
                var path = Path.GetFullPath(Path.Combine(temp, rel));
                if (!path.StartsWith(temp + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) throw new InvalidDataException("ملف ناقص في حزمة التثبيت.");
                if (!Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).Equals(file.GetProperty("Sha256").GetString(), StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("ملف من حزمة التثبيت بصمته غير مطابقة.");
            }
            return temp;
        }
        catch { if (Directory.Exists(temp)) Directory.Delete(temp, true); throw; }
    }

    private void InstallPayload(string temp, string runtime, string migration, string backup)
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "PharmaCore");
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(temp, "release-manifest.json")));
        var commit = manifest.RootElement.GetProperty("Commit").GetString()!;
        var release = Path.Combine(root, "releases", commit);
        if (Directory.Exists(release)) throw new InvalidOperationException("الإصدار موجود بالفعل على الجهاز.");
        Directory.CreateDirectory(Path.GetDirectoryName(release)!); Directory.Move(temp, release);
        File.WriteAllText(Path.Combine(root, "active-release.txt"), Path.Combine("releases", commit), Encoding.ASCII);
        var dataRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PharmaCore", "data");
        Directory.CreateDirectory(dataRoot);
        var settings = new { Origin = "http://127.0.0.1:5080", ListenUrls = "http://127.0.0.1:5080", TimeZoneId = "Africa/Cairo", LegacyImportMode = "PreCutover" };
        File.WriteAllText(Path.Combine(dataRoot, "runtime-settings.json"), JsonSerializer.Serialize(settings));
        ProtectedFile.Write(Path.Combine(dataRoot, "runtime.connection.dpapi"), runtime);
        ProtectedFile.Write(Path.Combine(dataRoot, "migration.connection.dpapi"), migration);
        ProtectedFile.Write(Path.Combine(dataRoot, "backup.connection.dpapi"), backup);
        var launcher = Path.Combine(root, "PharmaCore.Setup.exe");
        File.Copy(Environment.ProcessPath!, launcher, true);
        CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "PharmaCore.lnk"), launcher, "--start", root);
        var startup = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "PharmaCore.lnk");
        CreateShortcut(startup, launcher, "--start", root);
        try { Directory.Delete(temp, true); } catch { }
    }

    private sealed record InstallInput(string Host, int Port, string DbAdmin, string DbPassword, string Database, string OwnerUsername, string OwnerName, string OwnerPassword, string PharmacyName);

    private static void CreateShortcut(string path, string target, string arguments, string workingDirectory)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("تعذر إنشاء اختصار ويندوز.");
        dynamic shell = Activator.CreateInstance(shellType)!; dynamic shortcut = shell.CreateShortcut(path);
        shortcut.TargetPath = target; shortcut.Arguments = arguments; shortcut.WorkingDirectory = workingDirectory; shortcut.Description = "تشغيل PharmaCore"; shortcut.Save();
    }

    private void Error(string message) => MessageBox.Show(message, "مراجعة البيانات", MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, MessageBoxOptions.RightAlign | MessageBoxOptions.RtlReading);
    private void Toggle(bool enabled) { _next.Enabled = enabled; _back.Enabled = enabled && _page > 0; _cancel.Enabled = enabled; }

    private static string ConnectionErrorMessage(Exception exception)
    {
        if (exception is PostgresException { SqlState: "28P01" or "28000" })
            return "الخادم رفض الدخول باليوزر ده. اتأكد إن اليوزر والباسورد لنفس قاعدة البيانات، وإن عنوان الخادم والمنفذ صح.";

        // Keep installer-authored Arabic validation messages, but never surface raw provider text
        // that can mix directions or expose server details in the Arabic wizard.
        if (exception is InvalidOperationException)
            return exception.Message;

        return "تعذر الاتصال بخادم قاعدة البيانات. تأكد إن PostgreSQL شغال، وراجع عنوان الخادم والمنفذ وبيانات الدخول.";
    }
}

internal sealed class RoundedPanel : Panel
{
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = Color.FromArgb(225, 225, 225);

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; } = 16;

    public RoundedPanel()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        e.Graphics.Clear(Parent?.BackColor ?? SystemColors.Control);
        using var path = CreateRoundedPath(ClientRectangle, CornerRadius);
        using var fill = new SolidBrush(BackColor);
        e.Graphics.FillPath(fill, path);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var path = CreateRoundedPath(new Rectangle(0, 0, Width - 1, Height - 1), CornerRadius);
        using var pen = new Pen(BorderColor, 1);
        e.Graphics.DrawPath(pen, path);
    }

    private static System.Drawing.Drawing2D.GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
    {
        var path = new System.Drawing.Drawing2D.GraphicsPath();
        var diameter = Math.Min(Math.Min(bounds.Width, bounds.Height), Math.Max(2, radius * 2));
        var arc = new Rectangle(bounds.X, bounds.Y, diameter, diameter);
        path.AddArc(arc, 180, 90);
        arc.X = bounds.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = bounds.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = bounds.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal sealed class PasswordRevealButton : Button
{
    private readonly TextBox _passwordBox;

    public PasswordRevealButton(TextBox passwordBox)
    {
        _passwordBox = passwordBox;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
        FlatAppearance.BorderSize = 1;
        FlatAppearance.MouseOverBackColor = Color.FromArgb(240, 253, 250);
        BackColor = Color.White;
        ForeColor = Color.FromArgb(71, 85, 105);
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleRole = AccessibleRole.PushButton;
        UpdateAccessibleText();
        Click += (_, _) =>
        {
            _passwordBox.UseSystemPasswordChar = !_passwordBox.UseSystemPasswordChar;
            UpdateAccessibleText();
            Invalidate();
        };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var centerX = ClientSize.Width / 2f;
        var centerY = ClientSize.Height / 2f;
        using var eye = new System.Drawing.Drawing2D.GraphicsPath();
        eye.AddBezier(centerX - 9, centerY, centerX - 5, centerY - 7, centerX + 5, centerY - 7, centerX + 9, centerY);
        eye.AddBezier(centerX + 9, centerY, centerX + 5, centerY + 7, centerX - 5, centerY + 7, centerX - 9, centerY);
        using var pen = new Pen(ForeColor, 1.6f);
        using var brush = new SolidBrush(ForeColor);
        e.Graphics.DrawPath(pen, eye);
        e.Graphics.FillEllipse(brush, centerX - 2.2f, centerY - 2.2f, 4.4f, 4.4f);
        if (_passwordBox.UseSystemPasswordChar)
            e.Graphics.DrawLine(pen, centerX - 10, centerY + 9, centerX + 10, centerY - 9);
    }

    private void UpdateAccessibleText()
    {
        AccessibleName = _passwordBox.UseSystemPasswordChar ? "إظهار كلمة المرور" : "إخفاء كلمة المرور";
        AccessibleDescription = _passwordBox.UseSystemPasswordChar ? "كلمة المرور مخفية" : "كلمة المرور ظاهرة";
    }
}

internal static class ProtectedFile
{
    public static void Write(string path, string value)
    {
        var encrypted = ProtectedData.Protect(Encoding.Unicode.GetBytes(value), null, DataProtectionScope.CurrentUser);
        File.WriteAllText(path, Convert.ToHexString(encrypted), Encoding.ASCII);
    }
    public static string Read(string path)
    {
        var encrypted = Convert.FromHexString(File.ReadAllText(path, Encoding.ASCII).Trim());
        return Encoding.Unicode.GetString(ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser));
    }
}

internal static class Launcher
{
    public static int Start()
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "PharmaCore");
        var dataRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PharmaCore", "data");
        var release = Path.GetFullPath(Path.Combine(root, File.ReadAllText(Path.Combine(root, "active-release.txt")).Trim()));
        if (!release.StartsWith(Path.Combine(root, "releases") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("مسار الإصدار غير صالح.");
        var api = Path.Combine(release, "api", "PharmaCore.Api.exe");
        using var settingsDocument = JsonDocument.Parse(File.ReadAllText(Path.Combine(dataRoot, "runtime-settings.json")));
        var settings = settingsDocument.RootElement;
        var origin = settings.GetProperty("Origin").GetString()!;
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        try { client.GetAsync(origin + "/health").GetAwaiter().GetResult().EnsureSuccessStatusCode(); Process.Start(new ProcessStartInfo(origin) { UseShellExecute = true }); return 0; } catch { }
        var start = new ProcessStartInfo(api) { WorkingDirectory = Path.GetDirectoryName(api)!, UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
        start.Environment["ConnectionStrings__PharmaCore"] = ProtectedFile.Read(Path.Combine(dataRoot, "runtime.connection.dpapi"));
        start.Environment["Frontend__Origin"] = origin; start.Environment["Security__Csrf__AllowedOrigins__0"] = origin;
        start.Environment["ASPNETCORE_URLS"] = settings.GetProperty("ListenUrls").GetString();
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production"; start.Environment["LegacyImport__Mode"] = settings.GetProperty("LegacyImportMode").GetString();
        start.Environment["PharmacyTime__TimeZoneId"] = settings.GetProperty("TimeZoneId").GetString();
        start.Environment["Logging__File__Directory"] = Path.Combine(dataRoot, "logs");
        Directory.CreateDirectory(Path.Combine(dataRoot, "logs"));
        Process.Start(start);
        var until = DateTime.UtcNow.AddSeconds(35);
        while (DateTime.UtcNow < until)
        {
            try { client.GetAsync(origin + "/health").GetAwaiter().GetResult().EnsureSuccessStatusCode(); Process.Start(new ProcessStartInfo(origin) { UseShellExecute = true }); return 0; }
            catch { Thread.Sleep(500); }
        }
        throw new TimeoutException("PharmaCore ما بدأش. راجع سجلات التشغيل في مجلد بيانات PharmaCore.");
    }
}
