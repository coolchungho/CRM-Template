namespace Crm.Infrastructure.Entities;

public class DiseaseProgram
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public bool IsActive { get; set; } = true;

    /// <summary>JSON: array of { "code", "label" } for close reasons</summary>
    public string CloseReasonOptionsJson { get; set; } = "[]";

    /// <summary>JSON: array of { "code", "label" } for reject reasons</summary>
    public string RejectReasonOptionsJson { get; set; } = "[]";

    /// <summary>JSON: milestone definitions for follow-up plan</summary>
    public string FollowUpMilestonesJson { get; set; } = "[]";

    public string? Metadata { get; set; }

    public ICollection<CrmCase> Cases { get; set; } = new List<CrmCase>();
}
