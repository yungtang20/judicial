using System.Security.Cryptography;
using System.Text;

namespace CaseManagerPreview;

// Explicit approval ticket: edits, regenerated previews and case changes invalidate it.
public sealed record ApprovalTicket(Guid CaseId, string PayloadHash, DateTime ApprovedUtc);

public static class ApprovalGate
{
    public static string Hash(string content) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)));

    public static ApprovalTicket? Approve(Guid caseId, string payload, bool reviewed, bool blocked)
    {
        if (caseId == Guid.Empty || !reviewed || blocked) return null;
        return new ApprovalTicket(caseId, Hash(payload), DateTime.UtcNow);
    }

    public static bool IsValid(ApprovalTicket? ticket, Guid caseId, string payload) =>
        ticket is not null && ticket.CaseId == caseId
        && string.Equals(ticket.PayloadHash, Hash(payload), StringComparison.Ordinal);
}
