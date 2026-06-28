using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MockUp.Models;
using OpenAI.Chat;

namespace MockUp.Services;

/// <summary>
/// Calls OpenAI to produce a tailored interview-prep payload for a submitted request.
/// Returns null when no API key is configured (graceful fallback to placeholder UI).
/// </summary>
public class InterviewPrepGenerator
{
    private const string ModelName = "gpt-4o-mini";
    private const int MaxResumeChars = 8000;
    private const int MaxJdChars = 6000;

    private readonly string? _apiKey;
    private readonly ResumeTextExtractor _extractor;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public InterviewPrepGenerator(IConfiguration configuration, ResumeTextExtractor extractor)
    {
        // Allow either OPENAI_API_KEY env var or a configuration entry of the same name.
        _apiKey = configuration["OPENAI_API_KEY"]
            ?? Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        _extractor = extractor;
    }

    /// <summary>True when an OPENAI_API_KEY is available; callers can short-circuit if false.</summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_apiKey);

    public virtual Task<InterviewPrepResult?> GenerateAsync(
        InterviewRequest request,
        CancellationToken cancellationToken = default)
        => GenerateAsync(request, InterviewPrepServiceIds.All, cancellationToken);

    public virtual async Task<InterviewPrepResult?> GenerateAsync(
        InterviewRequest request,
        IReadOnlyCollection<int> selectedServiceIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!IsConfigured)
        {
            return null;
        }

        var resumeText = TruncateForPrompt(_extractor.Extract(request.ResumeFilename, request.ResumeData), MaxResumeChars);
        var coverLetterText = (request.CoverLetterFilename is not null && request.CoverLetterData is not null)
            ? TruncateForPrompt(_extractor.Extract(request.CoverLetterFilename, request.CoverLetterData), MaxResumeChars)
            : null;
        var requestedServiceIds = NormalizeSelectedServiceIds(selectedServiceIds);
        var prompt = BuildPrompt(request, resumeText, coverLetterText, requestedServiceIds);

