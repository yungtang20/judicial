using System.Text.Json;
using System.Text.Json.Nodes;
using Judicial3.Domain;
using Judicial3.Legal;

namespace Judicial3.Application.LegalResearch;

public sealed record ProviderChargeSummary(
    string Name,
    string? LegalConclusion,
    int ElementsSatisfied,
    int ElementsMissing,
    bool IsChargeRecommended);

public sealed record ProviderAnalyzeResult(
    string LegalConclusion,
    bool FieldUsePermitted,
    string? PackId,
    IReadOnlyList<ProviderChargeSummary> CandidateCharges,
    int ElementLinksCount,
    int TraceEdgesCount);

public sealed record ProviderReplayResult(
    string? PackId,
    int TurnsApplied,
    int GeneratedQuestions,
    int AnsweredCount,
    int UnpairedAnswers,
    IReadOnlyList<string> TrackingStatuses,
    int CandidateChargesCount);

public sealed record ProviderLawArticle(string Number, string? Label, string? TextSha256, string? Content);

public sealed record ProviderLawLookupResult(
    string Status,
    string Pcode,
    string? LawName,
    IReadOnlyList<ProviderLawArticle> Articles);

/// <summary>
/// Provider 接線研究用例（ADR-0013 後續）：以選定案源文本映射為 provider 結構化合成案情，
/// 呼叫 lst_analyze / lst_interview_replay / lst_law_lookup；唯讀、不落庫。
/// 未設定 provider 時沿用既有 sentinel 與友善錯誤路徑；版本不相容例外直接上拋（I2 fail closed）。
/// </summary>
public sealed class ProviderResearchApplication(ICaseStore store, ILegalSkillClient? legalSkillClient = null)
{
    public const string NotConfiguredCode = "LEGAL_SKILL_PROVIDER_NOT_CONFIGURED";
    public const string SnapshotNotConfiguredCode = "LEGAL_SKILL_SNAPSHOT_NOT_CONFIGURED";

    public ProviderAnalyzeResult Analyze(CaseId caseId, long revision, ParticipantId target)
    {
        ILegalSkillClient client = RequireClient();
        (SourceRecord source, Participant participant, JsonElement caseJson) = LoadCase(caseId, revision, target);
        JsonElement payload = client.AnalyzeAsync(caseJson).GetAwaiter().GetResult();

        string conclusion = GetString(payload, "legal_conclusion")
            ?? throw new InvalidOperationException("provider analyze payload missing legal_conclusion");
        var charges = new List<ProviderChargeSummary>();
        if (payload.TryGetProperty("candidate_charges", out JsonElement array) && array.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement charge in array.EnumerateArray())
            {
                charges.Add(new ProviderChargeSummary(
                    GetString(charge, "name") ?? "",
                    GetString(charge, "legal_conclusion"),
                    GetInt(charge, "elements_satisfied_count"),
                    GetInt(charge, "elements_missing_count"),
                    GetBool(charge, "is_charge_recommended")));
            }
        }

