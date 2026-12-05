using System.ComponentModel.DataAnnotations;

namespace AdviseCare.Application.Contracts.Requests.ConsentRequest
{
    public class SearchConsentRequestRequest
    {
        public Guid? AdvisorId { get; set; }
        public Guid? ConsentPurposeId { get; set; }
        public Guid? DataAttributeId { get; set; }
        public Guid? StudentId { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    public class CreateConsentRequestRequest
    {
        [Required(ErrorMessage = "Consent purpose Id is required.")]
        public Guid ConsentPurposeId { get; set; } = Guid.Empty;
        [Required(ErrorMessage = "Data attribute Id is required.")]
        public Guid DataAttributeId { get; set; } = Guid.Empty;
        [Required(ErrorMessage = "Student Id is required.")]
        public Guid StudentId { get; set; } = Guid.Empty;
        [Required(ErrorMessage = "The purpose of the request is required.")]
        public string PurposeStated { get; set; } = string.Empty;
    }

    // One request to a student for several data attributes under one purpose (one CONSENTREQUESTS row per attribute, answered one by one)
    public class CreateConsentRequestBatchRequest
    {
        [Required(ErrorMessage = "Consent purpose Id is required.")]
        public Guid ConsentPurposeId { get; set; } = Guid.Empty;
        [Required(ErrorMessage = "At least one data attribute is required."), MinLength(1,
            ErrorMessage = "At least one data attribute is required.")]
        public List<Guid> DataAttributeIds { get; set; } = new();
        [Required(ErrorMessage = "Student Id is required.")]
        public Guid StudentId { get; set; } = Guid.Empty;
        [Required(ErrorMessage = "The purpose of the request is required.")]
        public string PurposeStated { get; set; } = string.Empty;
    }

    // The student's answer to several received requests at once: grant some, deny the others
    public class RespondConsentRequestsRequest
    {
        [Required(ErrorMessage = "At least one answer is required."), MinLength(1,
            ErrorMessage = "At least one answer is required.")]
        public List<ConsentRequestDecision> Decisions { get; set; } = new();
    }

    public class ConsentRequestDecision
    {
        [Required(ErrorMessage = "Consent request Id is required.")]
        public Guid ConsentRequestId { get; set; } = Guid.Empty;
        public bool Grant { get; set; } = false;
    }

    public class UpdateConsentRequestRequest
    {
        [Required(ErrorMessage = "The purpose of the request is required.")]
        public string PurposeStated { get; set; } = string.Empty;
    }
}
