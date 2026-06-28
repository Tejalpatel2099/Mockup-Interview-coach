using System.Data.Common;
using MockUp.Models;
using MySqlConnector;

namespace MockUp.Services;

/// <summary>
/// MySQL-backed repository for the services catalog.
/// Admins use GetAllAsync (includes inactive); customers should filter by IsAvailable.
/// </summary>
public class ServiceOrProductRepository
{
    private readonly string _connectionString;

    public ServiceOrProductRepository(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");
    }

    // Returns all services, including those that are not available
    public virtual async Task<IReadOnlyList<ServiceOrProduct>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT service_id, name, description, category, value, is_premium_only, is_available
            FROM services
            ORDER BY service_id;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var idOrdinal = reader.GetOrdinal("service_id");
        var nameOrdinal = reader.GetOrdinal("name");
        var descriptionOrdinal = reader.GetOrdinal("description");
        var categoryOrdinal = reader.GetOrdinal("category");
        var valueOrdinal = reader.GetOrdinal("value");
        var premiumOrdinal = reader.GetOrdinal("is_premium_only");
        var availableOrdinal = reader.GetOrdinal("is_available");

        var results = new List<ServiceOrProduct>();
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new ServiceOrProduct
            {
                Id = reader.GetInt32(idOrdinal),
                Name = reader.GetString(nameOrdinal),
                Description = reader.GetString(descriptionOrdinal),
                Category = reader.GetString(categoryOrdinal),
                Value = reader.GetDecimal(valueOrdinal),
                IsPremiumOnly = reader.GetBoolean(premiumOrdinal),
                IsAvailable = reader.GetBoolean(availableOrdinal)
            });
        }

        return results;
    }

    // Returns a single service by ID, or null if not found
    public virtual async Task<ServiceOrProduct?> GetByIdAsync(int serviceId, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT service_id, name, description, category, value, is_premium_only, is_available
            FROM services
            WHERE service_id = @service_id
            LIMIT 1;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@service_id", serviceId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var idOrdinal = reader.GetOrdinal("service_id");
        var nameOrdinal = reader.GetOrdinal("name");
        var descriptionOrdinal = reader.GetOrdinal("description");
        var categoryOrdinal = reader.GetOrdinal("category");
        var valueOrdinal = reader.GetOrdinal("value");
        var premiumOrdinal = reader.GetOrdinal("is_premium_only");
        var availableOrdinal = reader.GetOrdinal("is_available");

        return new ServiceOrProduct
        {
            Id = reader.GetInt32(idOrdinal),
            Name = reader.GetString(nameOrdinal),
            Description = reader.GetString(descriptionOrdinal),
            Category = reader.GetString(categoryOrdinal),
            Value = reader.GetDecimal(valueOrdinal),
            IsPremiumOnly = reader.GetBoolean(premiumOrdinal),
            IsAvailable = reader.GetBoolean(availableOrdinal)
        };
    }

    /// <summary>
    /// Sets IsAvailable on a single service. Returns true if a row was updated.
    /// </summary>
    public virtual async Task<bool> SetAvailableAsync(int serviceId, bool isAvailable, CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE services
            SET is_available = @is_available
            WHERE service_id = @service_id;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@is_available", isAvailable);
        AddParameter(command, "@service_id", serviceId);

        var rowsAffected = await command.ExecuteNonQueryAsync(cancellationToken);
        return rowsAffected > 0;
    }

    protected virtual DbConnection CreateConnection() => new MySqlConnection(_connectionString);

    private static void AddParameter(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }
}
