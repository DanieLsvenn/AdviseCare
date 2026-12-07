using System.ComponentModel.DataAnnotations;

namespace AdviseCare.Application.Contracts.Requests.Indicator
{
    public class SearchIndicatorRequest
    {
        public string IndicatorName { get; set; } = string.Empty;
        public Guid? DataAttributeId { get; set; }
        public Guid? SupportCategoryId { get; set; }
        [RegularExpression("^(|draft|active|archived)$",
            ErrorMessage = "Status must be draft, active or archived.")]
        public string Status { get; set; } = string.Empty;
    }

    // An early-support rule (UC-61, BR-33): one data attribute, a comparison and a threshold, the severity of a hit,
    // the priority a case would get and its support category. Saved as a draft.
    public class CreateIndicatorRequest
    {
        [Required(ErrorMessage = "Indicator name is required."), MaxLength(255,
            ErrorMessage = "Indicator name must be under 255 characters.")]
        public string IndicatorName { get; set; } = string.Empty;
        [MaxLength(1000, ErrorMessage = "Description must be under 1000 characters.")]
        public string Description { get; set; } = string.Empty;
        [Required(ErrorMessage = "Data attribute is required.")]
        public Guid DataAttributeId { get; set; } = Guid.Empty;
        [Required(ErrorMessage = "Comparison is required."), RegularExpression("^(lessThan|lessOrEqual|greaterThan|greaterOrEqual|equal|notEqual)$",
            ErrorMessage = "Comparison must be lessThan, lessOrEqual, greaterThan, greaterOrEqual, equal or notEqual.")]
        public string ComparisonOperator { get; set; } = string.Empty;
        [Required(ErrorMessage = "Threshold is required."), MaxLength(255,
            ErrorMessage = "Threshold must be under 255 characters.")]
        public string ThresholdValue { get; set; } = string.Empty;
        [Required(ErrorMessage = "Severity is required."), RegularExpression("^(low|moderate|high|critical)$",
            ErrorMessage = "Severity must be low, moderate, high or critical.")]
        public string Severity { get; set; } = "moderate";
        [Required(ErrorMessage = "Priority is required."), RegularExpression("^(low|medium|high|urgent)$",
            ErrorMessage = "Priority must be low, medium, high or urgent.")]
        public string Priority { get; set; } = "medium";
        [Required(ErrorMessage = "Support category is required.")]
        public Guid SupportCategoryId { get; set; } = Guid.Empty;
    }

    public class UpdateIndicatorRequest : CreateIndicatorRequest
    {
    }
}
