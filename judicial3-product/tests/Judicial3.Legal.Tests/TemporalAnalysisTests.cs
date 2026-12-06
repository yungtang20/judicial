using Judicial3.Legal.Analysis;
using Xunit;

namespace Judicial3.Legal.Tests;

public sealed class TemporalAnalysisTests
{
    [Fact]
    public void Temporal_inputs_stay_separate_and_never_prove_applicability()
    {
        DateTimeOffset eventAt = new(2020, 1, 2, 0, 0, 0, TimeSpan.FromHours(8));
        DateTimeOffset procedureAt = new(2026, 3, 4, 0, 0, 0, TimeSpan.FromHours(8));
        DateTimeOffset analysisAt = new(2026, 12, 5, 0, 0, 0, TimeSpan.FromHours(8));
        var temporal = TemporalContext.ForAnalysis(eventAt, procedureAt, analysisAt);
        var input = new SyntheticFraudDebtCase("TEST-TEMPORAL", [], [], Temporal: temporal);

        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(input).Draft;

        Assert.Equal(eventAt, draft.Temporal.EventAt);
        Assert.Equal(procedureAt, draft.Temporal.ProcedureAt);
        Assert.Equal(analysisAt, draft.Temporal.AnalysisAt);
        Assert.Equal(TemporalContext.Provided, draft.Temporal.EventDateStatus);
        Assert.Equal(TemporalContext.Provided, draft.Temporal.ProcedureDateStatus);
        Assert.Equal(TemporalContext.Provided, draft.Temporal.AnalysisDateStatus);
        Assert.Equal(TemporalContext.NotVerified, draft.Temporal.TemporalRuleStatus);
        Assert.Equal(FraudDebtAnalyzer.NotVerified, draft.EventDateApplicability);
    }

    [Fact]
    public void Missing_temporal_inputs_remain_unknown()
    {
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(
            new SyntheticFraudDebtCase("TEST-TEMPORAL-UNKNOWN", [], [])).Draft;

        Assert.Equal(TemporalContext.Unknown, draft.Temporal.EventDateStatus);
        Assert.Equal(TemporalContext.Unknown, draft.Temporal.ProcedureDateStatus);
        Assert.Equal(TemporalContext.Unknown, draft.Temporal.AnalysisDateStatus);
        Assert.Null(draft.Temporal.EventAt);
        Assert.Null(draft.Temporal.ProcedureAt);
        Assert.Null(draft.Temporal.AnalysisAt);
        Assert.Equal(TemporalContext.NotVerified, draft.Temporal.TemporalRuleStatus);
    }

    [Fact]
    public void Invalid_temporal_declaration_fails_closed()
    {
        var temporal = new TemporalContext(
            TemporalContext.Provided, null, TemporalContext.Unknown, null, TemporalContext.Unknown, null,
            TemporalContext.NotVerified);
        var input = new SyntheticFraudDebtCase("TEST-TEMPORAL-INVALID", [], [], Temporal: temporal);

        LegalAnalysisException error = Assert.Throws<LegalAnalysisException>(() => FraudDebtAnalyzer.Analyze(input));
        Assert.Equal("INVALID_TEMPORAL_CONTEXT", error.Message);
    }
}
