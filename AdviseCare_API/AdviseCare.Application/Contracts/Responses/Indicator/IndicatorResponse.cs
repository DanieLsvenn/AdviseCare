namespace AdviseCare.Application.Contracts.Responses.Indicator
{
    // One early-support rule with its attribute, category and creator, and how many of its flags are open and in total
    public class IndicatorResponse
    {
        public Guid IndicatorId { get; set; } = Guid.Empty;
        public string IndicatorName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public Guid DataAttributeId { get; set; } = Guid.Empty;
        public string AttributeName { get; set; } = string.Empty;
        public string DataType { get; set; } = string.Empty;
        public string ComparisonOperator { get; set; } = string.Empty;
        public string ThresholdValue { get; set; } = string.Empty;
        public string Severity { get; set; } = string.Empty;
        public string Priority { get; set; } = string.Empty;
        public Guid SupportCategoryId { get; set; } = Guid.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string SupportType { get; set; } = string.Empty;
        public Guid CreatedBy { get; set; } = Guid.Empty;
        public string CreatorFullName { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int OpenFlagCount { get; set; }
        public int FlagCount { get; set; }
        public string Status { get; set; } = "draft";
    }

    // The rule after a change, with the flag check that ran (null when no check was needed: a draft or an archived rule)
    public class IndicatorChangeResponse : IndicatorResponse
    {
        public int? RaisedCount { get; set; }
        public int? ClearedCount { get; set; }
    }
}
