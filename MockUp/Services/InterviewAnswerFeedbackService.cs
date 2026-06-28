using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MockUp.Models;
using OpenAI.Chat;

namespace MockUp.Services;

/// <summary>
/// Generates AI feedback on a candidate's practice answer for a given interview question.

/// </summary>
public class InterviewAnswerFeedbackService
{
    private const string ModelName = "gpt-4o-mini";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly string? _apiKey;

    public InterviewAnswerFeedbackService(IConfiguration configuration)
    {
        _apiKey = configuration["OPENAI_API_KEY"]
            ?? Environment.GetEnvironmentVariable("OPENAI_API_KEY");
    }

    private const int MaxJobDescriptionLength = 6000;
    private const int MaxResumeLength = 8000;

    /// <summary>
    /// Generates feedback for the supplied question/answer pair.
    /// Assumes the caller has already verified the customer is within their monthly limit.
    /// </summary>
    public virtual async Task<PracticeAnswerFeedbackResult> GenerateFeedbackAsync(
        int customerId,
        string question,
        string answer,
        string? companyName = null,
        string? jobTitle = null,
        string? jobDescription = null,
        string? resumeText = null,
        string? questionType = null,
        string? questionReason = null,
        CancellationToken cancellationToken = default)
    {
        string overallBand;
        List<string> strengths;
        List<string> improvements;
        string modelPhrasing;

        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            overallBand = "OK";
            strengths =
            [
                "You took the time to practice this question, which puts you ahead of most candidates walking in cold."
            ];
            improvements =
            [
                "Use the STAR method (Situation, Task, Action, Result) to structure your answer.",
                "Keep your answer concise - aim for 90-120 seconds when spoken aloud.",
                "Open with the result, then explain how you achieved it."
            ];
            modelPhrasing = "AI feedback is not available in this environment. Configure OPENAI_API_KEY to enable live scoring.";
        }
        else
        {
            (overallBand, strengths, improvements, modelPhrasing) = await CallOpenAiAsync(
                question,
                answer,
                companyName,
                jobTitle,
                jobDescription,
                resumeText,
                questionType,
                questionReason,
                cancellationToken);
        }

        return new PracticeAnswerFeedbackResult
        {
            OverallBand = overallBand,
            Strengths = strengths,
            Improvements = improvements,
            ModelPhrasing = modelPhrasing
        };
    }

    protected virtual async Task<(string OverallBand, List<string> Strengths, List<string> Improvements, string ModelPhrasing)> CallOpenAiAsync(
        string question,
        string answer,
        string? companyName,
        string? jobTitle,
        string? jobDescription,
        string? resumeText,
        string? questionType,
        string? questionReason,
        CancellationToken cancellationToken)
    {
        var client = new ChatClient(model: ModelName, apiKey: _apiKey);
        var options = new ChatCompletionOptions
        {
            ResponseFormat = ChatResponseFormat.CreateJsonObjectFormat()
        };

        var completion = await client.CompleteChatAsync(
            new ChatMessage[]
            {
                new SystemChatMessage(
                    "You are a senior interview coach with deep knowledge of how hiring managers " +
                    "evaluate behavioral and technical interview answers. You help students prepare " +
                    "for one specific job interview by giving honest, role-specific feedback on " +
                    "practice answers — never generic advice. Be honest about what's weak; don't " +
                    "sugarcoat. Real preparation requires knowing what to fix. Always identify at " +
                    "least one genuine strength, even when the answer is weak, because confidence " +
                    "anchors matter going into the interview. Do not invent facts about the company " +
                    "or the candidate's experience that aren't provided. Always respond with valid " +
                    "JSON matching the requested schema."),
                new UserChatMessage(BuildPrompt(
                    question,
                    answer,
                    companyName,
                    jobTitle,
                    jobDescription,
                    resumeText,
                    questionType,
                    questionReason))
            },
            options,
            cancellationToken);

        return ParseAiResponse(completion.Value.Content[0].Text);
    }

    private static string BuildPrompt(
        string question,
        string answer,
        string? companyName,
        string? jobTitle,
        string? jobDescription,
        string? resumeText,
        string? questionType,
        string? questionReason)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Evaluate this interview answer for the role and candidate below.");
        sb.AppendLine("Return JSON with this exact shape:");
        sb.AppendLine("{");
        sb.AppendLine("  \"overallBand\": \"one of: Needs work | OK | Strong | Excellent. Pick the single band that best describes the answer's quality overall.\",");
        sb.AppendLine("  \"strengths\": [\"1-3 short bullets - what the candidate did well in this specific answer. ALWAYS include at least one genuine strength, even when the answer is weak.\"],");
        sb.AppendLine("  \"improvements\": [\"2-4 short bullets - what's missing, vague, or weak about this answer\"],");
        sb.AppendLine("  \"modelPhrasing\": \"one example, written in the candidate's first-person voice, of how to say a key part of the answer more effectively\"");
        sb.AppendLine("}");
        sb.AppendLine();

        if (!string.IsNullOrWhiteSpace(companyName) || !string.IsNullOrWhiteSpace(jobTitle))
        {
            sb.AppendLine($"Company: {(string.IsNullOrWhiteSpace(companyName) ? "(unspecified)" : companyName)}");
            sb.AppendLine($"Job title: {(string.IsNullOrWhiteSpace(jobTitle) ? "(unspecified)" : jobTitle)}");
            sb.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(jobDescription))
        {
            sb.AppendLine("Job description:");
            sb.AppendLine(Truncate(jobDescription, MaxJobDescriptionLength));
            sb.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(resumeText))
        {
            sb.AppendLine("Candidate resume:");
            sb.AppendLine(Truncate(resumeText, MaxResumeLength));
            sb.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(questionType))
        {
            sb.AppendLine($"Question type: {questionType}");
        }

        if (!string.IsNullOrWhiteSpace(questionReason))
        {
            sb.AppendLine($"Why this question was asked: {questionReason}");
        }

        if (!string.IsNullOrWhiteSpace(questionType) || !string.IsNullOrWhiteSpace(questionReason))
        {
            sb.AppendLine();
        }

        sb.AppendLine($"Question: {question}");
        sb.AppendLine();
        sb.AppendLine($"Answer: {answer}");
        return sb.ToString();
    }

    private static string Truncate(string text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }

        return text.Substring(0, maxLength) + " [truncated]";
    }

    private static (string OverallBand, List<string> Strengths, List<string> Improvements, string ModelPhrasing) ParseAiResponse(string json)
    {
        var dto = JsonSerializer.Deserialize<AiResponseDto>(json, JsonOptions) ?? new AiResponseDto();
        return (dto.OverallBand ?? string.Empty, dto.Strengths ?? [], dto.Improvements ?? [], dto.ModelPhrasing ?? string.Empty);
    }

    private sealed class AiResponseDto
    {
        public string? OverallBand { get; set; }
        public List<string>? Strengths { get; set; }
        public List<string>? Improvements { get; set; }
        public string? ModelPhrasing { get; set; }
    }
}
