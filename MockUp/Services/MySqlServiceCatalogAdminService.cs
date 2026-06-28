using System.Data.Common;
using MockUp.Models;
using MySqlConnector;

namespace MockUp.Services;

/// <summary>
/// MySQL-backed admin writer for the service/product catalog.
/// Updates the service row and tier limits together in a single transaction.
/// </summary>
public class MySqlServiceCatalogAdminService
{
    private readonly string _connectionString;

    public MySqlServiceCatalogAdminService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");
    }

    public virtual async Task<bool> UpdateAsync(AdminServiceUpdateRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ValidateRequest(request);

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            var serviceUpdated = await UpdateServiceRowAsync(connection, transaction, request, cancellationToken);
            if (!serviceUpdated)
            {
                await transaction.RollbackAsync(cancellationToken);
                return false;
            }

            await UpsertTierLimitAsync(connection, transaction, request.ServiceId, 1, request.FreeLimit, cancellationToken);
            await UpsertTierLimitAsync(connection, transaction, request.ServiceId, 2, request.LimitedLimit, cancellationToken);
            await UpsertTierLimitAsync(connection, transaction, request.ServiceId, 3, request.PremiumLimit, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch
        {
            try
            {
                await transaction.RollbackAsync(cancellationToken);
            }
            catch
            {
                // Ignore rollback failures so the original exception is preserved.
            }

            throw;
        }
    }

    /// <summary>
    /// Allows tests to supply a fake connection while production uses MySqlConnection.
    /// </summary>
    protected virtual DbConnection CreateConnection() => new MySqlConnection(_connectionString);

    private static void ValidateRequest(AdminServiceUpdateRequest request)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Description);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Category);

        if (request.Value < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(request.Value), "Credit value must be zero or greater.");
        }

        if (request.FreeLimit < -1 || request.LimitedLimit < -1 || request.PremiumLimit < -1)
        {
            throw new ArgumentOutOfRangeException(nameof(request), "Tier limits must be -1 or greater.");
        }

        if (request.RequiredTierId == 0)
        {
            throw new ArgumentException("At least one tier limit must be greater than zero or unlimited.", nameof(request));
        }
    }

    private static async Task<bool> UpdateServiceRowAsync(
        DbConnection connection,
        DbTransaction transaction,
        AdminServiceUpdateRequest request,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE services
            SET name = @name,
                description = @description,
                category = @category,
                value = @value,
                is_premium_only = @is_premium_only
            WHERE service_id = @service_id;
            """;

        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;

        AddParameter(command, "@name", request.Name.Trim());
        AddParameter(command, "@description", request.Description.Trim());
        AddParameter(command, "@category", request.Category.Trim());
        AddParameter(command, "@value", request.Value);
        AddParameter(command, "@is_premium_only", request.IsPremiumOnly);
        AddParameter(command, "@service_id", request.ServiceId);

        var rowsAffected = await command.ExecuteNonQueryAsync(cancellationToken);
        return rowsAffected > 0;
    }

    private static async Task UpsertTierLimitAsync(
        DbConnection connection,
        DbTransaction transaction,
        int serviceId,
        int tierId,
        int monthlyLimit,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO tier_service_limits (tier_id, service_id, monthly_limit)
            VALUES (@tier_id, @service_id, @monthly_limit)
            ON DUPLICATE KEY UPDATE monthly_limit = VALUES(monthly_limit);
            """;

        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;

        AddParameter(command, "@tier_id", tierId);
        AddParameter(command, "@service_id", serviceId);
        AddParameter(command, "@monthly_limit", monthlyLimit);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static void AddParameter(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }
}
