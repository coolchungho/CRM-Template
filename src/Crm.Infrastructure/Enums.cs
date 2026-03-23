namespace Crm.Infrastructure;

public enum CaseStatus
{
    PendingIntake = 0,
    Enrolled = 1,
    Closed = 2,
    Rejected = 3
}

/// <summary>追蹤／回覆流程：與畫面「回覆狀態」對應（細項與備註另存）。</summary>
public enum IntakeReplyStatus
{
    /// <summary>待收案</summary>
    PendingIntake = 0,
    /// <summary>收案</summary>
    Enrolled = 1,
    /// <summary>不符合收案條件</summary>
    NotEligible = 2,
    /// <summary>其他</summary>
    Other = 3
}

public enum VisitMode
{
    InPerson = 0,
    Phone = 1,
    Other = 2
}

public enum VisitPhase
{
    PreDischarge = 0,
    PostDischarge30d = 1,
    PostDischarge90d = 2,
    Other = 3
}
