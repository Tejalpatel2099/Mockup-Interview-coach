using System.Security.Claims;
using System.Reflection;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MockUp.Components.Pages;
using MockUp.Models;
using MockUp.Services;
using Moq;
using TestContextNUnit = Bunit.BunitContext;

namespace MockUp.Tests.Pages;

[TestFixture]
public class InterviewPreparationTests
{
    private const int TestCustomerId = 42;
    private const string TestUsername = "alice";

    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    private static TestContextNUnit CreateContext(
        InterviewRequest? request,
        InterviewPrepResult? prep,
        IReadOnlyList<Transaction>? transactions = null,
        ServiceAvailability? practiceFeedbackAvailability = null,
        string tierName = "Limited",
        PracticeAnswerFeedbackResult? feedbackResult = null,
        Mock<InterviewRequestService>? requestsMockOverride = null,
        Mock<IInterviewPrepResultStore>? prepStoreMockOverride = null,
        Mock<TransactionDirectoryService>? transactionsMockOverride = null,
        Mock<CustomerServiceUsageService>? serviceUsageMockOverride = null,
        Mock<InterviewAnswerFeedbackService>? answerFeedbackMockOverride = null,
        Mock<IPracticeAnswerFeedbackStore>? practiceFeedbackStoreMockOverride = null,
        bool authorize = true,
        bool includeNameIdentifierClaim = true)
    {
        var ctx = new TestContextNUnit();

        var requestsMock = requestsMockOverride ?? new Mock<InterviewRequestService>(StubConfig());
        if (requestsMockOverride is null)
        {
            requestsMock.Setup(r => r.GetByIdAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(request);
        }
        ctx.Services.AddSingleton(requestsMock.Object);

        var prepMock = prepStoreMockOverride ?? new Mock<IInterviewPrepResultStore>();
        if (prepStoreMockOverride is null)
        {
            prepMock.Setup(p => p.GetByRequestIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(prep);
        }
        ctx.Services.AddSingleton(prepMock.Object);

        var transactionsMock = transactionsMockOverride ?? new Mock<TransactionDirectoryService>(StubConfig());
        transactionsMock.Setup(t => t.GetByInterviewRequestIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(transactions ?? Array.Empty<Transaction>());
        if (transactionsMockOverride is null)
        {
            transactionsMock.Setup(t => t.CreateBatchAsync(It.IsAny<IEnumerable<Transaction>>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);
        }
        ctx.Services.AddSingleton(transactionsMock.Object);

        var serviceUsageMock = serviceUsageMockOverride;
        if (serviceUsageMock is null)
        {
            serviceUsageMock = new Mock<CustomerServiceUsageService>(
                StubConfig(),
                new Mock<ServiceOrProductRepository>(StubConfig()).Object,
                new Mock<MySqlSubscriptionTierService>(StubConfig()).Object,
                transactionsMock.Object);
            practiceFeedbackAvailability ??= new ServiceAvailability
            {
                ServiceId = InterviewPrepServiceIds.PracticeAnswerFeedback,
                Name = "Practice Answer Feedback",
                Value = 4.99m,
                IsAccessible = true,
                MonthlyLimit = 5,
                UsedThisMonth = 0,
                CanRequestNow = true
            };
            serviceUsageMock
                .Setup(s => s.GetServiceAvailabilityAsync(
                    It.IsAny<int>(),
                    InterviewPrepServiceIds.PracticeAnswerFeedback,
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync((practiceFeedbackAvailability, tierName));
        }
        ctx.Services.AddSingleton(serviceUsageMock.Object);

        var answerFeedbackMock = answerFeedbackMockOverride;
        if (answerFeedbackMock is null)
        {
            answerFeedbackMock = new Mock<InterviewAnswerFeedbackService>(StubConfig());
            answerFeedbackMock
                .Setup(s => s.GenerateFeedbackAsync(
                    It.IsAny<int>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string?>(),
                    It.IsAny<string?>(),
                    It.IsAny<string?>(),
                    It.IsAny<string?>(),
                    It.IsAny<string?>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(feedbackResult ?? new PracticeAnswerFeedbackResult
                {
                    OverallBand = "Strong",
                    Strengths = ["Clear opener"],
                    Improvements = ["Use a specific result."],
                    ModelPhrasing = "Specifically, I cut activation time by 30%."
                });
        }
        ctx.Services.AddSingleton(answerFeedbackMock.Object);

        var practiceFeedbackStoreMock = practiceFeedbackStoreMockOverride ?? new Mock<IPracticeAnswerFeedbackStore>();
        if (practiceFeedbackStoreMockOverride is null)
        {
            practiceFeedbackStoreMock
                .Setup(s => s.SaveAsync(It.IsAny<PracticeAnswerFeedbackAttempt>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);
            practiceFeedbackStoreMock
                .Setup(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(false);
        }
        ctx.Services.AddSingleton(practiceFeedbackStoreMock.Object);
        ctx.Services.AddSingleton(new ResumeTextExtractor());

        var authContext = ctx.AddAuthorization();
        if (authorize)
        {
            authContext.SetAuthorized(TestUsername, AuthorizationState.Authorized);
            if (includeNameIdentifierClaim)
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
    public void Render_RequestNotFound_ShowsEmptyState()
    {
        using var ctx = CreateContext(request: null, prep: null);

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 99));

        Assert.That(cut.Markup, Does.Contain("We couldn't find that interview request"));
    }

    [Test]
    public void Render_WhileRequestIsLoading_ShowsLoadingState()
    {
        var requestTask = new TaskCompletionSource<InterviewRequest?>();
        var requestsMock = new Mock<InterviewRequestService>(StubConfig());
        requestsMock
            .Setup(r => r.GetByIdAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Returns(requestTask.Task);

        using var ctx = CreateContext(
            request: null,
            prep: null,
            requestsMockOverride: requestsMock);

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));

        Assert.That(cut.Markup, Does.Contain("Loading your prep"));
        requestTask.SetResult(null);
    }

    [Test]
    public void Render_RequestFoundWithoutPrep_ShowsPlaceholderContent()
    {
        var request = new InterviewRequest
        {
            Id = 1, CustomerId = TestCustomerId,
            CompanyName = "Acme", JobTitle = "Engineer",
            JobDescription = "Build great things", CreatedAt = DateTime.UtcNow,
            ResumeFilename = "resume.pdf"
        };
        var transactions = new List<Transaction>
        {
            new() { InterviewRequestId = 1, ServiceOrProductId = 3 }
        };
        using var ctx = CreateContext(request, prep: null, transactions);

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Acme"));
            Assert.That(cut.Markup, Does.Contain("Engineer"));
            Assert.That(cut.Markup, Does.Contain("Pending"));
            Assert.That(cut.Markup, Does.Contain("This selected section has not been generated yet"));
        });
    }

    [Test]
    public void Render_UnselectedServices_ShowLockedMessage()
    {
        var request = new InterviewRequest
        {
            Id = 1, CustomerId = TestCustomerId,
            CompanyName = "Acme", JobTitle = "Engineer",
            JobDescription = "Build great things", CreatedAt = DateTime.UtcNow,
            ResumeFilename = "resume.pdf"
        };
        var transactions = new List<Transaction>
        {
            new() { InterviewRequestId = 1, ServiceOrProductId = 1 }
        };
        using var ctx = CreateContext(request, prep: null, transactions);

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));

        Assert.That(cut.Markup, Does.Contain("Locked"));
    }

    [Test]
    public void Render_RequestFoundWithPrep_ShowsAiContent()
    {
        var request = new InterviewRequest
        {
            Id = 1, CustomerId = TestCustomerId,
            CompanyName = "Snowflake", JobTitle = "Data Engineer",
            JobDescription = "Build pipelines", CreatedAt = DateTime.UtcNow,
            ResumeFilename = "resume.pdf"
        };
        var prep = new InterviewPrepResult
        {
            InterviewRequestId = 1,
            SelectedServiceIds = InterviewPrepServiceIds.All.ToList(),
            CompanyBrief = "Snowflake builds the data cloud.",
            JobAnalysis = new List<string> { "Python", "SQL", "Data pipelines" },
            TailoredQuestions = new List<TailoredQuestion>
            {
                new() { Question = "Tell me about a challenging pipeline.", Type = "behavioral", Why = "Targets your experience." }
            },
            ResumeAlignment = new List<string> { "Your prior pipeline work fits this role" },
            FitAssessment = new FitAssessment
            {
                Strengths = new List<string> { "5 years SQL" },
                Gaps = new List<string> { "No Snowflake-specific experience" }
            },
            InterviewerQuestions = new List<string> { "What's the team size?" },
            ElevatorPitch = "I'm a data engineer with 5 years of experience..."
        };
        using var ctx = CreateContext(request, prep);

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Snowflake builds the data cloud"));
            Assert.That(cut.Markup, Does.Contain("Python"));
            Assert.That(cut.Markup, Does.Contain("Tell me about a challenging pipeline"));
            Assert.That(cut.Markup, Does.Contain("Your prior pipeline work fits this role"));
            Assert.That(cut.Markup, Does.Contain("5 years SQL"));
            Assert.That(cut.Markup, Does.Contain("No Snowflake-specific experience"));
            Assert.That(cut.Markup, Does.Contain("What's the team size?"));
            Assert.That(cut.Markup, Does.Contain("I'm a data engineer with 5 years"));
        });
    }

    [Test]
    public void Render_RequestFoundWithPrep_ShowsOptionalUploadedMaterials()
    {
        var request = new InterviewRequest
        {
            Id = 1,
            CustomerId = TestCustomerId,
            CompanyName = "Acme & Co.",
            JobTitle = "Engineer",
            JobDescription = "Build great things",
            CreatedAt = DateTime.UtcNow,
            ResumeFilename = "resume.docx",
            CoverLetterFilename = "cover-letter.txt",
            JobListingUrl = "https://example.com/jobs/1"
        };
        using var ctx = CreateContext(request, prep: null, transactions: Array.Empty<Transaction>());

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Cover letter"));
            Assert.That(cut.Markup, Does.Contain("cover-letter.txt"));
            Assert.That(cut.Markup, Does.Contain("https://example.com/jobs/1"));
            Assert.That(cut.Find(".prep-company-logo-img").GetAttribute("src"), Is.EqualTo("https://www.google.com/s2/favicons?sz=128&domain=acmeco.com"));
        });
    }

    [Test]
    public void Render_QuestionTypePill_UsesBehavioralClass()
    {
        var request = new InterviewRequest
        {
            Id = 1, CustomerId = TestCustomerId,
            CompanyName = "Acme", JobTitle = "Engineer",
            JobDescription = "x", CreatedAt = DateTime.UtcNow,
            ResumeFilename = "resume.pdf"
        };
        var prep = new InterviewPrepResult
        {
            InterviewRequestId = 1,
            SelectedServiceIds = [InterviewPrepServiceIds.PracticeQuestions],
            TailoredQuestions = new List<TailoredQuestion>
            {
                new() { Question = "Behavior?", Type = "behavioral", Why = "" },
                new() { Question = "Tech?", Type = "technical", Why = "" },
                new() { Question = "Case?", Type = "case", Why = "" }
            }
        };
        using var ctx = CreateContext(request, prep);

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("question-type-behavioral"));
            Assert.That(cut.Markup, Does.Contain("question-type-technical"));
            Assert.That(cut.Markup, Does.Contain("question-type-case"));
        });
    }

    [Test]
    public void Render_QuestionTypePill_UsesOtherClass_ForUnknownOrBlankType()
    {
        var request = PrepRequest();
        var prep = new InterviewPrepResult
        {
            InterviewRequestId = 1,
            SelectedServiceIds = [InterviewPrepServiceIds.PracticeQuestions],
            TailoredQuestions = new List<TailoredQuestion>
            {
                new() { Question = "Unknown?", Type = "culture", Why = "Custom type." },
                new() { Question = "Blank?", Type = " ", Why = "" }
            }
        };
        using var ctx = CreateContext(request, prep);

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("question-type-other"));
            Assert.That(cut.Markup, Does.Contain(">Question<"));
        });
    }

    [Test]
    public void Render_SelectedServiceWithoutGeneratedContent_ShowsDetailedPlaceholder()
    {
        var request = PrepRequest();
        var prep = new InterviewPrepResult
        {
            InterviewRequestId = 1,
            SelectedServiceIds = [InterviewPrepServiceIds.CompanyBrief],
            CompanyBrief = "",
            JobAnalysis = [],
            TailoredQuestions = [],
            ResumeAlignment = [],
            InterviewerQuestions = []
        };
        using var ctx = CreateContext(request, prep, transactions: Array.Empty<Transaction>());

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));

        Assert.That(cut.Markup, Does.Contain("This selected section did not return content. Try starting another interview request with more role or resume detail."));
    }

    [Test]
    public void Render_WhenPrepStoreThrows_FallsBackToPendingPlaceholder()
    {
        var prepStoreMock = new Mock<IInterviewPrepResultStore>();
        prepStoreMock.Setup(p => p.GetByRequestIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("prep unavailable"));

        using var ctx = CreateContext(PrepRequest(), prep: null, practiceFeedbackStoreMockOverride: null);
        ctx.Services.AddSingleton(prepStoreMock.Object);

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));

        Assert.That(cut.Markup, Does.Contain("This selected section has not been generated yet"));
    }

    [Test]
    public void Render_WhenCustomerClaimIsMissing_ShowsRequestNotFoundState()
    {
        using var ctx = CreateContext(PrepRequest(), PrepWithQuestion(), authorize: true, includeNameIdentifierClaim: false);

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));

        Assert.That(cut.Markup, Does.Contain("We couldn't find that interview request"));
    }

    [Test]
    public void SubmitPracticeAnswer_WhenAllowed_GeneratesFeedbackAndPersistsTransaction()
    {
        var request = PrepRequest();
        var prep = PrepWithQuestion();
        var callOrder = new List<string>();
        var transactionsMock = new Mock<TransactionDirectoryService>(StubConfig());
        transactionsMock
            .Setup(t => t.CreateBatchAsync(It.IsAny<IEnumerable<Transaction>>(), It.IsAny<CancellationToken>()))
            .Callback(() => callOrder.Add("transaction"))
            .Returns(Task.CompletedTask);
        var serviceUsageMock = CreateServiceUsageMock(new ServiceAvailability
        {
            ServiceId = InterviewPrepServiceIds.PracticeAnswerFeedback,
            Name = "Practice Answer Feedback",
            Value = 4.99m,
            IsAccessible = true,
            MonthlyLimit = 5,
            UsedThisMonth = 1,
            CanRequestNow = true
        });
        var answerFeedbackMock = new Mock<InterviewAnswerFeedbackService>(StubConfig());
        answerFeedbackMock
            .Setup(s => s.GenerateFeedbackAsync(
                TestCustomerId,
                "Tell me about a launch.",
                "I led a launch that improved activation.",
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PracticeAnswerFeedbackResult
            {
                OverallBand = "Strong",
                Strengths = ["Strong opener"],
                Improvements = ["Quantify the result."],
                ModelPhrasing = "Specifically, I shipped X in Y weeks."
            });
        var practiceFeedbackStoreMock = new Mock<IPracticeAnswerFeedbackStore>();
        practiceFeedbackStoreMock
            .Setup(s => s.SaveAsync(
                It.IsAny<PracticeAnswerFeedbackAttempt>(),
                It.IsAny<CancellationToken>()))
            .Callback(() => callOrder.Add("save"))
            .Returns(Task.CompletedTask);
        using var ctx = CreateContext(
            request,
            prep,
            transactionsMockOverride: transactionsMock,
            serviceUsageMockOverride: serviceUsageMock,
            answerFeedbackMockOverride: answerFeedbackMock,
            practiceFeedbackStoreMockOverride: practiceFeedbackStoreMock);

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));
        cut.Find(".practice-toggle-btn").Click();
        cut.Find(".practice-textarea").Input("I led a launch that improved activation.");
        cut.Find(".practice-submit-btn").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Strong opener"));
            Assert.That(cut.Markup, Does.Contain("Quantify the result."));
            Assert.That(cut.Markup, Does.Contain("Specifically, I shipped X in Y weeks."));
            Assert.That(cut.Markup, Does.Contain("band-strong"));
            Assert.That(callOrder, Is.EqualTo(new[] { "save", "transaction" }));
            serviceUsageMock.Verify(s => s.GetServiceAvailabilityAsync(
                TestCustomerId,
                InterviewPrepServiceIds.PracticeAnswerFeedback,
                It.IsAny<CancellationToken>()), Times.Once);
            practiceFeedbackStoreMock.Verify(s => s.SaveAsync(
                It.Is<PracticeAnswerFeedbackAttempt>(attempt =>
                    attempt.CustomerId == TestCustomerId &&
                    attempt.InterviewRequestId == 1 &&
                    attempt.QuestionIndex == 0 &&
                    attempt.QuestionText == "Tell me about a launch." &&
                    attempt.AnswerText == "I led a launch that improved activation." &&
                    attempt.OverallBand == "Strong" &&
                    attempt.Strengths.SequenceEqual(new[] { "Strong opener" }) &&
                    attempt.Improvements.SequenceEqual(new[] { "Quantify the result." }) &&
                    attempt.ModelPhrasing == "Specifically, I shipped X in Y weeks." &&
                    attempt.ServiceId == InterviewPrepServiceIds.PracticeAnswerFeedback),
                It.IsAny<CancellationToken>()), Times.Once);
            transactionsMock.Verify(t => t.CreateBatchAsync(
                It.Is<IEnumerable<Transaction>>(transactions =>
                    transactions.Single().CustomerId == TestCustomerId &&
                    transactions.Single().ServiceOrProductId == InterviewPrepServiceIds.PracticeAnswerFeedback &&
                    transactions.Single().InterviewRequestId == 1 &&
                    transactions.Single().QuantityUsed == 1 &&
                    transactions.Single().ValueAtTime == 4.99m &&
                    transactions.Single().TierAtTime == "Limited"),
                It.IsAny<CancellationToken>()), Times.Once);
        });
    }

    [Test]
    public void SubmitPracticeAnswer_WhenFeedbackBandIsNeedsWork_Ok_OrExcellent_MapsBandCss()
    {
        foreach (var (band, css) in new[]
                 {
                     ("Needs Work", "band-needswork"),
                     ("Ok", "band-ok"),
                     ("Excellent", "band-excellent")
                 })
        {
            var answerFeedbackMock = new Mock<InterviewAnswerFeedbackService>(StubConfig());
            answerFeedbackMock
                .Setup(s => s.GenerateFeedbackAsync(
                    It.IsAny<int>(),
                    It.IsAny<string>(),
                    It.IsAny<string>(),
                    It.IsAny<string?>(),
                    It.IsAny<string?>(),
                    It.IsAny<string?>(),
                    It.IsAny<string?>(),
                    It.IsAny<string?>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(new PracticeAnswerFeedbackResult
                {
                    OverallBand = band
                });

            using var ctx = CreateContext(
                PrepRequest(),
                PrepWithQuestion(),
                answerFeedbackMockOverride: answerFeedbackMock);

            var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));
            cut.Find(".practice-toggle-btn").Click();
            cut.Find(".practice-submit-btn").Click();

            cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain(css)));
        }
    }

    [Test]
    public void SubmitPracticeAnswer_TryAgain_ResetsFeedbackAndKeepsPracticeOpen()
    {
        using var ctx = CreateContext(PrepRequest(), PrepWithQuestion());

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));
        cut.Find(".practice-toggle-btn").Click();
        cut.Find(".practice-textarea").Input("I led a launch.");
        cut.Find(".practice-submit-btn").Click();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Try again")));
        cut.FindAll(".practice-toggle-btn").Single(button => button.TextContent.Contains("Try again")).Click();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Not.Contain("Try again"));
            Assert.That(cut.FindAll(".practice-textarea"), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void SubmitPracticeAnswer_WhenMongoSaveFails_ShowsErrorAndDoesNotPersistTransaction()
    {
        var transactionsMock = new Mock<TransactionDirectoryService>(StubConfig());
        var serviceUsageMock = CreateServiceUsageMock(new ServiceAvailability
        {
            ServiceId = InterviewPrepServiceIds.PracticeAnswerFeedback,
            Name = "Practice Answer Feedback",
            Value = 4.99m,
            IsAccessible = true,
            MonthlyLimit = 5,
            UsedThisMonth = 1,
            CanRequestNow = true
        });
        var practiceFeedbackStoreMock = new Mock<IPracticeAnswerFeedbackStore>();
        practiceFeedbackStoreMock
            .Setup(s => s.SaveAsync(It.IsAny<PracticeAnswerFeedbackAttempt>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Mongo unavailable"));
        using var ctx = CreateContext(
            PrepRequest(),
            PrepWithQuestion(),
            transactionsMockOverride: transactionsMock,
            serviceUsageMockOverride: serviceUsageMock,
            practiceFeedbackStoreMockOverride: practiceFeedbackStoreMock);

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));
        cut.Find(".practice-toggle-btn").Click();
        cut.Find(".practice-textarea").Input("My answer.");
        cut.Find(".practice-submit-btn").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("We couldn't save your feedback attempt"));
            transactionsMock.Verify(t => t.CreateBatchAsync(
                It.IsAny<IEnumerable<Transaction>>(),
                It.IsAny<CancellationToken>()), Times.Never);
        });
    }

    [Test]
    public void SubmitPracticeAnswer_WhenTransactionFails_DeletesSavedAttemptAndShowsError()
    {
        const string savedAttemptId = "507f1f77bcf86cd799439011";
        var transactionsMock = new Mock<TransactionDirectoryService>(StubConfig());
        transactionsMock
            .Setup(t => t.CreateBatchAsync(It.IsAny<IEnumerable<Transaction>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Transaction failed"));
        var serviceUsageMock = CreateServiceUsageMock(new ServiceAvailability
        {
            ServiceId = InterviewPrepServiceIds.PracticeAnswerFeedback,
            Name = "Practice Answer Feedback",
            Value = 4.99m,
            IsAccessible = true,
            MonthlyLimit = 5,
            UsedThisMonth = 1,
            CanRequestNow = true
        });
        var practiceFeedbackStoreMock = new Mock<IPracticeAnswerFeedbackStore>();
        practiceFeedbackStoreMock
            .Setup(s => s.SaveAsync(It.IsAny<PracticeAnswerFeedbackAttempt>(), It.IsAny<CancellationToken>()))
            .Callback<PracticeAnswerFeedbackAttempt, CancellationToken>((attempt, _) => attempt.Id = savedAttemptId)
            .Returns(Task.CompletedTask);
        practiceFeedbackStoreMock
            .Setup(s => s.DeleteAsync(savedAttemptId, TestCustomerId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        using var ctx = CreateContext(
            PrepRequest(),
            PrepWithQuestion(),
            transactionsMockOverride: transactionsMock,
            serviceUsageMockOverride: serviceUsageMock,
            practiceFeedbackStoreMockOverride: practiceFeedbackStoreMock);

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));
        cut.Find(".practice-toggle-btn").Click();
        cut.Find(".practice-textarea").Input("My answer.");
        cut.Find(".practice-submit-btn").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("We couldn't save your feedback attempt"));
            practiceFeedbackStoreMock.Verify(s => s.DeleteAsync(
                savedAttemptId,
                TestCustomerId,
                It.IsAny<CancellationToken>()), Times.Once);
        });
    }

    [Test]
    public void SubmitPracticeAnswer_WhenLimitReached_ShowsUpgradeAndDoesNotPersistTransaction()
    {
        var transactionsMock = new Mock<TransactionDirectoryService>(StubConfig());
        var serviceUsageMock = CreateServiceUsageMock(new ServiceAvailability
        {
            ServiceId = InterviewPrepServiceIds.PracticeAnswerFeedback,
            Name = "Practice Answer Feedback",
            Value = 4.99m,
            IsAccessible = true,
            MonthlyLimit = 2,
            UsedThisMonth = 2,
            CanRequestNow = false,
            UnavailableReason = "Monthly limit reached"
        });
        var answerFeedbackMock = new Mock<InterviewAnswerFeedbackService>(StubConfig());
        var practiceFeedbackStoreMock = new Mock<IPracticeAnswerFeedbackStore>();
        using var ctx = CreateContext(
            PrepRequest(),
            PrepWithQuestion(),
            transactionsMockOverride: transactionsMock,
            serviceUsageMockOverride: serviceUsageMock,
            answerFeedbackMockOverride: answerFeedbackMock,
            practiceFeedbackStoreMockOverride: practiceFeedbackStoreMock);

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));
        cut.Find(".practice-toggle-btn").Click();
        cut.Find(".practice-textarea").Input("My answer.");
        cut.Find(".practice-submit-btn").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("You've used all your feedback sessions this month"));
            answerFeedbackMock.Verify(s => s.GenerateFeedbackAsync(
                It.IsAny<int>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>()), Times.Never);
            transactionsMock.Verify(t => t.CreateBatchAsync(
                It.IsAny<IEnumerable<Transaction>>(),
                It.IsAny<CancellationToken>()), Times.Never);
            practiceFeedbackStoreMock.Verify(s => s.SaveAsync(
                It.IsAny<PracticeAnswerFeedbackAttempt>(),
                It.IsAny<CancellationToken>()), Times.Never);
        });
    }

    private static Mock<CustomerServiceUsageService> CreateServiceUsageMock(
        ServiceAvailability? availability,
        string tierName = "Limited")
    {
        var mock = new Mock<CustomerServiceUsageService>(
            StubConfig(),
            new Mock<ServiceOrProductRepository>(StubConfig()).Object,
            new Mock<MySqlSubscriptionTierService>(StubConfig()).Object,
            new Mock<TransactionDirectoryService>(StubConfig()).Object);
        mock.Setup(s => s.GetServiceAvailabilityAsync(
                It.IsAny<int>(),
                InterviewPrepServiceIds.PracticeAnswerFeedback,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((availability, tierName));
        return mock;
    }

    [Test]
    public void VoiceTranscription_WhenSpeechSupported_ShowsMicButtonAfterExpanding()
    {
        using var ctx = CreateContext(PrepRequest(), PrepWithQuestion());
        ctx.JSInterop.Setup<bool>("eval", "'SpeechRecognition' in window || 'webkitSpeechRecognition' in window").SetResult(true);

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));
        cut.Find(".practice-toggle-btn").Click();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll(".mic-btn"), Is.Not.Empty));
    }

    [Test]
    public async Task VoiceTranscription_OnFirstRender_InvokesBrowserSpeechDetection()
    {
        using var ctx = CreateContext(PrepRequest(), PrepWithQuestion());
        ctx.JSInterop.Setup<bool>("eval", "'SpeechRecognition' in window || 'webkitSpeechRecognition' in window").SetResult(true);

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));
        await cut.InvokeAsync(() => Task.CompletedTask);

        var invocation = ctx.JSInterop.VerifyInvoke("eval");
        Assert.That(invocation.Arguments, Has.Count.EqualTo(1));
        Assert.That(invocation.Arguments[0]?.ToString(), Does.Contain("SpeechRecognition"));
    }

    [Test]
    public async Task VoiceTranscription_WhenSpeechUnsupported_SetsSupportFalse()
    {
        using var ctx = CreateContext(PrepRequest(), PrepWithQuestion());
        ctx.JSInterop.Setup<bool>("eval", "'SpeechRecognition' in window || 'webkitSpeechRecognition' in window").SetResult(false);

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));
        await cut.InvokeAsync(() => Task.CompletedTask);

        Assert.That(GetSpeechSupportedState(cut.Instance), Is.False);
    }

    [Test]
    public async Task VoiceTranscription_WhenSpeechDetectionThrows_SetsSupportFalse()
    {
        using var ctx = CreateContext(PrepRequest(), PrepWithQuestion());
        ctx.JSInterop.Setup<bool>("eval", "'SpeechRecognition' in window || 'webkitSpeechRecognition' in window").SetException(new InvalidOperationException("blocked"));

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));
        await cut.InvokeAsync(() => Task.CompletedTask);

        Assert.That(GetSpeechSupportedState(cut.Instance), Is.False);
    }

    [Test]
    public async Task VoiceTranscription_WhenSpeechSupported_SetsSupportTrue()
    {
        using var ctx = CreateContext(PrepRequest(), PrepWithQuestion());
        ctx.JSInterop.Setup<bool>("eval", "'SpeechRecognition' in window || 'webkitSpeechRecognition' in window").SetResult(true);

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));
        await cut.InvokeAsync(() => Task.CompletedTask);

        Assert.That(GetSpeechSupportedState(cut.Instance), Is.True);
    }

    [Test]
    public async Task VoiceTranscription_WhenUnsupported_ShowsDisabledFallbackMic()
    {
        using var ctx = CreateContext(PrepRequest(), PrepWithQuestion());
        ctx.JSInterop.Setup<bool>("eval", "'SpeechRecognition' in window || 'webkitSpeechRecognition' in window").SetResult(false);

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));
        cut.Find(".practice-toggle-btn").Click();
        await cut.InvokeAsync(() => Task.CompletedTask);

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Voice input is not supported in this browser"));
            Assert.That(cut.Find(".mic-btn.unsupported").HasAttribute("disabled"), Is.True);
        });
    }

    [Test]
    public void SubmitPracticeAnswer_WhileAwaitingFeedback_ShowsAnalyzingState()
    {
        var feedbackTask = new TaskCompletionSource<PracticeAnswerFeedbackResult>();
        var answerFeedbackMock = new Mock<InterviewAnswerFeedbackService>(StubConfig());
        answerFeedbackMock
            .Setup(s => s.GenerateFeedbackAsync(
                It.IsAny<int>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>()))
            .Returns(feedbackTask.Task);
        using var ctx = CreateContext(
            PrepRequest(),
            PrepWithQuestion(),
            answerFeedbackMockOverride: answerFeedbackMock);

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));
        cut.Find(".practice-toggle-btn").Click();
        cut.Find(".practice-submit-btn").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Analyzing your answer"));
            Assert.That(cut.Find(".practice-submit-btn").TextContent, Does.Contain("Getting feedback"));
        });

        feedbackTask.SetResult(new PracticeAnswerFeedbackResult { OverallBand = "Strong" });
        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("band-strong")));
    }

    [Test]
    public void SubmitPracticeAnswer_WhenDeleteRollbackFails_StillShowsError()
    {
        const string savedAttemptId = "507f1f77bcf86cd799439011";
        var transactionsMock = new Mock<TransactionDirectoryService>(StubConfig());
        transactionsMock
            .Setup(t => t.CreateBatchAsync(It.IsAny<IEnumerable<Transaction>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Transaction failed"));
        var serviceUsageMock = CreateServiceUsageMock(new ServiceAvailability
        {
            ServiceId = InterviewPrepServiceIds.PracticeAnswerFeedback,
            Name = "Practice Answer Feedback",
            Value = 4.99m,
            IsAccessible = true,
            MonthlyLimit = 5,
            UsedThisMonth = 1,
            CanRequestNow = true
        });
        var practiceFeedbackStoreMock = new Mock<IPracticeAnswerFeedbackStore>();
        practiceFeedbackStoreMock
            .Setup(s => s.SaveAsync(It.IsAny<PracticeAnswerFeedbackAttempt>(), It.IsAny<CancellationToken>()))
            .Callback<PracticeAnswerFeedbackAttempt, CancellationToken>((attempt, _) => attempt.Id = savedAttemptId)
            .Returns(Task.CompletedTask);
        practiceFeedbackStoreMock
            .Setup(s => s.DeleteAsync(savedAttemptId, TestCustomerId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Delete failed"));
        using var ctx = CreateContext(
            PrepRequest(),
            PrepWithQuestion(),
            transactionsMockOverride: transactionsMock,
            serviceUsageMockOverride: serviceUsageMock,
            practiceFeedbackStoreMockOverride: practiceFeedbackStoreMock);

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));
        cut.Find(".practice-toggle-btn").Click();
        cut.Find(".practice-textarea").Input("My answer.");
        cut.Find(".practice-submit-btn").Click();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("We couldn't save your feedback attempt")));
    }

    [Test]
    public async Task VoiceTranscription_StartAndStopSpeech_UpdatesAnswerAndResetsRecordingState()
    {
        using var ctx = CreateContext(PrepRequest(), PrepWithQuestion());
        ctx.JSInterop.Setup<bool>("eval", "'SpeechRecognition' in window || 'webkitSpeechRecognition' in window").SetResult(true);
        ctx.JSInterop.Setup<string>("startSpeechRecognition", "practice-textarea-0").SetResult("spoken words");
        ctx.JSInterop.SetupVoid("stopSpeechRecognition").SetVoidResult();

        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));
        await cut.InvokeAsync(() => Task.CompletedTask);

        await cut.InvokeAsync(() => InvokePrivateAsync(cut.Instance, "ToggleSpeechAsync", 0));
        Assert.Multiple(() =>
        {
            Assert.That(GetPrivateField<int>(cut.Instance, "_recordingIndex"), Is.EqualTo(-1));
            Assert.That(GetPrivateDictionary<int, string>(cut.Instance, "_practiceAnswers")[0], Is.EqualTo("spoken words"));
        });

        SetPrivateField(cut.Instance, "_recordingIndex", 0);
        await cut.InvokeAsync(() => InvokePrivateAsync(cut.Instance, "ToggleSpeechAsync", 0));

        Assert.That(GetPrivateField<int>(cut.Instance, "_recordingIndex"), Is.EqualTo(-1));
    }

    [Test]
    public void PrivateHelpers_CoverStaticAndInstanceBranches()
    {
        using var ctx = CreateContext(PrepRequest(), PrepWithQuestion());
        var cut = ctx.Render<InterviewPreparation>(p => p.Add(c => c.Id, 1));

        SetPrivateField(cut.Instance, "_prep", new InterviewPrepResult { SelectedServiceIds = [InterviewPrepServiceIds.CompanyBrief] });
        SetPrivateField(cut.Instance, "_transactions", Array.Empty<Transaction>());

        Assert.Multiple(() =>
        {
            Assert.That(InvokeStatic<string>(typeof(InterviewPreparation), "BandCssClass", " strong "), Is.EqualTo("band-strong"));
            Assert.That(InvokeStatic<string>(typeof(InterviewPreparation), "BandCssClass", "mystery"), Is.EqualTo(string.Empty));
            Assert.That(InvokeStatic<string>(typeof(InterviewPreparation), "QuestionTypeClass", " technical "), Is.EqualTo("question-type-technical"));
            Assert.That(InvokeStatic<string>(typeof(InterviewPreparation), "QuestionTypeClass", "other"), Is.EqualTo("question-type-other"));
            Assert.That(InvokeStatic<string>(typeof(InterviewPreparation), "GetFileIcon", "resume.pdf"), Is.Not.Empty);
            Assert.That(InvokeStatic<string>(typeof(InterviewPreparation), "GetFileIcon", "resume.doc"), Is.Not.Empty);
            Assert.That(InvokeStatic<string>(typeof(InterviewPreparation), "GetFileIcon", "resume.txt"), Is.Not.Empty);
            Assert.That(InvokeStatic<string>(typeof(InterviewPreparation), "GetFileIcon", "resume.png"), Is.Not.Empty);
            Assert.That(InvokeStatic<string>(typeof(InterviewPreparation), "CompanyInitial", " acme "), Is.EqualTo("A"));
            Assert.That(InvokeStatic<string>(typeof(InterviewPreparation), "CompanyInitial", " "), Is.EqualTo("?"));
            Assert.That(InvokeStatic<string>(typeof(InterviewPreparation), "LogoUrl", "Acme Inc"), Is.EqualTo("https://www.google.com/s2/favicons?sz=128&domain=acmeinc.com"));
            Assert.That(InvokeStatic<string>(typeof(InterviewPreparation), "LogoUrl", " "), Is.EqualTo(string.Empty));
            Assert.That(InvokeStatic<string>(typeof(InterviewPreparation), "InferDomain", "Acme & Co."), Is.EqualTo("acmeco.com"));
            Assert.That(InvokeStatic<string>(typeof(InterviewPreparation), "InferDomain", "!!!"), Is.EqualTo(string.Empty));
            Assert.That(InvokePrivate<bool>(cut.Instance, "ShouldShowGenerated", InterviewPrepServiceIds.CompanyBrief, true), Is.True);
            Assert.That(InvokePrivate<bool>(cut.Instance, "ShouldShowGenerated", InterviewPrepServiceIds.JobSummary, false), Is.False);
            Assert.That(InvokePrivate<string>(cut.Instance, "ServiceBadgeClass", InterviewPrepServiceIds.CompanyBrief), Is.EqualTo("status-badge-pending"));
            Assert.That(InvokePrivate<string>(cut.Instance, "ServiceBadgeText", InterviewPrepServiceIds.JobSummary), Is.EqualTo("Locked"));
            Assert.That(InvokePrivate<string>(cut.Instance, "ServicePlaceholderText", InterviewPrepServiceIds.JobSummary), Is.EqualTo("This section was not selected for this interview request."));
        });
    }

    private static bool GetSpeechSupportedState(InterviewPreparation page)
    {
        var field = typeof(InterviewPreparation).GetField("_speechSupported",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        return (bool)(field?.GetValue(page) ?? false);
    }

    private static Dictionary<TKey, TValue> GetPrivateDictionary<TKey, TValue>(InterviewPreparation page, string fieldName)
        where TKey : notnull
    {
        var field = typeof(InterviewPreparation).GetField(fieldName,
            BindingFlags.Instance | BindingFlags.NonPublic);
        return (Dictionary<TKey, TValue>)(field?.GetValue(page) ?? throw new InvalidOperationException($"Missing {fieldName}."));
    }

    private static T GetPrivateField<T>(InterviewPreparation page, string fieldName)
    {
        var field = typeof(InterviewPreparation).GetField(fieldName,
            BindingFlags.Instance | BindingFlags.NonPublic);
        return (T)(field?.GetValue(page) ?? throw new InvalidOperationException($"Missing {fieldName}."));
    }

    private static void SetPrivateField(object instance, string fieldName, object? value)
    {
        var field = instance.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(field, Is.Not.Null, $"Expected field {fieldName}.");
        field!.SetValue(instance, value);
    }

    private static T InvokeStatic<T>(Type type, string methodName, params object?[] args)
    {
        var method = type.GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static);
        Assert.That(method, Is.Not.Null, $"Expected private static method {methodName}.");
        return (T)method!.Invoke(null, args)!;
    }

    private static T InvokePrivate<T>(object instance, string methodName, params object?[] args)
    {
        var method = instance.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(method, Is.Not.Null, $"Expected private instance method {methodName}.");
        return (T)method!.Invoke(instance, args)!;
    }

    private static async Task InvokePrivateAsync(object instance, string methodName, params object?[] args)
    {
        var method = instance.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(method, Is.Not.Null, $"Expected private instance method {methodName}.");
        var task = (Task?)method!.Invoke(instance, args);
        Assert.That(task, Is.Not.Null);
        await task!;
    }


    private static InterviewRequest PrepRequest() => new()
    {
        Id = 1,
        CustomerId = TestCustomerId,
        CompanyName = "Acme",
        JobTitle = "Engineer",
        JobDescription = "Build things",
        CreatedAt = DateTime.UtcNow,
        ResumeFilename = "resume.pdf"
    };

    private static InterviewPrepResult PrepWithQuestion() => new()
    {
        InterviewRequestId = 1,
        SelectedServiceIds = [InterviewPrepServiceIds.PracticeQuestions],
        TailoredQuestions =
        [
            new TailoredQuestion
            {
                Question = "Tell me about a launch.",
                Type = "behavioral",
                Why = "Tests impact."
            }
        ]
    };
}
