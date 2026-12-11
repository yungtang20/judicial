using Judicial3.Legal.Analysis;
using Xunit;

namespace Judicial3.Legal.Tests;

/// <summary>
/// 傷害家族擴充批次（2026-12-11）：過失傷害（刑法284）、聚眾鬥毆（283）、
/// 殺人故意區辨（271）與告訴乃論（287）要件進 HarmCatalog；
/// 問句改寫自《傷害家族問句樣板》E3／E4／E5 模組與 V23–V25（權威副本：sibling repo legal-skills/legal-skills-taiwan/references/傷害家族問句樣板.md，2026-12-11 匯入），錨點須能解析至凍結 manifest
/// （解析驗證由 Architecture.Tests Loop4LegalSourceCoverageTests 涵蓋）。
/// </summary>
public sealed class HarmCatalogExpansionTests
{
    private static readonly (string Id, string Statute)[] ExpandedElements =
    [
        ("NEGLIGENT_HARM_CONDUCT", "C0000001:284"),
        ("NEGLIGENT_HARM_RESULT", "C0000001:284"),
        ("NEGLIGENT_SERIOUS_RESULT", "C0000001:284"),
        ("KILLING_INTENT_DISTINCTION", "C0000001:271"),
        ("MOB_FIGHT_PRESENCE", "C0000001:283"),
        ("MOB_FIGHT_RESULT", "C0000001:283"),
        ("MOB_FIGHT_ROLE", "C0000001:283"),
        ("HARM_COMPLAINT_REQUIRED", "C0000001:287"),
    ];

    [Fact]
    public void ExpandedHarmElementsResolveWithStatuteAndQuestion()
    {
        foreach ((string id, string statute) in ExpandedElements)
        {
            Assert.True(OffenseCatalog.TryFind(id, out LegalElementDefinition? element), id);
            Assert.Equal(statute, element!.Statute);
            Assert.Contains(statute, element.SourceIds);
            Assert.False(string.IsNullOrWhiteSpace(element.QuestionHint), id);
            Assert.False(string.IsNullOrWhiteSpace(element.Requirement), id);
        }
    }

    [Fact]
    public void HarmCatalogContainsBothOriginalAndExpandedElements()
    {
        string[] ids = HarmCatalog.All.Select(element => element.Id).ToArray();
        Assert.Contains("HARM_ACT", ids);
        Assert.Contains("SERIOUS_HARM_RESULT", ids);
        Assert.Contains("DAMAGE_RESULT", ids);
        foreach ((string id, _) in ExpandedElements)
            Assert.Contains(id, ids);
        Assert.Equal(ids.Length, ids.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void NegligentMobAndComplaintAnchorsStayWithinCriminalCode()
    {
        foreach ((string id, _) in ExpandedElements)
        {
            LegalElementDefinition element = OffenseCatalog.Find(id);
            Assert.All(element.SourceIds, sourceId =>
                Assert.StartsWith("C0000001:", sourceId));
        }
    }
}
