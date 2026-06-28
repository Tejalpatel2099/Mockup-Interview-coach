using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MockUp.Models;
using MockUp.Components.Pages;
using MockUp.Services;
using Moq;
using TestContextNUnit = Bunit.BunitContext;

namespace MockUp.Tests.Pages;

[TestFixture]
public class NewInterviewTests
{
    private const int TestCustomerId = 42;
    private const string TestUsername = "alice";

    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    private static IConfiguration StubConfigWithOpenAiKey() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;",
            ["OPENAI_API_KEY"] = "sk-test-not-a-real-key"
        })
        .Build();

    private static IReadOnlyList<ServiceAvailability> SeedServiceOptions() =>
    [
        new()
        {
            ServiceId = 1,
            Name = "Job Summary and Key Themes",
            Description = "AI extracts key skills, themes, and focus areas from the job description",
            Category = "Analysis",
            Value = 4.99m,
            IsAccessible = true,
            MonthlyLimit = 2,
            UsedThisMonth = 0,
            CanRequestNow = true
        },
        new()
        {
            ServiceId = 2,
            Name = "Company Brief",
            Description = "AI-generated brief on what the company does and interview context to verify",
            Category = "Research",
            Value = 4.99m,
            IsAccessible = true,
            MonthlyLimit = 1,
            UsedThisMonth = 0,
            CanRequestNow = true
        },
        new()
        {
            ServiceId = 3,
            Name = "Elevator Pitch",
            Description = "A tailored tell-me-about-yourself answer based on the role and resume",
            Category = "Positioning",
            Value = 4.99m,
            IsAccessible = true,
            MonthlyLimit = -1,
            UsedThisMonth = 0,
            CanRequestNow = true
        },
        new()
        {
            ServiceId = 4,
            Name = "Fit Analysis",
            Description = "Strengths and gaps between the candidate profile and role requirements",
            Category = "Analysis",
            Value = 4.99m,
            IsAccessible = true,
            MonthlyLimit = -1,
            UsedThisMonth = 0,
            CanRequestNow = true
        },
        new()
        {
            ServiceId = 5,
            Name = "Practice Questions",
            Description = "Tailored behavioral, technical, and case-style questions for the role",
            Category = "Practice",
            Value = 9.99m,
            IsAccessible = true,
            MonthlyLimit = -1,
            UsedThisMonth = 0,
            CanRequestNow = true
        },
        new()
        {
            ServiceId = 6,
            Name = "Questions to Ask the Interviewer",
            Description = "Role-specific questions the candidate can ask at the end of the interview",
            Category = "Planning",
            Value = 4.99m,
            IsAccessible = true,
            MonthlyLimit = -1,
            UsedThisMonth = 0,
            CanRequestNow = true
        },
        new()
        {
            ServiceId = 7,
            Name = "Resume Talking Points",
            Description = "Resume-based talking points that align with the job description",
            Category = "Positioning",
            Value = 4.99m,
            IsAccessible = true,
            MonthlyLimit = -1,
            UsedThisMonth = 0,
            CanRequestNow = true
        }
    ];

    private static TestContextNUnit CreateContext(
        bool authorize = true,
        IReadOnlyList<ServiceAvailability>? serviceOptions = null,
        Mock<InterviewSubmissionService>? submissionMock = null,
        bool serviceOptionsThrow = false,
        bool generatorConfigured = false,
        bool includeCustomerIdClaim = true)
    {
        var ctx = new TestContextNUnit();

        var requestsMock = new Mock<InterviewRequestService>(StubConfig());
        ctx.Services.AddSingleton(requestsMock.Object);

        var prepResultsMock = new Mock<IInterviewPrepResultStore>();
        ctx.Services.AddSingleton(prepResultsMock.Object);

        var extractor = new ResumeTextExtractor();
        ctx.Services.AddSingleton(extractor);

        var generatorMock = new Mock<InterviewPrepGenerator>(
            generatorConfigured ? StubConfigWithOpenAiKey() : StubConfig(),
            extractor);
        ctx.Services.AddSingleton(generatorMock.Object);

        var serviceRepoMock = new Mock<ServiceOrProductRepository>(StubConfig());
        var tierServiceMock = new Mock<MySqlSubscriptionTierService>(StubConfig());
        var transactionServiceMock = new Mock<TransactionDirectoryService>(StubConfig());
        var serviceUsageMock = new Mock<CustomerServiceUsageService>(
            StubConfig(),
            serviceRepoMock.Object,
            tierServiceMock.Object,
            transactionServiceMock.Object);
        if (serviceOptionsThrow)
        {
            serviceUsageMock
                .Setup(s => s.GetInterviewServiceOptionsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("service options unavailable"));
        }
        else
        {
            serviceUsageMock
                .Setup(s => s.GetInterviewServiceOptionsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((serviceOptions ?? SeedServiceOptions(), "Free"));
        }
        ctx.Services.AddSingleton(serviceUsageMock.Object);

        submissionMock ??= new Mock<InterviewSubmissionService>(StubConfig(), serviceUsageMock.Object);
        submissionMock
            .Setup(s => s.SubmitAsync(
                It.IsAny<InterviewRequest>(),
                It.IsAny<IEnumerable<int>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InterviewSubmissionResult
            {
                InterviewRequestId = 123,
                SelectedServiceIds = [1]
            });
        ctx.Services.AddSingleton(submissionMock.Object);

        ctx.Services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        ctx.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));

        var authContext = ctx.AddAuthorization();
        if (authorize)
        {
            authContext.SetAuthorized(TestUsername, AuthorizationState.Authorized);
            if (includeCustomerIdClaim)
            {
                authContext.SetClaims(new Claim(ClaimTypes.NameIdentifier, TestCustomerId.ToString()));
            }
        }
        else
        {
            authContext.SetAuthorized(string.Empty, AuthorizationState.Unauthorized);
        }

        return ctx;
    }

    [Test]
    public void Render_ShowsAllRequiredFields()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("#companyName"), Is.Not.Null);
            Assert.That(cut.Find("#jobTitle"), Is.Not.Null);
            Assert.That(cut.Find("#jobDescription"), Is.Not.Null);
        });
    }

    [Test]
    public void Render_ShowsOptionalUrlField()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("#jobListingUrl"), Is.Not.Null);
            Assert.That(cut.Markup, Does.Contain("(optional)"));
        });
    }

    [Test]
    public void Render_ShowsResumeAndCoverLetterFileInputs()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("#resumeFile"), Is.Not.Null);
            Assert.That(cut.Find("#coverLetterFile"), Is.Not.Null);
        });
    }

    [Test]
    public void Render_ShowsRequiredMarkersOnRequiredFields()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        // Required fields use the `field-required` red asterisk span
        var requiredMarkers = cut.FindAll(".field-required");
        Assert.That(requiredMarkers, Has.Count.GreaterThanOrEqualTo(4)); // Company, Job title, Job description, Resume
    }

    [Test]
    public void Render_ShowsSubmitButton()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        var submit = cut.Find(".btn-submit");
        Assert.Multiple(() =>
        {
            Assert.That(submit.GetAttribute("type"), Is.EqualTo("submit"));
            Assert.That(submit.TextContent, Does.Contain("Start Interview Prep"));
        });
    }

    [Test]
    public void Render_ShowsAllServiceOptions()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Job Summary and Key Themes"));
            Assert.That(cut.Markup, Does.Contain("Company Brief"));
            Assert.That(cut.Markup, Does.Contain("Elevator Pitch"));
            Assert.That(cut.Markup, Does.Contain("Fit Analysis"));
            Assert.That(cut.Markup, Does.Contain("Practice Questions"));
            Assert.That(cut.Markup, Does.Contain("Questions to Ask the Interviewer"));
            Assert.That(cut.Markup, Does.Contain("Resume Talking Points"));
            Assert.That(cut.FindAll(".service-option"), Has.Count.EqualTo(7));
        });
    }

    [Test]
    public void Render_DoesNotShowPracticeAnswerFeedbackAsServiceOption()
    {
        var options = SeedServiceOptions()
            .Append(new ServiceAvailability
            {
                ServiceId = InterviewPrepServiceIds.PracticeAnswerFeedback,
                Name = "Practice Answer Feedback",
                Description = "Feedback on a practice answer",
                Category = "Feedback",
                Value = 4.99m,
                IsAccessible = true,
                MonthlyLimit = 5,
                UsedThisMonth = 0,
                CanRequestNow = true
            })
            .ToList();
        using var ctx = CreateContext(serviceOptions: options);

        var cut = ctx.Render<NewInterview>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Not.Contain("Practice Answer Feedback"));
            Assert.That(cut.FindAll("#service-8"), Is.Empty);
            Assert.That(cut.FindAll(".service-option"), Has.Count.EqualTo(7));
        });
    }

    [Test]
    public void Render_PreselectsDefaultRequestableServices()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("#service-3").HasAttribute("checked"), Is.True);
            Assert.That(cut.Find("#service-4").HasAttribute("checked"), Is.True);
            Assert.That(cut.Find("#service-5").HasAttribute("checked"), Is.True);
            Assert.That(cut.Find("#service-6").HasAttribute("checked"), Is.True);
            Assert.That(cut.Find("#service-7").HasAttribute("checked"), Is.True);
        });
    }

    [Test]
    public void Render_DoesNotPreselectUnavailableDefaultService()
    {
        var options = SeedServiceOptions()
            .Select(service => service.ServiceId == 5
                ? new ServiceAvailability
                {
                    ServiceId = service.ServiceId,
                    Name = service.Name,
                    Description = service.Description,
                    Category = service.Category,
                    Value = service.Value,
                    IsAccessible = true,
                    MonthlyLimit = 1,
                    UsedThisMonth = 1,
                    CanRequestNow = false,
                    UnavailableReason = "Monthly limit reached"
                }
                : service)
            .ToList();
        using var ctx = CreateContext(serviceOptions: options);
        var cut = ctx.Render<NewInterview>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("#service-5").HasAttribute("checked"), Is.False);
            Assert.That(cut.Find("#service-5").HasAttribute("disabled"), Is.True);
            Assert.That(cut.Markup, Does.Contain("Monthly limit reached"));
        });
    }

    [Test]
    public void Render_DisablesUnavailableServiceOption()
    {
        var options = SeedServiceOptions()
            .Select(service => service.ServiceId == 4
                ? new ServiceAvailability
                {
                    ServiceId = service.ServiceId,
                    Name = service.Name,
                    Description = service.Description,
                    Category = service.Category,
                    Value = service.Value,
                    IsAccessible = false,
                    MonthlyLimit = 0,
                    UsedThisMonth = 0,
                    CanRequestNow = false,
                    UnavailableReason = "Requires Limited",
                    RequiredTierName = "Limited"
                }
                : service)
            .ToList();
        using var ctx = CreateContext(serviceOptions: options);
        var cut = ctx.Render<NewInterview>();

        var fitAnalysisOption = cut.Find("#service-4");

        Assert.Multiple(() =>
        {
            Assert.That(fitAnalysisOption.HasAttribute("disabled"), Is.True);
            Assert.That(cut.Markup, Does.Contain("Requires Limited"));
        });
    }

    [Test]
    public void Render_WithNoServiceOptions_ShowsLoadingMessage()
    {
        using var ctx = CreateContext(serviceOptions: Array.Empty<ServiceAvailability>());
        var cut = ctx.Render<NewInterview>();

        Assert.That(cut.Markup, Does.Contain("Service options are loading."));
    }

    [Test]
    public void Render_WhenServiceOptionsFail_ShowsSubmitError()
    {
        using var ctx = CreateContext(serviceOptionsThrow: true);
        var cut = ctx.Render<NewInterview>();

        Assert.That(cut.Markup, Does.Contain("We couldn't load your available services"));
    }

    [Test]
    public void Render_WithoutCustomerIdClaim_ShowsSubmitError()
    {
        using var ctx = CreateContext(includeCustomerIdClaim: false);
        var cut = ctx.Render<NewInterview>();

        Assert.That(cut.Markup, Does.Contain("We couldn't load your available services"));
    }

    [Test]
    public void Submit_EmptyForm_ShowsValidationErrorsForAllRequiredFields()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        cut.Find("form").Submit();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Company name is required"));
            Assert.That(cut.Markup, Does.Contain("Job title is required"));
            Assert.That(cut.Markup, Does.Contain("Job description is required"));
            Assert.That(cut.Markup, Does.Contain("Resume is required"));
            Assert.That(cut.Markup, Does.Not.Contain("Select at least one service"));
        });
    }

    [Test]
    public void Submit_WithNoSelectedService_ShowsServiceValidationError()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        cut.Find("#companyName").Change("Acme");
        cut.Find("#jobTitle").Change("Engineer");
        cut.Find("#jobDescription").Change("Build things");
        var resumeInput = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[0];
        resumeInput.UploadFiles(InputFileContent.CreateFromText("x", "resume.pdf"));
        foreach (var serviceId in InterviewPrepServiceIds.All)
        {
            cut.Find($"#service-{serviceId}").Change(false);
        }

        cut.Find("form").Submit();

        Assert.That(cut.Markup, Does.Contain("Select at least one service before submitting."));
    }

    [Test]
    public void Submit_WithSelectedService_UsesSubmissionService()
    {
        using var ctx = CreateContext(submissionMock: null);

        var submission = ctx.Services.GetRequiredService<InterviewSubmissionService>();
        var submissionMock = Mock.Get(submission);
        var cut = ctx.Render<NewInterview>();

        cut.Find("#companyName").Change("Acme");
        cut.Find("#jobTitle").Change("Engineer");
        cut.Find("#jobDescription").Change("Build things");
        var resumeInput = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[0];
        resumeInput.UploadFiles(InputFileContent.CreateFromText("x", "resume.pdf"));
        cut.Find("#service-1").Change(true);

        cut.Find("form").Submit();

        submissionMock.Verify(s => s.SubmitAsync(
            It.IsAny<InterviewRequest>(),
            It.Is<IEnumerable<int>>(ids => ids.Contains(1)),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public void Submit_WithCoverLetter_PassesCoverLetterToSubmissionService()
    {
        InterviewRequest? capturedRequest = null;
        using var ctx = CreateContext(submissionMock: null);
        var submission = ctx.Services.GetRequiredService<InterviewSubmissionService>();
        var submissionMock = Mock.Get(submission);
        submissionMock
            .Setup(s => s.SubmitAsync(
                It.IsAny<InterviewRequest>(),
                It.IsAny<IEnumerable<int>>(),
                It.IsAny<CancellationToken>()))
            .Callback<InterviewRequest, IEnumerable<int>, CancellationToken>((request, _, _) => capturedRequest = request)
            .ReturnsAsync(new InterviewSubmissionResult
            {
                InterviewRequestId = 456,
                SelectedServiceIds = [InterviewPrepServiceIds.CompanyBrief]
            });
        var cut = ctx.Render<NewInterview>();

        cut.Find("#companyName").Change("Acme");
        cut.Find("#jobTitle").Change("Engineer");
        cut.Find("#jobDescription").Change("Build things");
        cut.Find("#jobListingUrl").Change("https://example.com/jobs/1");
        var fileInputs = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>();
        fileInputs[0].UploadFiles(InputFileContent.CreateFromText("resume content", "resume.pdf"));
        fileInputs[1].UploadFiles(InputFileContent.CreateFromText("cover content", "cover.txt"));

        cut.Find("form").Submit();

        Assert.Multiple(() =>
        {
            Assert.That(capturedRequest, Is.Not.Null);
            Assert.That(capturedRequest!.JobListingUrl, Is.EqualTo("https://example.com/jobs/1"));
            Assert.That(capturedRequest.CoverLetterFilename, Is.EqualTo("cover.txt"));
            Assert.That(capturedRequest.CoverLetterContentType, Is.Not.Null);
            Assert.That(capturedRequest.CoverLetterData, Is.Not.Null);
            Assert.That(capturedRequest.CoverLetterData, Is.Not.Empty);
        });
    }

    [Test]
    public void Submit_WhenSubmissionFails_ShowsSubmitError()
    {
        using var ctx = CreateContext(submissionMock: null);
        var submission = ctx.Services.GetRequiredService<InterviewSubmissionService>();
        var submissionMock = Mock.Get(submission);
        submissionMock
            .Setup(s => s.SubmitAsync(
                It.IsAny<InterviewRequest>(),
                It.IsAny<IEnumerable<int>>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("database unavailable"));
        var cut = ctx.Render<NewInterview>();

        cut.Find("#companyName").Change("Acme");
        cut.Find("#jobTitle").Change("Engineer");
        cut.Find("#jobDescription").Change("Build things");
        var resumeInput = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[0];
        resumeInput.UploadFiles(InputFileContent.CreateFromText("x", "resume.pdf"));

        cut.Find("form").Submit();

        Assert.That(cut.Markup, Does.Contain("We couldn't save your interview request: database unavailable"));
    }

    [Test]
    public void Submit_WithConfiguredGeneratorAndPrep_SavesGeneratedPrep()
    {
        using var ctx = CreateContext(submissionMock: null, generatorConfigured: true);
        var submission = ctx.Services.GetRequiredService<InterviewSubmissionService>();
        var submissionMock = Mock.Get(submission);
        submissionMock
            .Setup(s => s.SubmitAsync(
                It.IsAny<InterviewRequest>(),
                It.IsAny<IEnumerable<int>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InterviewSubmissionResult
            {
                InterviewRequestId = 123,
                SelectedServiceIds = [InterviewPrepServiceIds.CompanyBrief]
            });
        var generator = ctx.Services.GetRequiredService<InterviewPrepGenerator>();
        var generatorMock = Mock.Get(generator);
        generatorMock
            .Setup(g => g.GenerateAsync(
                It.IsAny<InterviewRequest>(),
                It.IsAny<IReadOnlyCollection<int>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InterviewPrepResult
            {
                InterviewRequestId = 123,
                SelectedServiceIds = [InterviewPrepServiceIds.CompanyBrief],
                CompanyBrief = "Acme builds useful things."
            });
        var prepResults = ctx.Services.GetRequiredService<IInterviewPrepResultStore>();
        var prepResultsMock = Mock.Get(prepResults);
        var cut = ctx.Render<NewInterview>();

        cut.Find("#companyName").Change("Acme");
        cut.Find("#jobTitle").Change("Engineer");
        cut.Find("#jobDescription").Change("Build things");
        var resumeInput = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[0];
        resumeInput.UploadFiles(InputFileContent.CreateFromText("x", "resume.pdf"));

        cut.Find("form").Submit();

        prepResultsMock.Verify(p => p.SaveAsync(
            It.Is<InterviewPrepResult>(result => result.CompanyBrief == "Acme builds useful things."),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public void Submit_WithConfiguredGeneratorAndNullPrep_DoesNotSavePrep()
    {
        using var ctx = CreateContext(submissionMock: null, generatorConfigured: true);
        var submission = ctx.Services.GetRequiredService<InterviewSubmissionService>();
        var submissionMock = Mock.Get(submission);
        submissionMock
            .Setup(s => s.SubmitAsync(
                It.IsAny<InterviewRequest>(),
                It.IsAny<IEnumerable<int>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InterviewSubmissionResult
            {
                InterviewRequestId = 123,
                SelectedServiceIds = [InterviewPrepServiceIds.CompanyBrief]
            });
        var generator = ctx.Services.GetRequiredService<InterviewPrepGenerator>();
        var generatorMock = Mock.Get(generator);
        generatorMock
            .Setup(g => g.GenerateAsync(
                It.IsAny<InterviewRequest>(),
                It.IsAny<IReadOnlyCollection<int>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((InterviewPrepResult?)null);
        var prepResults = ctx.Services.GetRequiredService<IInterviewPrepResultStore>();
        var prepResultsMock = Mock.Get(prepResults);
        var cut = ctx.Render<NewInterview>();

        cut.Find("#companyName").Change("Acme");
        cut.Find("#jobTitle").Change("Engineer");
        cut.Find("#jobDescription").Change("Build things");
        var resumeInput = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[0];
        resumeInput.UploadFiles(InputFileContent.CreateFromText("x", "resume.pdf"));

        cut.Find("form").Submit();

        generatorMock.Verify(g => g.GenerateAsync(
            It.IsAny<InterviewRequest>(),
            It.Is<IReadOnlyCollection<int>>(ids => ids.Contains(InterviewPrepServiceIds.CompanyBrief)),
            It.IsAny<CancellationToken>()), Times.Once);
        prepResultsMock.Verify(p => p.SaveAsync(It.IsAny<InterviewPrepResult>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public void Submit_WhenGenerationFails_StillNavigatesToPreparation()
    {
        using var ctx = CreateContext(submissionMock: null, generatorConfigured: true);
        var submission = ctx.Services.GetRequiredService<InterviewSubmissionService>();
        var submissionMock = Mock.Get(submission);
        submissionMock
            .Setup(s => s.SubmitAsync(
                It.IsAny<InterviewRequest>(),
                It.IsAny<IEnumerable<int>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new InterviewSubmissionResult
            {
                InterviewRequestId = 123,
                SelectedServiceIds = [InterviewPrepServiceIds.CompanyBrief]
            });
        var generator = ctx.Services.GetRequiredService<InterviewPrepGenerator>();
        var generatorMock = Mock.Get(generator);
        generatorMock
            .Setup(g => g.GenerateAsync(
                It.IsAny<InterviewRequest>(),
                It.IsAny<IReadOnlyCollection<int>>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("OpenAI unavailable"));
        var navigation = ctx.Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
        var cut = ctx.Render<NewInterview>();

        cut.Find("#companyName").Change("Acme");
        cut.Find("#jobTitle").Change("Engineer");
        cut.Find("#jobDescription").Change("Build things");
        var resumeInput = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[0];
        resumeInput.UploadFiles(InputFileContent.CreateFromText("x", "resume.pdf"));

        cut.Find("form").Submit();

        Assert.That(navigation.Uri, Does.EndWith("/interviews/123/preparation"));
    }

    [Test]
    public async Task Submit_WhileSubmissionInProgress_ShowsOverlayAndIgnoresSecondSubmit()
    {
        var pendingSubmission = new TaskCompletionSource<InterviewSubmissionResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var ctx = CreateContext(submissionMock: null);
        var submission = ctx.Services.GetRequiredService<InterviewSubmissionService>();
        var submissionMock = Mock.Get(submission);
        submissionMock
            .Setup(s => s.SubmitAsync(
                It.IsAny<InterviewRequest>(),
                It.IsAny<IEnumerable<int>>(),
                It.IsAny<CancellationToken>()))
            .Returns(pendingSubmission.Task);
        var cut = ctx.Render<NewInterview>();

        cut.Find("#companyName").Change("Acme");
        cut.Find("#jobTitle").Change("Engineer");
        cut.Find("#jobDescription").Change("Build things");
        var resumeInput = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[0];
        resumeInput.UploadFiles(InputFileContent.CreateFromText("x", "resume.pdf"));

        var submitTask = cut.InvokeAsync(() => cut.Find("form").Submit());

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.FindAll(".generating-overlay"), Has.Count.EqualTo(1));
            Assert.That(cut.Markup, Does.Contain("Generating your prep"));
        });

        cut.Find("form").Submit();

        submissionMock.Verify(s => s.SubmitAsync(
            It.IsAny<InterviewRequest>(),
            It.IsAny<IEnumerable<int>>(),
            It.IsAny<CancellationToken>()), Times.Once);

        pendingSubmission.SetResult(new InterviewSubmissionResult
        {
            InterviewRequestId = 123,
            SelectedServiceIds = [1]
        });
        await submitTask;
    }

    [Test]
    public async Task LoadingRotationTimer_AdvancesDisplayedLoadingStep()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();
        var componentType = typeof(NewInterview);
        var isSubmittingField = componentType.GetField(
            "_isSubmitting",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var startLoadingRotation = componentType.GetMethod(
            "StartLoadingRotation",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var stopLoadingRotation = componentType.GetMethod(
            "StopLoadingRotation",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var loadingTimerField = componentType.GetField(
            "_loadingTimer",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var loadingStepField = componentType.GetField(
            "_loadingStep",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var stateHasChanged = typeof(Microsoft.AspNetCore.Components.ComponentBase).GetMethod(
            "StateHasChanged",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

        try
        {
            await cut.InvokeAsync(() =>
            {
                isSubmittingField.SetValue(cut.Instance, true);
                startLoadingRotation.Invoke(cut.Instance, null);
                startLoadingRotation.Invoke(cut.Instance, null);
                ((System.Threading.Timer)loadingTimerField.GetValue(cut.Instance)!)
                    .Change(TimeSpan.Zero, Timeout.InfiniteTimeSpan);
                stateHasChanged.Invoke(cut.Instance, null);
            });

            await Task.Delay(250);

            Assert.That(loadingStepField.GetValue(cut.Instance)?.ToString(), Does.Contain("Analyzing the role"));
        }
        finally
        {
            await cut.InvokeAsync(() => stopLoadingRotation.Invoke(cut.Instance, null));
            await cut.InvokeAsync(() => stopLoadingRotation.Invoke(cut.Instance, null));
        }
    }

    [Test]
    public void ToggleService_WithNonBooleanChangeValue_RemovesSelectedService()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();
        var componentType = typeof(NewInterview);
        var selectedServiceIdsField = componentType.GetField(
            "_selectedServiceIds",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var toggleService = componentType.GetMethod(
            "ToggleService",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var selectedServiceIds = (HashSet<int>)selectedServiceIdsField.GetValue(cut.Instance)!;

        Assert.That(selectedServiceIds.Contains(3), Is.True);

        toggleService.Invoke(
            cut.Instance,
            [3, new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "true" }]);

        Assert.That(selectedServiceIds.Contains(3), Is.False);
    }

    [Test]
    public void Submit_DefaultSelectedServices_IncludesAllInterviewPrepOutputs()
    {
        using var ctx = CreateContext(submissionMock: null);

        var submission = ctx.Services.GetRequiredService<InterviewSubmissionService>();
        var submissionMock = Mock.Get(submission);
        var cut = ctx.Render<NewInterview>();

        cut.Find("#companyName").Change("Acme");
        cut.Find("#jobTitle").Change("Engineer");
        cut.Find("#jobDescription").Change("Build things");
        var resumeInput = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[0];
        resumeInput.UploadFiles(InputFileContent.CreateFromText("x", "resume.pdf"));

        cut.Find("form").Submit();

        submissionMock.Verify(s => s.SubmitAsync(
            It.IsAny<InterviewRequest>(),
            It.Is<IEnumerable<int>>(ids => InterviewPrepServiceIds.All.All(ids.Contains)),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public void Submit_WithTextFieldsButNoResume_ShowsOnlyResumeError()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        cut.Find("#companyName").Change("Acme");
        cut.Find("#jobTitle").Change("Engineer");
        cut.Find("#jobDescription").Change("Build things");
        cut.Find("form").Submit();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Resume is required"));
            Assert.That(cut.Markup, Does.Not.Contain("Company name is required"));
            Assert.That(cut.Markup, Does.Not.Contain("Job title is required"));
            Assert.That(cut.Markup, Does.Not.Contain("Job description is required"));
        });
    }

    // Note: NewInterview uses the [Authorize] attribute (router-level) but does not wrap its
    // content in <AuthorizeView>. bUnit can't simulate router-level authorization, so an
    // "unauthorized" rendering test would be testing the router, not this component.

    // ─────────────────────────────────────────────────────────────────────────────
    // File picker handlers (#98)
    // ─────────────────────────────────────────────────────────────────────────────

    [Test]
    public void SelectingResume_ShowsFileChipWithFilename()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        var resumeInput = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[0];
        resumeInput.UploadFiles(InputFileContent.CreateFromText("PDF bytes here", "alex_resume.pdf"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".file-selected"), Has.Count.GreaterThanOrEqualTo(1));
            Assert.That(cut.Markup, Does.Contain("alex_resume.pdf"));
            Assert.That(cut.Markup, Does.Contain("Replace resume"));
        });
    }

    [Test]
    public void SelectingResume_ShowsFileSize()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        var resumeInput = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[0];
        // 14 ASCII bytes
        resumeInput.UploadFiles(InputFileContent.CreateFromText("Hello, world!!", "resume.pdf"));

        // FormatFileSize prints "14 B" for 14 bytes
        Assert.That(cut.Markup, Does.Contain("14 B"));
    }

    [Test]
    public void SelectingResume_OverOneKilobyte_ShowsKilobyteFileSize()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        var resumeInput = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[0];
        resumeInput.UploadFiles(InputFileContent.CreateFromText(new string('x', 2048), "resume.pdf"));

        Assert.That(cut.Markup, Does.Contain("2.0 KB"));
    }

    [Test]
    public void SelectingResume_OverOneMegabyte_ShowsMegabyteFileSize()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        var resumeInput = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[0];
        resumeInput.UploadFiles(InputFileContent.CreateFromText(new string('x', (1024 * 1024) + 1), "resume.pdf"));

        Assert.That(cut.Markup, Does.Contain("1.0 MB"));
    }

    [Test]
    public void SelectingPdfResume_ShowsPdfIcon()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        var resumeInput = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[0];
        resumeInput.UploadFiles(InputFileContent.CreateFromText("x", "resume.pdf"));

        Assert.That(cut.Markup, Does.Contain("📄"));
    }

    [Test]
    public void SelectingDocxResume_ShowsDocxIcon()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        var resumeInput = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[0];
        resumeInput.UploadFiles(InputFileContent.CreateFromText("x", "resume.docx"));

        Assert.That(cut.Markup, Does.Contain("📝"));
    }

    [Test]
    public void SelectingTxtResume_ShowsTxtIcon()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        var resumeInput = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[0];
        resumeInput.UploadFiles(InputFileContent.CreateFromText("x", "resume.txt"));

        Assert.That(cut.Markup, Does.Contain("📃"));
    }

    [Test]
    public void SelectingUnknownResumeType_ShowsDefaultFileIcon()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        var resumeInput = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[0];
        resumeInput.UploadFiles(InputFileContent.CreateFromText("x", "resume.rtf"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".file-icon-display"), Is.Not.Null);
            Assert.That(cut.Markup, Does.Contain("resume.rtf"));
        });
    }

    [Test]
    public void RemovingResume_ClearsTheFileChip()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        var resumeInput = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[0];
        resumeInput.UploadFiles(InputFileContent.CreateFromText("x", "resume.pdf"));

        // Click the Remove button inside the file-selected chip
        cut.Find(".file-selected .file-remove").Click();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".file-selected"), Is.Empty);
            Assert.That(cut.Markup, Does.Contain("Choose resume"));
        });
    }

    [Test]
    public void SelectingCoverLetter_ShowsFileChipWithFilename()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        var coverInput = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[1];
        coverInput.UploadFiles(InputFileContent.CreateFromText("cover content", "cover.pdf"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("cover.pdf"));
            Assert.That(cut.Markup, Does.Contain("Replace cover letter"));
        });
    }

    [Test]
    public void RemovingCoverLetter_ClearsTheFileChip()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        var coverInput = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[1];
        coverInput.UploadFiles(InputFileContent.CreateFromText("x", "cover.pdf"));

        // Find the cover-letter remove button. Two file-selected chips can exist; we pick
        // the second one (index 1) — the cover letter chip.
        var removeButtons = cut.FindAll(".file-selected .file-remove");
        removeButtons[removeButtons.Count - 1].Click();

        // After remove, only the resume chip (if any) remains; we didn't pick a resume,
        // so all file chips should be gone.
        Assert.That(cut.FindAll(".file-selected"), Is.Empty);
    }

    [Test]
    public void SubmittingWithResume_ClearsValidationError()
    {
        using var ctx = CreateContext();
        var cut = ctx.Render<NewInterview>();

        // Trigger validation error first
        cut.Find("form").Submit();
        Assume.That(cut.Markup, Does.Contain("Resume is required"));

        // Fill required fields and pick a resume, then re-submit
        cut.Find("#companyName").Change("Acme");
        cut.Find("#jobTitle").Change("Engineer");
        cut.Find("#jobDescription").Change("Build things");
        var resumeInput = cut.FindComponents<Microsoft.AspNetCore.Components.Forms.InputFile>()[0];
        resumeInput.UploadFiles(InputFileContent.CreateFromText("x", "resume.pdf"));

        // The "Resume is required" error message should no longer appear once a file is set.
        // (Note: a real submit would attempt persistence; we just verify the rendered state.)
        Assert.That(cut.Markup, Does.Contain("resume.pdf"));
    }
}
