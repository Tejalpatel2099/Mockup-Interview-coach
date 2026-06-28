using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;
using MockUp.Components;
using MockUp.Controllers;
using MockUp.Models;
using MockUp.Services;

// Load local development settings before the app reads configuration and starts building
EnvFileLoader.LoadLocalEnvironmentVariables();

// App builder
var builder = WebApplication.CreateBuilder(args);

// Register Razor Components
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Register MVC controllers and app services
builder.Services.AddControllers();
builder.Services.AddAuthorization(options =>
{
    // Every page requires authentication by default.
    // Pages that are intentionally public must opt out with @attribute [AllowAnonymous].
    options.FallbackPolicy = options.DefaultPolicy;
});
builder.Services.AddCascadingAuthenticationState();
const string externalAuthenticationScheme = "MockUp.External";
const string linkedInAuthenticationScheme = "LinkedIn";
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "MockUp.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/login";
        options.SlidingExpiration = true;
    })
    .AddCookie(externalAuthenticationScheme, options =>
    {
        options.Cookie.Name = "MockUp.External";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddGoogle(options =>
    {
        options.ClientId = builder.Configuration["Authentication:Google:ClientId"] ?? string.Empty;
        options.ClientSecret = builder.Configuration["Authentication:Google:ClientSecret"] ?? string.Empty;
        options.SignInScheme = externalAuthenticationScheme;
        options.CallbackPath = "/signin-google";
        options.ClaimActions.MapJsonKey("email_verified", "email_verified");
        options.Events.OnRemoteFailure = context => HandleExternalRemoteFailure(context, "google");
    })
    .AddOAuth(linkedInAuthenticationScheme, options =>
    {
        options.ClientId = builder.Configuration["Authentication:LinkedIn:ClientId"] ?? string.Empty;
        options.ClientSecret = builder.Configuration["Authentication:LinkedIn:ClientSecret"] ?? string.Empty;
        options.SignInScheme = externalAuthenticationScheme;
        options.CallbackPath = "/signin-linkedin";
        options.AuthorizationEndpoint = "https://www.linkedin.com/oauth/v2/authorization";
        options.TokenEndpoint = "https://www.linkedin.com/oauth/v2/accessToken";
        options.UserInformationEndpoint = "https://api.linkedin.com/v2/userinfo";
        options.SaveTokens = true;
        options.Scope.Add("openid");
        options.Scope.Add("profile");
        options.Scope.Add("email");
        options.ClaimActions.MapJsonKey(ClaimTypes.NameIdentifier, "sub");
        options.ClaimActions.MapJsonKey(ClaimTypes.Email, "email");
        options.ClaimActions.MapJsonKey(ClaimTypes.GivenName, "given_name");
        options.ClaimActions.MapJsonKey(ClaimTypes.Surname, "family_name");
        options.ClaimActions.MapJsonKey("email_verified", "email_verified");
        options.Events = new OAuthEvents
        {
            OnCreatingTicket = async context =>
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, context.Options.UserInformationEndpoint);
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", context.AccessToken);

                using var response = await context.Backchannel.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    context.HttpContext.RequestAborted);
                response.EnsureSuccessStatusCode();

                await using var payload = await response.Content.ReadAsStreamAsync(context.HttpContext.RequestAborted);
                using var document = await JsonDocument.ParseAsync(payload, cancellationToken: context.HttpContext.RequestAborted);
                context.RunClaimActions(document.RootElement);
            },
            OnRemoteFailure = context => HandleExternalRemoteFailure(context, "linkedin")
        };
    });
