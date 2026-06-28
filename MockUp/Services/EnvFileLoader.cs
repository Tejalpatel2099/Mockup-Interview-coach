namespace MockUp.Services;

// Read .env files and load environment variables for development environment
public static class EnvFileLoader
{
    public static void LoadLocalEnvironmentVariables()
        => LoadLocalEnvironmentVariables(Directory.GetCurrentDirectory(), AppContext.BaseDirectory);

    // Before any method is executed, check if we're in a development environment. If not, skip loading .env files
    public static void LoadLocalEnvironmentVariables(string workingDirectory, string applicationBaseDirectory)
    {
        if (!IsDevelopmentEnvironment())
        {
            return;
        }

        // Search for .env file in the working directory and application base directory
        var dotEnvPath = FindDotEnvPath(workingDirectory, applicationBaseDirectory);
        if (dotEnvPath is null)
        {
            return;
        }

        // Read the .env file line by line
        foreach (var rawLine in File.ReadLines(dotEnvPath))
        {
            var line = rawLine.Trim();

            // Skip empty lines and comments
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            // Handle lines that start with "export " (shell-style)
            if (line.StartsWith("export ", StringComparison.OrdinalIgnoreCase))
            {
                line = line[7..].TrimStart();
            }

            // Split the line into key and value at the first '=' character
            var equalsIndex = line.IndexOf('=');
            if (equalsIndex <= 0)
            {
                continue;
            }

            // If the key is empty or the environment variable is already set, skip it
            var key = line[..equalsIndex].Trim();
            if (key.Length == 0 || Environment.GetEnvironmentVariable(key) is not null)
            {
                continue;
            }

            // Extract the value, trim whitespace, and remove surrounding quotes if present
            var value = line[(equalsIndex + 1)..].Trim();
            if (IsWrappedInQuotes(value))
            {
                value = value[1..^1];
            }

            // Set the environment variable
            Environment.SetEnvironmentVariable(key, value);
        }
    }

    // Search for .env file in specified directories and their parent directories
    public static string? FindDotEnvPath()
        => FindDotEnvPath(Directory.GetCurrentDirectory(), AppContext.BaseDirectory);

    // Search for .env file in specified directories and their parent directories, up to a maximum depth of 5
    public static string? FindDotEnvPath(string workingDirectory, string applicationBaseDirectory)
    {
        var searchRoots = new[] { workingDirectory, applicationBaseDirectory }
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        // For each search root, traverse up the directory hierarchy and look for a .env file
        foreach (var searchRoot in searchRoots)
        {
            var currentDirectory = new DirectoryInfo(searchRoot);

            for (var depth = 0; currentDirectory is not null && depth < 6; depth++, currentDirectory = currentDirectory.Parent)
            {
                // Check if a .env file exists in the current directory
                var candidatePath = Path.Combine(currentDirectory.FullName, ".env");
                if (File.Exists(candidatePath))
                {
                    return candidatePath;
                }
            }
        }

        return null;
    }

    // Check if the current environment is a development environment by looking at environment variables
    public static bool IsDevelopmentEnvironment()
    {
        // Check both ASPNETCORE_ENVIRONMENT and DOTNET_ENVIRONMENT for compatibility with different hosting scenarios
        var environmentName = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");

        return string.Equals(environmentName, "Development", StringComparison.OrdinalIgnoreCase);
    }

    // Check if a string is wrapped in matching single or double quotes
    public static bool IsWrappedInQuotes(string value)
    {
        // Return true if value has quotes around it
        return value.Length >= 2 &&
            ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\''));
    }
}
