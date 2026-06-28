using System.Data.Common;
using MockUp.Models;
using MySqlConnector;

namespace MockUp.Services;

/// <summary>
/// MySQL-backed subscription tier catalog and tier-service limit lookup
/// </summary>
public class MySqlSubscriptionTierService
{
    private readonly string _connectionString;

    public MySqlSubscriptionTierService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");
    }

    /// <summary>
    /// Orders tiers using the rank stored in the database
    /// </summary>
    public static IReadOnlyList<SubscriptionTier> OrderByTierRank(IEnumerable<SubscriptionTier> tiers)
        => tiers
            .OrderBy(tier => tier.TierRank)
            .ThenBy(tier => tier.MonthlyPrice)
            .ThenBy(tier => tier.Id)
            .ToList();

    /// <summary>
    /// Reads the full tier catalog and joins the service limits for each tier
    /// </summary>
    public virtual async Task<IReadOnlyList<SubscriptionTier>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var tiers = await LoadTiersAsync(cancellationToken);
        var limits = await LoadAllTierServiceLimitsAsync(cancellationToken);

        var tiersById = tiers.ToDictionary(tier => tier.Id);
        foreach (var tierLimit in limits)
        {
            if (!tiersById.TryGetValue(tierLimit.TierId, out var tier))
            {
                continue;
            }

            tier.ServiceMonthlyLimits[tierLimit.Service.Id] = tierLimit.MonthlyLimit;
            ApplyDisplayLimits(tier, tierLimit.Service.Id, tierLimit.MonthlyLimit);
        }

        return OrderByTierRank(tiers);
    }

    /// <summary>
    /// Reads a single tier by id
    /// </summary>
    public virtual async Task<SubscriptionTier?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var tiers = await GetAllAsync(cancellationToken);
        return tiers.FirstOrDefault(tier => tier.Id == id);
    }

    /// <summary>
    /// Returns the joined service list and monthly limits for one tier
    /// </summary>
    public virtual async Task<IReadOnlyList<TierServiceLimit>> GetServiceLimitsAsync(int tierId, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                tsl.tier_id,
                sop.service_id,
                sop.name,
                sop.description,
                sop.category,
                sop.value,
                sop.is_premium_only,
                sop.is_available,
                tsl.monthly_limit
            FROM tier_service_limits tsl
            INNER JOIN services sop ON sop.service_id = tsl.service_id
            WHERE tsl.tier_id = @tier_id
            ORDER BY sop.service_id;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@tier_id", tierId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await ReadTierServiceLimitsAsync(reader, cancellationToken);
    }

    /// <summary>
    /// Reads the monthly limit for a specific tier-service pair. Returns 0 when no row exists
    /// </summary>
    public virtual async Task<int> GetMonthlyLimitAsync(int tierId, int serviceId, CancellationToken cancellationToken = default)
    {
        var services = await GetServiceLimitsAsync(tierId, cancellationToken);
        var match = services.FirstOrDefault(limit => limit.Service.Id == serviceId);
        return match?.MonthlyLimit ?? 0;
    }

    private static void ApplyDisplayLimits(SubscriptionTier tier, int serviceId, int monthlyLimit)
    {
        switch (serviceId)
        {
            case 1:
                tier.MaxJobAnalyses = monthlyLimit;
                break;
            case 2:
                tier.MaxCompanyBriefs = monthlyLimit;
                break;
            case 4:
                tier.MaxVoiceInterviews = monthlyLimit;
                break;
        }
    }

    protected virtual DbConnection CreateConnection() => new MySqlConnection(_connectionString);

    protected virtual async Task<IReadOnlyList<SubscriptionTier>> LoadTiersAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT tier_id, tier_name, description, monthly_price, is_popular, is_preselected,
                   feedback_level, tier_rank
            FROM subscription_tiers
            ORDER BY tier_rank, monthly_price, tier_id;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var idOrdinal = reader.GetOrdinal("tier_id");
        var nameOrdinal = reader.GetOrdinal("tier_name");
        var descriptionOrdinal = reader.GetOrdinal("description");
        var priceOrdinal = reader.GetOrdinal("monthly_price");
        var popularOrdinal = reader.GetOrdinal("is_popular");
        var preselectedOrdinal = reader.GetOrdinal("is_preselected");
        var feedbackOrdinal = reader.GetOrdinal("feedback_level");
        var rankOrdinal = reader.GetOrdinal("tier_rank");

        var results = new List<SubscriptionTier>();
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new SubscriptionTier
            {
                Id = reader.GetInt32(idOrdinal),
                Name = reader.GetString(nameOrdinal),
                Description = reader.GetString(descriptionOrdinal),
                MonthlyPrice = reader.GetDecimal(priceOrdinal),
                IsPopular = reader.GetBoolean(popularOrdinal),
                IsPreselected = reader.GetBoolean(preselectedOrdinal),
                FeedbackLevel = reader.GetString(feedbackOrdinal),
                TierRank = reader.GetInt32(rankOrdinal)
            });
        }

        return results;
    }

    // Loads the full list of tier-service limits for all tiers
    protected virtual async Task<IReadOnlyList<TierServiceLimit>> LoadAllTierServiceLimitsAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                tsl.tier_id,
                sop.service_id,
                sop.name,
                sop.description,
                sop.category,
                sop.value,
                sop.is_premium_only,
                sop.is_available,
                tsl.monthly_limit
            FROM tier_service_limits tsl
            INNER JOIN services sop ON sop.service_id = tsl.service_id
            ORDER BY tsl.tier_id, sop.service_id;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await ReadTierServiceLimitsAsync(reader, cancellationToken);
    }

    private static async Task<IReadOnlyList<TierServiceLimit>> ReadTierServiceLimitsAsync(
        DbDataReader reader,
        CancellationToken cancellationToken)
    {
        var tierIdOrdinal = reader.GetOrdinal("tier_id");
        var serviceIdOrdinal = reader.GetOrdinal("service_id");
        var nameOrdinal = reader.GetOrdinal("name");
        var descriptionOrdinal = reader.GetOrdinal("description");
        var categoryOrdinal = reader.GetOrdinal("category");
        var valueOrdinal = reader.GetOrdinal("value");
        var premiumOrdinal = reader.GetOrdinal("is_premium_only");
        var availableOrdinal = reader.GetOrdinal("is_available");
        var limitOrdinal = reader.GetOrdinal("monthly_limit");

        var results = new List<TierServiceLimit>();
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new TierServiceLimit
            {
                TierId = reader.GetInt32(tierIdOrdinal),
                Service = new ServiceOrProduct
                {
                    Id = reader.GetInt32(serviceIdOrdinal),
                    Name = reader.GetString(nameOrdinal),
                    Description = reader.GetString(descriptionOrdinal),
                    Category = reader.GetString(categoryOrdinal),
                    Value = reader.GetDecimal(valueOrdinal),
                    IsPremiumOnly = reader.GetBoolean(premiumOrdinal),
                    IsAvailable = reader.GetBoolean(availableOrdinal)
                },
                MonthlyLimit = reader.GetInt32(limitOrdinal)
            });
        }

        return results;
    }

    private static void AddParameter(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }
}