builder.Services.Configure<AdminOptions>(builder.Configuration.GetSection(AdminOptions.SectionName));
builder.Services.AddScoped<AdminAuthenticationService>(); // Validates predefined admin credentials
builder.Services.AddScoped<CustomerAuthenticationService>();
builder.Services.AddScoped<CustomerExternalLoginService>();
builder.Services.AddScoped<CustomerDirectoryService>(); // Read-only customer listing for admin views
builder.Services.AddScoped<CustomerProfileService>();
builder.Services.AddScoped<CustomerSignupService>(); // Handles customer signup persistence
builder.Services.AddScoped<CustomerTierService>(); // Handles plan selection updates
builder.Services.AddScoped<InterviewRequestService>(); // Persists job interview prep submissions
builder.Services.AddScoped<InterviewPrepResultService>(); // Legacy MySQL AI-result store kept for compatibility
builder.Services.AddScoped<IInterviewPrepResultStore, MongoInterviewPrepResultService>(); // Active MongoDB AI-result store
builder.Services.AddScoped<InterviewSubmissionService>(); // Saves interview submissions and selected service transactions atomically
builder.Services.AddSingleton<ResumeTextExtractor>(); // Stateless: extracts plain text from PDF/DOCX/TXT
builder.Services.AddScoped<InterviewPrepGenerator>(); // Calls OpenAI to generate tailored prep
builder.Services.AddScoped<TransactionDirectoryService>(); // MySQL-backed transaction ledger and usage counts
builder.Services.AddScoped<MySqlSubscriptionTierService>(); // MySQL-backed subscription tier catalog and limits
builder.Services.AddScoped<JsonFileSubscriptionTierService>(); // Legacy JSON tier catalog for tests/backward compatibility
builder.Services.AddTransient<JsonFileServiceOrProductService>();
builder.Services.AddScoped<ServiceOrProductRepository>(); // MySQL-backed services catalog with IsAvailable toggle
builder.Services.AddScoped<MySqlServiceCatalogAdminService>(); // MySQL-backed admin write path for service edits
builder.Services.AddScoped<CustomerServiceUsageService>(); // Builds service catalog with tier-based availability for dashboard
builder.Services.AddScoped<IPracticeAnswerFeedbackStore, MongoPracticeAnswerFeedbackService>(); // Persists per-question practice feedback attempts
builder.Services.AddScoped<InterviewAnswerFeedbackService>(); // Generates AI feedback on practice answers

// Build app instance
var app = builder.Build();

// Ensure database tables that the app creates lazily exist before serving traffic.
// Skipped in the "Testing" environment so integration tests don't try to reach a real MySQL.
if (!app.Environment.IsEnvironment("Testing"))
{
    using var scope = app.Services.CreateScope();

    var interviewRequests = scope.ServiceProvider.GetRequiredService<InterviewRequestService>();
    await interviewRequests.EnsureSchemaAsync();

    var prepResults = scope.ServiceProvider.GetRequiredService<InterviewPrepResultService>();
    await prepResults.EnsureSchemaAsync();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

// static assets from wwwroot
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
// Protect form posts and interactive requests from cross-site request forgery
app.UseAntiforgery();
// Map controller routes so API endpoints remain available
app.MapControllers();
// Map the Razor component app root and enable interactive server-side rendering
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// Start the host and begin listening for requests.
app.Run();

static Task HandleExternalRemoteFailure(RemoteFailureContext context, string provider)
{
    var source = context.Properties?.Items.TryGetValue(AuthController.AuthSourceItemKey, out var sourceValue) == true
        ? sourceValue
        : null;
    var returnUrl = context.Properties?.Items.TryGetValue(AuthController.ReturnUrlItemKey, out var returnUrlValue) == true
        ? returnUrlValue
        : null;
    var error = IsExternalAuthCancellation(context)
        ? $"{provider}_auth_cancelled"
        : $"{provider}_auth_failed";

    context.Response.Redirect(AuthController.BuildAuthPageRedirect(error, source, returnUrl));
    context.HandleResponse();
    return Task.CompletedTask;
}

static bool IsExternalAuthCancellation(RemoteFailureContext context)
{
    var remoteError = context.Request.Query["error"].ToString();
    if (string.Equals(remoteError, "access_denied", StringComparison.OrdinalIgnoreCase))
    {
        return true;
    }

    var message = context.Failure?.Message ?? string.Empty;
    return message.Contains("user_cancelled_authorize", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("access was denied by the resource owner", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("cancel", StringComparison.OrdinalIgnoreCase);
}

// Marker class so WebApplicationFactory<Program> can locate this entry point from the test project.
public partial class Program { }