        var responseJson = await CompletePromptAsync(prompt, cancellationToken);
        return ParseResponse(responseJson, request.Id, requestedServiceIds);
    }

    protected virtual async Task<string> CompletePromptAsync(string prompt, CancellationToken cancellationToken)
    {
        var client = new ChatClient(model: ModelName, apiKey: _apiKey);
        var options = new ChatCompletionOptions
        {
            ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat()
        };

        var completion = await client.CompleteChatAsync(
            new ChatMessage[]
            {
                new SystemChatMessage("You are a senior interview coach with deep knowledge of how hiring managers evaluate candidates in behavioral and technical interviews, and what separates a confident interview narrative from a forgettable one. You help students prepare for one specific job interview by analyzing their resume against the job description and producing concrete, honest, role-specific guidance - never generic advice. You do not invent specific facts about the company; if uncertain, speak in general terms. You always respond with valid JSON matching the requested schema."),
                new UserChatMessage(prompt)
            },
            options,
            cancellationToken);

        return completion.Value.Content[0].Text;
    }

    private static string BuildPrompt(
        InterviewRequest request,
        string resumeText,
        string? coverLetterText,
        IReadOnlyCollection<int> selectedServiceIds)
    {
        var jd = TruncateForPrompt(request.JobDescription, MaxJdChars);

        var sb = new StringBuilder();
        sb.AppendLine("Generate interview-prep content for the candidate below.");
        sb.AppendLine("Only fill the JSON fields for the selected service IDs listed below. For every unselected service, return the matching field as an empty string, empty array, or null as appropriate.");
        sb.AppendLine("Selected service IDs:");
        foreach (var serviceId in selectedServiceIds)
        {
            sb.AppendLine($"- {serviceId}: {ServiceName(serviceId)}");
        }
        sb.AppendLine();
        sb.AppendLine("Return JSON with this exact shape:");
        sb.AppendLine("{");
        sb.AppendLine($"  \"companyBrief\": \"Only if service {InterviewPrepServiceIds.CompanyBrief} is selected: 2-4 careful sentences about the company: what they do, mission or product area if known, and interview context candidates should verify.\",");
        sb.AppendLine($"  \"jobAnalysis\": [\"Only if service {InterviewPrepServiceIds.JobSummary} is selected: 3-6 short bullet points listing the key skills, themes, and focus areas extracted from the job description.\"],");
        sb.AppendLine("  \"tailoredQuestions\": [");
        sb.AppendLine("    {");
        sb.AppendLine($"      \"question\": \"Only if service {InterviewPrepServiceIds.PracticeQuestions} is selected: the question text\",");
        sb.AppendLine("      \"type\": \"behavioral | technical | case\",");
        sb.AppendLine("      \"why\": \"1-2 sentences on why this question is relevant for this role and candidate\"");
        sb.AppendLine("    }");
        sb.AppendLine("  ],");
        sb.AppendLine($"  \"resumeAlignment\": [\"Only if service {InterviewPrepServiceIds.ResumeTalkingPoints} is selected: 2-4 short talking points pulled from the candidate's resume that align with the role.\"],");
        sb.AppendLine("  \"fitAssessment\": {");
        sb.AppendLine($"    \"strengths\": [\"Only if service {InterviewPrepServiceIds.FitAnalysis} is selected: 1-4 specific resume points that align with this role. ALWAYS include at least one strength even when overall fit is weak - find a transferable skill, foundational experience, or relevant adjacent work the candidate can anchor on. Gaps stay separate; this list is for confidence anchors.\"],");
        sb.AppendLine($"    \"gaps\": [\"Only if service {InterviewPrepServiceIds.FitAnalysis} is selected: 2-4 specific gaps between the resume and the role's requirements that the candidate should be ready to address\"]");
        sb.AppendLine("  },");
        sb.AppendLine($"  \"interviewerQuestions\": [\"Only if service {InterviewPrepServiceIds.InterviewerQuestions} is selected: 3-5 sharp, role-specific questions the candidate should ask the interviewer at the end of the interview\"],");
        sb.AppendLine($"  \"elevatorPitch\": \"Only if service {InterviewPrepServiceIds.ElevatorPitch} is selected: a 60-90 word 'tell me about yourself' answer tailored to this role, written from the candidate's first-person point of view\"");
        sb.AppendLine("}");
        sb.AppendLine();
        if (selectedServiceIds.Contains(InterviewPrepServiceIds.PracticeQuestions))
        {
            sb.AppendLine("Generate 5-7 tailored questions covering a mix of behavioral, technical, and (where relevant) case types.");
        }
        sb.AppendLine("Tone: practical, concise, no fluff. Address the candidate as 'you' (except for the elevatorPitch, which is written from the candidate's first-person 'I' point of view).");
        sb.AppendLine("Be honest about gaps - don't sugarcoat. Real preparation requires knowing what to address.");
        sb.AppendLine("If the resume text is empty or low-signal, return an empty resumeAlignment array when resume talking points are selected. If fit analysis is selected, fitAssessment.strengths must still contain at least one transferable strength (e.g., 'foundational programming experience'); use the most generic strength if needed but never leave it empty.");
        sb.AppendLine();
        sb.AppendLine("--- Candidate input ---");
        sb.AppendLine($"Company name: {request.CompanyName}");
        sb.AppendLine($"Job title: {request.JobTitle}");
        sb.AppendLine();
        sb.AppendLine("Job description:");
        sb.AppendLine(jd);
        sb.AppendLine();
        sb.AppendLine("Candidate resume:");
        sb.AppendLine(string.IsNullOrWhiteSpace(resumeText) ? "[no resume text available]" : resumeText);

        if (!string.IsNullOrWhiteSpace(coverLetterText))
        {
            sb.AppendLine();
            sb.AppendLine("Cover letter:");
            sb.AppendLine(coverLetterText);
        }

        return sb.ToString();
    }

    private static InterviewPrepResult ParseResponse(
        string responseJson,
        int requestId,
        IReadOnlyCollection<int> selectedServiceIds)
    {
        var dto = JsonSerializer.Deserialize<AiResponseDto>(responseJson, JsonOptions)
            ?? new AiResponseDto();

        return new InterviewPrepResult
        {
            InterviewRequestId = requestId,
            SelectedServiceIds = selectedServiceIds.ToList(),
            CompanyBrief = selectedServiceIds.Contains(InterviewPrepServiceIds.CompanyBrief)
                ? dto.CompanyBrief ?? string.Empty
                : string.Empty,
            JobAnalysis = selectedServiceIds.Contains(InterviewPrepServiceIds.JobSummary)
                ? dto.JobAnalysis ?? new List<string>()
                : new List<string>(),
            TailoredQuestions = selectedServiceIds.Contains(InterviewPrepServiceIds.PracticeQuestions)
                ? (dto.TailoredQuestions ?? new List<TailoredQuestionDto>())
                    .Select(q => new TailoredQuestion
                    {
                        Question = q.Question ?? string.Empty,
                        Type = q.Type ?? string.Empty,
                        Why = q.Why ?? string.Empty
                    })
                    .ToList()
                : new List<TailoredQuestion>(),
            ResumeAlignment = selectedServiceIds.Contains(InterviewPrepServiceIds.ResumeTalkingPoints)
                ? dto.ResumeAlignment ?? new List<string>()
                : new List<string>(),
            FitAssessment = !selectedServiceIds.Contains(InterviewPrepServiceIds.FitAnalysis) || dto.FitAssessment is null
                ? null
                : new FitAssessment
                {
                    Strengths = dto.FitAssessment.Strengths ?? new List<string>(),
                    Gaps = dto.FitAssessment.Gaps ?? new List<string>()
                },
            InterviewerQuestions = selectedServiceIds.Contains(InterviewPrepServiceIds.InterviewerQuestions)
                ? dto.InterviewerQuestions ?? new List<string>()
                : new List<string>(),
            ElevatorPitch = selectedServiceIds.Contains(InterviewPrepServiceIds.ElevatorPitch)
                ? dto.ElevatorPitch ?? string.Empty
                : string.Empty,
            GeneratedAt = DateTime.UtcNow
        };
    }

    private static IReadOnlyList<int> NormalizeSelectedServiceIds(IReadOnlyCollection<int> selectedServiceIds)
    {
        var selected = selectedServiceIds
            .Where(InterviewPrepServiceIds.IsInterviewPrepOutput)
            .Distinct()
            .OrderBy(serviceId => serviceId)
            .ToList();

        return selected.Count == 0 ? InterviewPrepServiceIds.All : selected;
    }

    private static string ServiceName(int serviceId) => serviceId switch
    {
        InterviewPrepServiceIds.JobSummary => "job summary/key skills and themes",
        InterviewPrepServiceIds.CompanyBrief => "company brief",
        InterviewPrepServiceIds.ElevatorPitch => "elevator pitch",
        InterviewPrepServiceIds.FitAnalysis => "fit analysis",
        InterviewPrepServiceIds.PracticeQuestions => "practice questions",
        InterviewPrepServiceIds.InterviewerQuestions => "questions to ask the interviewer",
        InterviewPrepServiceIds.ResumeTalkingPoints => "resume talking points",
        _ => "unknown interview prep output"
    };

    private static string TruncateForPrompt(string text, int maxChars)
    {
        if (string.IsNullOrEmpty(text) || text.Length <= maxChars)
        {
            return text;
        }
        return text[..maxChars] + "\n[truncated]";
    }

    // Internal DTOs match the LLM's JSON property names (camelCase via PropertyNameCaseInsensitive).
    private sealed class AiResponseDto
    {
        public string? CompanyBrief { get; set; }
        public List<string>? JobAnalysis { get; set; }
        public List<TailoredQuestionDto>? TailoredQuestions { get; set; }
        public List<string>? ResumeAlignment { get; set; }
        public FitAssessmentDto? FitAssessment { get; set; }
        public List<string>? InterviewerQuestions { get; set; }
        public string? ElevatorPitch { get; set; }
    }

    private sealed class TailoredQuestionDto
    {
        public string? Question { get; set; }
        public string? Type { get; set; }
        public string? Why { get; set; }
    }

    private sealed class FitAssessmentDto
    {
        public List<string>? Strengths { get; set; }
        public List<string>? Gaps { get; set; }
    }
}
