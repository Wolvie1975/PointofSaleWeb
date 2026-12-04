using HealingHideaway.Migrations;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;

string? connectionString = null;
bool loadDevSampleData = false;
bool createStaffUser = false;

for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--connection":
            if (i + 1 >= args.Length)
            {
                Console.Error.WriteLine("Error: --connection requires a value.");
                return 1;
            }
            connectionString = args[++i];
            break;

        case "--dev-sample-data":
            loadDevSampleData = true;
            break;

        case "--create-staff-user":
            createStaffUser = true;
            break;

        default:
            Console.Error.WriteLine($"Error: unknown argument '{args[i]}'.");
            return 1;
    }
}

connectionString ??= Environment.GetEnvironmentVariable("HH_DEPLOY_CONNECTION")
    ?? ReadEnvFileValue("HH_DEPLOY_CONNECTION");

if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("Error: provide --connection <conn>, set HH_DEPLOY_CONNECTION, or fill it in .env.");
    return 1;
}

try
{
    _ = new SqlConnectionStringBuilder(connectionString);
}
catch (ArgumentException ex)
{
    Console.Error.WriteLine($"Error: invalid connection string: {ex.Message}");
    return 1;
}

if (createStaffUser)
{
    return CreateStaffUserInteractive(connectionString);
}

if (!MigrationRunner.Run(connectionString, loadDevSampleData))
{
    return 1;
}

Console.WriteLine("Done.");
return 0;

static int CreateStaffUserInteractive(string connStr)
{
    Console.Write("Staff email: ");
    string? email = Console.ReadLine()?.Trim();
    if (string.IsNullOrWhiteSpace(email))
    {
        Console.Error.WriteLine("Error: email is required.");
        return 1;
    }

    Console.Write("Display name [Lindsey]: ");
    string? displayName = Console.ReadLine()?.Trim();
    if (string.IsNullOrWhiteSpace(displayName))
    {
        displayName = "Lindsey";
    }

    Console.Write("Password: ");
    string password = ReadPasswordMasked();
    Console.WriteLine();
    if (string.IsNullOrEmpty(password))
    {
        Console.Error.WriteLine("Error: password is required.");
        return 1;
    }

    var hasher = new PasswordHasher<object>();
    string hash = hasher.HashPassword(new object(), password);

    using var conn = new SqlConnection(connStr);
    conn.Open();
    using var cmd = conn.CreateCommand();
    cmd.CommandText = """
        IF EXISTS (SELECT 1 FROM hh.staff_user WHERE LOWER(email) = LOWER(@email))
            UPDATE hh.staff_user
            SET display_name = @display_name, password_hash = @hash, disabled_at = NULL
            WHERE LOWER(email) = LOWER(@email);
        ELSE
            INSERT INTO hh.staff_user (email, display_name, password_hash)
            VALUES (@email, @display_name, @hash);
        """;
    cmd.Parameters.AddWithValue("@email", email);
    cmd.Parameters.AddWithValue("@display_name", displayName);
    cmd.Parameters.AddWithValue("@hash", hash);
    cmd.ExecuteNonQuery();

    Console.WriteLine($"Staff user '{email}' saved.");
    return 0;
}

static string ReadPasswordMasked()
{
    if (Console.IsInputRedirected)
    {
        return Console.ReadLine() ?? "";
    }

    var chars = new List<char>();
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Enter)
        {
            break;
        }
        if (key.Key == ConsoleKey.Backspace)
        {
            if (chars.Count > 0)
            {
                chars.RemoveAt(chars.Count - 1);
            }
            continue;
        }
        if (!char.IsControl(key.KeyChar))
        {
            chars.Add(key.KeyChar);
        }
    }
    return new string(chars.ToArray());
}

static string? ReadEnvFileValue(string key)
{
    var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
    while (dir is not null)
    {
        var envPath = Path.Combine(dir.FullName, ".env");
        if (File.Exists(envPath))
        {
            foreach (var rawLine in File.ReadAllLines(envPath))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith('#'))
                    continue;

                int eq = line.IndexOf('=');
                if (eq <= 0)
                    continue;

                if (!string.Equals(line[..eq].Trim(), key, StringComparison.Ordinal))
                    continue;

                var val = line[(eq + 1)..].Trim();
                if (val.Length >= 2 &&
                    ((val[0] == '"' && val[^1] == '"') || (val[0] == '\'' && val[^1] == '\'')))
                {
                    val = val[1..^1];
                }
                return val;
            }
            return null;
        }
        dir = dir.Parent;
    }
    return null;
}
