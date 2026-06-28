using MockUp.Services;

namespace MockUp.Tests;

[TestFixture]
public class EnvFileLoaderTests
{
    private readonly Dictionary<string, string?> _originalEnvironmentValues = new(StringComparer.Ordinal);
    private readonly List<string> _temporaryDirectories = [];

    [TearDown]
    public void TearDown()
    {
        foreach (var pair in _originalEnvironmentValues)
        {
            Environment.SetEnvironmentVariable(pair.Key, pair.Value);
        }

        _originalEnvironmentValues.Clear();

        foreach (var directory in _temporaryDirectories)
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        _temporaryDirectories.Clear();
    }

    [Test]
    public void LoadLocalEnvironmentVariables_ParsesSupportedDotEnvSyntax()
    {
        var rootDirectory = CreateTemporaryDirectory();
        var dotEnvPath = Path.Combine(rootDirectory, ".env");
        File.WriteAllLines(dotEnvPath,
        [
            "# comment",
            "",
            "PLAIN_KEY=value",
            "export EXPORTED_KEY=exported",
            "DOUBLE_QUOTED=\"double value\"",
            "SINGLE_QUOTED='single value'",
            "SPACED_KEY = spaced value",
            "=missing-key",
            "MALFORMED_LINE"
        ]);

        SetEnvironment("ASPNETCORE_ENVIRONMENT", "Development");
        SetEnvironment("DOTNET_ENVIRONMENT", null);
        SetEnvironment("PLAIN_KEY", null);
        SetEnvironment("EXPORTED_KEY", null);
        SetEnvironment("DOUBLE_QUOTED", null);
        SetEnvironment("SINGLE_QUOTED", null);
        SetEnvironment("SPACED_KEY", null);
        SetEnvironment("MALFORMED_LINE", null);

        EnvFileLoader.LoadLocalEnvironmentVariables(rootDirectory, rootDirectory);

        Assert.Multiple(() =>
        {
            Assert.That(Environment.GetEnvironmentVariable("PLAIN_KEY"), Is.EqualTo("value"));
            Assert.That(Environment.GetEnvironmentVariable("EXPORTED_KEY"), Is.EqualTo("exported"));
            Assert.That(Environment.GetEnvironmentVariable("DOUBLE_QUOTED"), Is.EqualTo("double value"));
            Assert.That(Environment.GetEnvironmentVariable("SINGLE_QUOTED"), Is.EqualTo("single value"));
            Assert.That(Environment.GetEnvironmentVariable("SPACED_KEY"), Is.EqualTo("spaced value"));
            Assert.That(Environment.GetEnvironmentVariable("MALFORMED_LINE"), Is.Null);
        });
    }

    [Test]
    public void LoadLocalEnvironmentVariables_DoesNotOverwriteExistingEnvironmentVariables()
    {
        var rootDirectory = CreateTemporaryDirectory();
        File.WriteAllLines(Path.Combine(rootDirectory, ".env"),
        [
            "EXISTING_KEY=from-file"
        ]);

        SetEnvironment("ASPNETCORE_ENVIRONMENT", "Development");
        SetEnvironment("DOTNET_ENVIRONMENT", null);
        SetEnvironment("EXISTING_KEY", "already-set");

        EnvFileLoader.LoadLocalEnvironmentVariables(rootDirectory, rootDirectory);

        Assert.That(Environment.GetEnvironmentVariable("EXISTING_KEY"), Is.EqualTo("already-set"));
    }

    [Test]
    public void LoadLocalEnvironmentVariables_WhenNotDevelopment_DoesNothing()
    {
        var rootDirectory = CreateTemporaryDirectory();
        File.WriteAllLines(Path.Combine(rootDirectory, ".env"),
        [
            "SHOULD_NOT_LOAD=value"
        ]);

        SetEnvironment("ASPNETCORE_ENVIRONMENT", "Production");
        SetEnvironment("DOTNET_ENVIRONMENT", null);
        SetEnvironment("SHOULD_NOT_LOAD", null);

        EnvFileLoader.LoadLocalEnvironmentVariables(rootDirectory, rootDirectory);

        Assert.That(Environment.GetEnvironmentVariable("SHOULD_NOT_LOAD"), Is.Null);
    }

