namespace CareLevelAssessment.Domain;

/// <summary>领域规则校验失败时抛出，API 层统一映射为 400。</summary>
public sealed class AssessmentDomainException : Exception
{
    public AssessmentDomainException(string message) : base(message)
    {
    }
}
