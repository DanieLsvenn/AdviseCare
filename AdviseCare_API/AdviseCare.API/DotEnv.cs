namespace AdviseCare.API
{
    /// <summary>
    /// Reads a .env file (KEY=VALUE per line) into environment variables before the host is built,
    /// so ASP.NET Core picks the values up like any other environment variable.
    /// A variable that is already set (by the host, Docker, the cloud platform...) is never overwritten.
    /// Keys use the ASP.NET Core form: a double underscore stands for ':' (e.g. Jwt__Key = Jwt:Key).
    /// </summary>
    public static class DotEnv
    {
        public static void Load(params string[] candidatePaths)
        {
            var path = candidatePaths.FirstOrDefault(File.Exists);
            if (path == null) return;

            foreach (var rawLine in File.ReadAllLines(path))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith('#')) continue;
                if (line.StartsWith("export ")) line = line[7..].TrimStart();

                var separator = line.IndexOf('=');
                if (separator <= 0) continue;

                var key = line[..separator].Trim();
                var value = line[(separator + 1)..].Trim();

                // Quoted value: keep everything inside the quotes (a '#' there is part of the value)
                if (value.Length >= 2 && (value[0] == '"' || value[0] == '\'') && value[^1] == value[0])
                {
                    value = value[1..^1];
                }
                else
                {
                    // Unquoted value: " #" starts an inline comment
                    var comment = value.IndexOf(" #", StringComparison.Ordinal);
                    if (comment >= 0) value = value[..comment].TrimEnd();
                }

                if (Environment.GetEnvironmentVariable(key) == null)
                    Environment.SetEnvironmentVariable(key, value);
            }
        }
    }
}
