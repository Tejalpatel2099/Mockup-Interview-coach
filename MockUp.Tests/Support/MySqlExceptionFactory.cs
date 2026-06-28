using System.Reflection;
using MySqlConnector;

namespace MockUp.Tests.Support;

internal static class MySqlExceptionFactory
{
    public static MySqlException DuplicateKey(string keyName)
    {
        return Create(
            MySqlErrorCode.DuplicateKeyEntry,
            $"Duplicate entry for key '{keyName}'");
    }

    private static MySqlException Create(MySqlErrorCode errorCode, string message)
    {
        var constructor = typeof(MySqlException).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            [typeof(MySqlErrorCode), typeof(string)],
            modifiers: null);

        if (constructor is null)
        {
            throw new InvalidOperationException("Unable to find MySqlException test constructor.");
        }

        return (MySqlException)constructor.Invoke([errorCode, message]);
    }
}