    [Test]
    public void LoadLocalEnvironmentVariables_WhenDotEnvFileDoesNotExist_DoesNothing()
    {
        var rootDirectory = CreateTemporaryDirectory();

        SetEnvironment("ASPNETCORE_ENVIRONMENT", "Development");
        SetEnvironment("DOTNET_ENVIRONMENT", null);
        SetEnvironment("MISSING_FILE_KEY", null);

        EnvFileLoader.LoadLocalEnvironmentVariables(rootDirectory, rootDirectory);

        Assert.That(Environment.GetEnvironmentVariable("MISSING_FILE_KEY"), Is.Null);
    }

    [Test]
    public void FindDotEnvPath_WalksUpFromWorkingDirectory()
    {
        var rootDirectory = CreateTemporaryDirectory();
        var nestedDirectory = Directory.CreateDirectory(Path.Combine(rootDirectory, "src", "bin", "Debug")).FullName;
        var dotEnvPath = Path.Combine(rootDirectory, ".env");
        File.WriteAllText(dotEnvPath, "KEY=value");

        var discoveredPath = EnvFileLoader.FindDotEnvPath(nestedDirectory, Path.Combine(rootDirectory, "unused-base"));

        Assert.That(discoveredPath, Is.EqualTo(dotEnvPath));
    }

    [Test]
    public void FindDotEnvPath_UsesCurrentWorkingDirectoryBeforeApplicationBaseDirectory()
    {
        var currentDirectory = CreateTemporaryDirectory();
        var originalCurrentDirectory = Directory.GetCurrentDirectory();
        var dotEnvPath = Path.Combine(currentDirectory, ".env");
        File.WriteAllText(dotEnvPath, "KEY=value");

        try
        {
            Directory.SetCurrentDirectory(currentDirectory);

            var discoveredPath = EnvFileLoader.FindDotEnvPath();

            Assert.That(discoveredPath, Is.EqualTo(dotEnvPath));
        }
        finally
        {
            Directory.SetCurrentDirectory(originalCurrentDirectory);
        }
    }

    [Test]
    public void IsDevelopmentEnvironment_UsesAspNetCoreEnvironmentBeforeDotNetEnvironment()
    {
        SetEnvironment("ASPNETCORE_ENVIRONMENT", "Production");
        SetEnvironment("DOTNET_ENVIRONMENT", "Development");

        var isDevelopment = EnvFileLoader.IsDevelopmentEnvironment();

        Assert.That(isDevelopment, Is.False);
    }

    [Test]
    public void IsDevelopmentEnvironment_UsesDotNetEnvironmentWhenAspNetCoreEnvironmentIsMissing()
    {
        SetEnvironment("ASPNETCORE_ENVIRONMENT", null);
        SetEnvironment("DOTNET_ENVIRONMENT", "Development");

        var isDevelopment = EnvFileLoader.IsDevelopmentEnvironment();

        Assert.That(isDevelopment, Is.True);
    }

    [Test]
    public void IsWrappedInQuotes_ReturnsTrueOnlyForMatchingWrappingQuotes()
    {
        Assert.Multiple(() =>
        {
            Assert.That(EnvFileLoader.IsWrappedInQuotes("\"value\""), Is.True);
            Assert.That(EnvFileLoader.IsWrappedInQuotes("'value'"), Is.True);
            Assert.That(EnvFileLoader.IsWrappedInQuotes("\"value'"), Is.False);
            Assert.That(EnvFileLoader.IsWrappedInQuotes("value"), Is.False);
        });
    }

    private string CreateTemporaryDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "MockUp.EnvFileLoaderTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        _temporaryDirectories.Add(directory);
        return directory;
    }

    private void SetEnvironment(string key, string? value)
    {
        if (!_originalEnvironmentValues.ContainsKey(key))
        {
            _originalEnvironmentValues[key] = Environment.GetEnvironmentVariable(key);
        }

        Environment.SetEnvironmentVariable(key, value);
    }
}
