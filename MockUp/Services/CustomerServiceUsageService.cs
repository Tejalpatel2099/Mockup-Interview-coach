using System.Data.Common;
using MockUp.Models;
using MySqlConnector;

namespace MockUp.Services;

/// <summary>
/// Builds the service catalog view for a logged-in customer:
/// fetches active services, looks up the customer's tier, and computes
/// remaining monthly uses against each service's quota.
/// Uses MySQL for tier lookup and usage aggregation
/// </summary>
public class CustomerServiceUsageService
{
    private readonly string _connectionString;
    private readonly ServiceOrProductRepository _serviceRepo;
    private readonly MySqlSubscriptionTierService _tierService;
    private readonly TransactionDirectoryService _transactionService;

    public CustomerServiceUsageService(
        IConfiguration configuration,
        ServiceOrProductRepository serviceRepo,
        MySqlSubscriptionTierService tierService,
        TransactionDirectoryService transactionService)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");
        _serviceRepo = serviceRepo;
        _tierService = tierService;
        _transactionService = transactionService;
    }

    /// <summary>
    /// Returns active services with availability info for the given customer,
    /// plus the customer's tier name for display in the sidebar.
    /// </summary>
    public virtual async Task<(IReadOnlyList<ServiceAvailability> Services, string TierName)> GetDashboardDataAsync(
        int customerId, CancellationToken cancellationToken = default)
    {
        var tierId = await GetTierIdAsync(customerId, cancellationToken);

        var servicesTask = _serviceRepo.GetAllAsync(cancellationToken);
        var tiersTask = _tierService.GetAllAsync(cancellationToken);
        var usageTask = _transactionService.GetMonthlyUsageCountsAsync(customerId, cancellationToken);

        await Task.WhenAll(servicesTask, tiersTask, usageTask);

        var allServices = await servicesTask;
        var allTiers = (await tiersTask).OrderBy(tier => tier.TierRank).ToList();
        var usageCounts = await usageTask;

        var tier = allTiers.FirstOrDefault(t => t.Id == tierId);
        var tierName = tier?.Name ?? "Free";

        var activeServices = allServices.Where(service => service.IsAvailable).ToList();
        var result = activeServices
            .Select(service => BuildAvailability(service, tier, usageCounts, allTiers))
            .ToList();

        return (result, tierName);
    }

    /// <summary>
    /// Returns all services selectable from the new interview form.
    /// </summary>
    public virtual async Task<(IReadOnlyList<ServiceAvailability> Services, string TierName)> GetInterviewServiceOptionsAsync(
        int customerId,
        CancellationToken cancellationToken = default)
    {
        var tierId = await GetTierIdAsync(customerId, cancellationToken);

        var servicesTask = _serviceRepo.GetAllAsync(cancellationToken);
        var tiersTask = _tierService.GetAllAsync(cancellationToken);
        var usageTask = _transactionService.GetMonthlyUsageCountsAsync(customerId, cancellationToken);

        await Task.WhenAll(servicesTask, tiersTask, usageTask);

        var allServices = await servicesTask;
        var allTiers = (await tiersTask).OrderBy(tier => tier.TierRank).ToList();
        var usageCounts = await usageTask;
        var tier = allTiers.FirstOrDefault(t => t.Id == tierId);
        var tierName = tier?.Name ?? "Free";

        var options = allServices
            .Where(service => InterviewPrepServiceIds.IsInterviewPrepOutput(service.Id))
            .OrderBy(service => service.Id)
            .Select(service => BuildAvailability(service, tier, usageCounts, allTiers))
            .ToList();

        return (options, tierName);
    }

    /// <summary>
    /// Returns availability for one service using the same tier-limit and usage-count logic
    /// used by dashboard and interview service selection.
    /// </summary>
    public virtual async Task<(ServiceAvailability? Service, string TierName)> GetServiceAvailabilityAsync(
        int customerId,
        int serviceId,
        CancellationToken cancellationToken = default)
    {
        var tierId = await GetTierIdAsync(customerId, cancellationToken);

        var servicesTask = _serviceRepo.GetAllAsync(cancellationToken);
        var tiersTask = _tierService.GetAllAsync(cancellationToken);
        var usageTask = _transactionService.GetMonthlyUsageCountsAsync(customerId, cancellationToken);

        await Task.WhenAll(servicesTask, tiersTask, usageTask);

        var allServices = await servicesTask;
        var allTiers = (await tiersTask).OrderBy(tier => tier.TierRank).ToList();
        var usageCounts = await usageTask;
        var tier = allTiers.FirstOrDefault(t => t.Id == tierId);
        var tierName = tier?.Name ?? "Free";
        var service = allServices.FirstOrDefault(service => service.Id == serviceId);

        return service is null
            ? (null, tierName)
            : (BuildAvailability(service, tier, usageCounts, allTiers), tierName);
    }

    // Builds the availability info for a single service based on the customer's tier and usage
    private static ServiceAvailability BuildAvailability(
        ServiceOrProduct service,
        SubscriptionTier? tier,
        IReadOnlyDictionary<int, int> usageCounts,
        IReadOnlyList<SubscriptionTier> allTiers)
    {
        var monthlyLimit = tier?.GetMonthlyLimitForService(service.Id) ?? 0;
        var used = usageCounts.TryGetValue(service.Id, out var count) ? count : 0;
        var requiredTierName = GetRequiredTierName(service.Id, allTiers);

        return new ServiceAvailability
        {
            ServiceId = service.Id,
            Name = service.Name,
            Description = service.Description,
            Category = service.Category,
            Value = service.Value,
            IsAccessible = service.IsAvailable && monthlyLimit != 0,
            MonthlyLimit = monthlyLimit,
            UsedThisMonth = used,
            RequiredTierName = requiredTierName,
            CanRequestNow = CanRequestService(service, monthlyLimit, used),
            UnavailableReason = GetUnavailableReason(service, monthlyLimit, used, requiredTierName)
        };
    }

    private static bool CanRequestService(ServiceOrProduct service, int monthlyLimit, int used)
        => service.IsAvailable && monthlyLimit != 0 && (monthlyLimit < 0 || used < monthlyLimit);

    private static string GetUnavailableReason(
        ServiceOrProduct service,
        int monthlyLimit,
        int used,
        string requiredTierName)
    {
        if (!service.IsAvailable)
        {
            return "Not available";
        }

        if (monthlyLimit == 0)
        {
            return string.IsNullOrWhiteSpace(requiredTierName)
                ? "Not available on your plan"
                : $"Requires {requiredTierName}";
        }

        if (monthlyLimit > 0 && used >= monthlyLimit)
        {
            return "Monthly limit reached";
        }

        return string.Empty;
    }

    /// <summary>
    /// Returns the name of the lowest tier that grants access to the given service.
    /// </summary>
    private static string GetRequiredTierName(int serviceId, IReadOnlyList<SubscriptionTier> allTiers)
    {
        foreach (var tier in allTiers.OrderBy(t => t.TierRank).ThenBy(t => t.MonthlyPrice))
        {
            if (tier.GetMonthlyLimitForService(serviceId) != 0)
            {
                return tier.Name;
            }
        }

        return string.Empty;
    }

    // Looks up the customer's subscription tier ID from the database, defaulting to 1 (Free) if not found
    protected virtual async Task<int> GetTierIdAsync(int customerId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT tier_id
            FROM customers
            WHERE customer_id = @customer_id
              AND is_deleted = 0
            LIMIT 1;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@customer_id", customerId);

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null || result is DBNull ? 1 : Convert.ToInt32(result); 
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