        string? packId = payload.TryGetProperty("offense_activation", out JsonElement activation)
            ? GetString(activation, "pack_id")
            : null;
        int traceEdges = payload.TryGetProperty("trace", out JsonElement trace) ? CountOf(trace, "edges") : 0;
        return new ProviderAnalyzeResult(
            conclusion,
            GetBool(payload, "field_use_permitted"),
            packId,
            charges,
            CountOf(payload, "element_links"),
            traceEdges);
    }

    public ProviderReplayResult Replay(CaseId caseId, long revision, ParticipantId target)
    {
        ILegalSkillClient client = RequireClient();
        (SourceRecord source, Participant participant, JsonElement caseJson) = LoadCase(caseId, revision, target);
        string personId = participant.Id.Value.ToString("D");

        IReadOnlyList<QuestionRecord> questions = store.ListQuestions(caseId)
            .Where(question => question.Target == target)
            .ToList();
        var questionIds = questions.Select(question => question.Id).ToHashSet();
        IReadOnlyList<AnswerRecord> answers = store.ListAnswers(caseId)
            .Where(answer => questionIds.Contains(answer.QuestionId))
            .ToList();
        int budget = answers.Count == 0 ? 3 : Math.Clamp(answers.Count, 1, 12);

        JsonElement firstPayload = ReplayCall(client, caseJson, [AskTurn(personId, budget)]);
        IReadOnlyList<string> generatedIds = FirstTurnQuestionIds(firstPayload);
        if (answers.Count == 0)
        {
            return SummarizeReplay(firstPayload, generatedIds.Count, answered: 0, unpaired: 0);
        }

        // Provider-generated question ids are learned from the first ASK call;
        // the second stateless replay regenerates the same deterministic
        // template questions, so pairing stored answers by order is valid
        // within that call. Excess answers are reported as unpaired.
        var pairs = answers.Zip(generatedIds).ToList();
        var turns = new List<JsonObject> { AskTurn(personId, budget) };
        foreach ((AnswerRecord answer, string questionId) in pairs)
        {
            turns.Add(new JsonObject
            {
                ["action"] = "ANSWER",
                ["person_id"] = personId,
                ["question_id"] = questionId,
                ["answer_text"] = answer.Text,
            });
        }

        JsonElement secondPayload = ReplayCall(client, caseJson, turns);
        return SummarizeReplay(secondPayload, generatedIds.Count, answered: pairs.Count, unpaired: answers.Count - pairs.Count);
    }

    public ProviderLawLookupResult LawLookup(string pcode, string? article, string? snapshotPath)
    {
        ILegalSkillClient client = RequireClient();
        if (string.IsNullOrWhiteSpace(snapshotPath) || !File.Exists(snapshotPath))
        {
            throw new InvalidOperationException(SnapshotNotConfiguredCode);
        }

        JsonElement payload = client.LawLookupAsync(snapshotPath, pcode, article).GetAwaiter().GetResult();
        string status = GetString(payload, "status")
            ?? throw new InvalidOperationException("provider law-lookup payload missing status");
        string? lawName = null;
        if (payload.TryGetProperty("law", out JsonElement law) && law.ValueKind == JsonValueKind.Object)
        {
            lawName = GetString(law, "LawName") ?? GetString(law, "name") ?? GetString(law, "Name");
        }

        var articles = new List<ProviderLawArticle>();
        if (payload.TryGetProperty("articles", out JsonElement array) && array.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in array.EnumerateArray())
            {
                articles.Add(new ProviderLawArticle(
                    GetString(item, "number") ?? "",
                    GetString(item, "label"),
                    GetString(item, "text_sha256"),
                    GetString(item, "content")));
            }
        }

        return new ProviderLawLookupResult(status, pcode, lawName, articles);
    }

    private ILegalSkillClient RequireClient() =>
        legalSkillClient ?? throw new InvalidOperationException(NotConfiguredCode);

    private (SourceRecord Source, Participant Participant, JsonElement CaseJson) LoadCase(
        CaseId caseId, long revision, ParticipantId target)
    {
        SourceRecord source = store.ReadSources(caseId).SingleOrDefault(item => item.Revision == revision)
            ?? throw new InvalidOperationException("RESEARCH_SOURCE_NOT_FOUND");
        Participant participant = store.ListParticipants(caseId).SingleOrDefault(item => item.Id == target)
            ?? throw new InvalidOperationException("RESEARCH_TARGET_NOT_FOUND");
        return (source, participant, BuildCaseJson(caseId, source, participant));
    }

    private static JsonElement BuildCaseJson(CaseId caseId, SourceRecord source, Participant participant)
    {
        string personId = participant.Id.Value.ToString("D");
        string role = participant.Role switch
        {
            ParticipantRole.Victim or ParticipantRole.Complainant => "VICTIM",
            ParticipantRole.Suspect => "SUSPECT",
            ParticipantRole.Witness => "WITNESS",
            _ => "OTHER",
        };
        var caseObject = new JsonObject
        {
            ["case_id"] = $"TEST-{caseId.Value:N}",
            ["narrative"] = source.Text,
            ["participants"] = new JsonArray
            {
                new JsonObject { ["id"] = personId, ["role"] = role },
            },
            ["facts"] = new JsonArray
            {
                new JsonObject { ["id"] = "F1", ["person_id"] = personId, ["text"] = source.Text },
            },
            ["evidence"] = new JsonArray
            {
                new JsonObject
                {
                    ["id"] = "E1",
                    ["description"] = "案情來源文本（provider 接線合成）",
                    ["disclosed_to"] = new JsonArray { personId },
                    ["fact_ids"] = new JsonArray { "F1" },
                },
            },
            ["data_class"] = "SYNTHETIC",
        };
        using JsonDocument document = JsonDocument.Parse(caseObject.ToJsonString());
        return document.RootElement.Clone();
    }

    private static JsonObject AskTurn(string personId, int budget) => new()
    {
        ["action"] = "ASK",
        ["person_id"] = personId,
        ["max_questions"] = budget,
    };

    private static JsonElement ReplayCall(ILegalSkillClient client, JsonElement caseJson, IReadOnlyList<JsonObject> turns)
    {
        var input = new JsonObject
        {
            ["case"] = JsonNode.Parse(caseJson.GetRawText()),
            ["turns"] = new JsonArray(turns.Select(turn => (JsonNode?)JsonNode.Parse(turn.ToJsonString())).ToArray()),
        };
        using JsonDocument document = JsonDocument.Parse(input.ToJsonString());
        return client.InterviewReplayAsync(document.RootElement.Clone()).GetAwaiter().GetResult();
    }

    private static IReadOnlyList<string> FirstTurnQuestionIds(JsonElement payload)
    {
        var ids = new List<string>();
        if (payload.TryGetProperty("turns", out JsonElement turns) && turns.ValueKind == JsonValueKind.Array
            && turns.GetArrayLength() > 0
            && turns[0].TryGetProperty("questions", out JsonElement questions)
            && questions.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement question in questions.EnumerateArray())
            {
                if (GetString(question, "question_id") is { } id)
                {
                    ids.Add(id);
                }
            }
        }

        return ids;
    }

    private static ProviderReplayResult SummarizeReplay(
        JsonElement payload, int generatedQuestions, int answered, int unpaired)
    {
        var statuses = new List<string>();
        int turnsApplied = 0;
        if (payload.TryGetProperty("turns", out JsonElement turns) && turns.ValueKind == JsonValueKind.Array)
        {
            turnsApplied = turns.GetArrayLength();
            foreach (JsonElement turn in turns.EnumerateArray())
            {
                if (GetString(turn, "tracking_status") is { } status)
                {
                    statuses.Add(status);
                }
            }
        }

        string? packId = payload.TryGetProperty("offense_activation", out JsonElement activation)
            ? GetString(activation, "pack_id")
            : null;
        return new ProviderReplayResult(
            packId,
            turnsApplied,
            generatedQuestions,
            answered,
            unpaired,
            statuses,
            CountOf(payload, "candidate_charges"));
    }

    private static string? GetString(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static int GetInt(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out int result)
            ? result
            : 0;

    private static bool GetBool(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.True;

    private static int CountOf(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Array
            ? value.GetArrayLength()
            : 0;
}
