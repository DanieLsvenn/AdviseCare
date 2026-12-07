using AdviseCare.Application.Contracts.Requests.Indicator;
using AdviseCare.Application.Contracts.Responses.Indicator;
using AdviseCare.Application.Exceptions;
using AdviseCare.Application.Interfaces.Repository;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Domain.Models;
using System.Globalization;
using System.Linq.Expressions;

namespace AdviseCare.Application.Services
{
    // Early-support indicators (INDICATORS, UC-61, BR-33): the Data Protection Steward defines a rule (one active data attribute,
    // a comparison and a threshold that fit its data type, the severity of a hit, the priority a case would get and its support
    // category). A new rule is a draft and raises nothing. Activating it, or changing an active rule, runs the indicator flag check
    // so every enrolled student's latest value is compared at once. Archiving stops new flags; the flags already raised are kept.
    // State machine: draft -> active -> archived, draft -> archived.
    public class IndicatorService : IIndicatorService
    {
        private readonly IGenericRepository<Indicator> _indicatorRepository;
        private readonly IGenericRepository<Indicatorflag> _indicatorFlagRepository;
        private readonly IGenericRepository<Dataattribute> _dataAttributeRepository;
        private readonly IGenericRepository<Supportcategory> _supportCategoryRepository;
        private readonly IIndicatorFlagService _indicatorFlagService;
        private readonly IActivityLogService _activityLogService;

        public IndicatorService(
            IGenericRepository<Indicator> indicatorRepository,
            IGenericRepository<Indicatorflag> indicatorFlagRepository,
            IGenericRepository<Dataattribute> dataAttributeRepository,
            IGenericRepository<Supportcategory> supportCategoryRepository,
            IIndicatorFlagService indicatorFlagService,
            IActivityLogService activityLogService)
        {
            _indicatorRepository = indicatorRepository;
            _indicatorFlagRepository = indicatorFlagRepository;
            _dataAttributeRepository = dataAttributeRepository;
            _supportCategoryRepository = supportCategoryRepository;
            _indicatorFlagService = indicatorFlagService;
            _activityLogService = activityLogService;
        }

        // Get all Indicators, newest first
        public async Task<List<IndicatorResponse>> GetAll()
        {
            return await ToResponsesAsync(await GetIndicatorsAsync(i => true));
        }

        // Get all Indicators with pagination
        public async Task<List<IndicatorResponse>> GetAllWithPaginationAsync(int page, int pageSize)
        {
            if (page < 1 || pageSize < 1)
                throw new ValidationException("Page and page size must be at least 1.");

            var indicators = (await GetIndicatorsAsync(i => true)).Skip((page - 1) * pageSize).Take(pageSize).ToList();
            return await ToResponsesAsync(indicators);
        }

        // Get Indicator by Id
        public async Task<IndicatorResponse> GetByIdAsync(Guid IndicatorId)
        {
            var indicator = await GetIndicatorAsync(IndicatorId);
            return (await ToResponsesAsync(new List<Indicator> { indicator })).Single();
        }

        // Search Indicators by name (contains), data attribute, support category and status
        public async Task<List<IndicatorResponse>> SearchAsync(SearchIndicatorRequest request)
        {
            var name = request.IndicatorName?.Trim() ?? string.Empty;
            var indicators = await GetIndicatorsAsync(i =>
                (name == string.Empty || i.IndicatorName.Contains(name)) &&
                (request.DataAttributeId == null || i.DataAttributeId == request.DataAttributeId) &&
                (request.SupportCategoryId == null || i.SupportCategoryId == request.SupportCategoryId) &&
                (string.IsNullOrWhiteSpace(request.Status) || i.Status == request.Status));
            return await ToResponsesAsync(indicators);
        }

        // Create Indicator: saved as a draft (raises no flag until it is activated)
        public async Task<IndicatorChangeResponse> CreateAsync(Guid StewardId, CreateIndicatorRequest request)
        {
            var name = request.IndicatorName.Trim();
            await ValidateAsync(null, name, request);

            var indicator = new Indicator
            {
                IndicatorId = Guid.NewGuid(),
                CreatedBy = StewardId,
                CreatedAt = DateTime.UtcNow,
                Status = "draft"
            };
            Apply(indicator, name, request);
            _indicatorRepository.PrepareCreate(indicator);
            await _indicatorRepository.SaveAsync();

            await _activityLogService.LogAsync(StewardId, "indicatorCreated", $"Created the draft early-support indicator '{name}'");
            return await ToChangeResponseAsync(indicator.IndicatorId, null);
        }

        // Update Indicator: a draft or an active rule can be changed; changing an active rule re-runs the flag check
        public async Task<IndicatorChangeResponse> UpdateAsync(Guid StewardId, Guid IndicatorId, UpdateIndicatorRequest request)
        {
            var indicator = await GetIndicatorAsync(IndicatorId);
            if (indicator.Status == "archived")
                throw new ConflictException("An archived indicator cannot be changed.");

            var name = request.IndicatorName.Trim();
            await ValidateAsync(IndicatorId, name, request);

            Apply(indicator, name, request);
            indicator.UpdatedAt = DateTime.UtcNow;
            _indicatorRepository.PrepareUpdate(indicator);
            await _indicatorRepository.SaveAsync();

            await _activityLogService.LogAsync(StewardId, "indicatorUpdated", $"Changed the {indicator.Status} early-support indicator '{name}'");
            var check = indicator.Status == "active" ? await _indicatorFlagService.CheckAsync(StewardId) : null;
            return await ToChangeResponseAsync(IndicatorId, check);
        }

        // Activate Indicator: draft -> active, then every enrolled student's latest value is checked
        public async Task<IndicatorChangeResponse> ActivateAsync(Guid StewardId, Guid IndicatorId)
        {
            var indicator = await GetIndicatorAsync(IndicatorId);
            if (indicator.Status != "draft")
                throw new ConflictException("Only a draft indicator can be activated.");
            if (indicator.DataAttribute.Status != "active")
                throw new ValidationException($"The data attribute '{indicator.DataAttribute.AttributeName}' is not active.");

            indicator.Status = "active";
            indicator.UpdatedAt = DateTime.UtcNow;
            _indicatorRepository.PrepareUpdate(indicator);
            await _indicatorRepository.SaveAsync();

            await _activityLogService.LogAsync(StewardId, "indicatorActivated", $"Activated the early-support indicator '{indicator.IndicatorName}'");
            var check = await _indicatorFlagService.CheckAsync(StewardId);
            return await ToChangeResponseAsync(IndicatorId, check);
        }

        // Archive Indicator: draft or active -> archived; no new flags are raised and the flags already raised are kept
        public async Task<IndicatorChangeResponse> ArchiveAsync(Guid StewardId, Guid IndicatorId)
        {
            var indicator = await GetIndicatorAsync(IndicatorId);
            if (indicator.Status == "archived")
                throw new ConflictException("This indicator is already archived.");

            indicator.Status = "archived";
            indicator.UpdatedAt = DateTime.UtcNow;
            _indicatorRepository.PrepareUpdate(indicator);
            await _indicatorRepository.SaveAsync();

            await _activityLogService.LogAsync(StewardId, "indicatorArchived", $"Archived the early-support indicator '{indicator.IndicatorName}'");
            return await ToChangeResponseAsync(IndicatorId, null);
        }

        // Helper: BR-33 - unique name, an active data attribute, a threshold and a comparison that fit its data type, an active support category
        private async Task ValidateAsync(Guid? IndicatorId, string Name, CreateIndicatorRequest Request)
        {
            if (Name.Length == 0)
                throw new ValidationException("Indicator name is required.");
            if (await _indicatorRepository.ExistsAsync(i => i.IndicatorName == Name && (IndicatorId == null || i.IndicatorId != IndicatorId)))
                throw new ConflictException($"An indicator named '{Name}' already exists.");

            var attribute = await _dataAttributeRepository.GetByIdAsync(Request.DataAttributeId)
                ?? throw new NotFoundException("Data attribute not found.");
            if (attribute.Status != "active")
                throw new ValidationException($"The data attribute '{attribute.AttributeName}' is not active.");

            var threshold = Request.ThresholdValue?.Trim() ?? string.Empty;
            var fits = attribute.DataType switch
            {
                "numeric" => decimal.TryParse(threshold, NumberStyles.Float, CultureInfo.InvariantCulture, out _),
                "boolean" => bool.TryParse(threshold, out _),
                _ => threshold.Length > 0
            };
            if (!fits)
                throw new ValidationException($"The threshold does not fit the {attribute.DataType} data attribute '{attribute.AttributeName}'.");
            if (attribute.DataType != "numeric" && Request.ComparisonOperator != "equal" && Request.ComparisonOperator != "notEqual")
                throw new ValidationException($"A {attribute.DataType} data attribute can only be compared with equal or notEqual.");

            var category = await _supportCategoryRepository.GetByIdAsync(Request.SupportCategoryId)
                ?? throw new NotFoundException("Support category not found.");
            if (category.Status != "active")
                throw new ValidationException($"The support category '{category.CategoryName}' is not active.");
        }

        // Helper: copy the request onto the rule
        private static void Apply(Indicator Indicator, string Name, CreateIndicatorRequest Request)
        {
            Indicator.IndicatorName = Name;
            Indicator.Description = string.IsNullOrWhiteSpace(Request.Description) ? null : Request.Description.Trim();
            Indicator.DataAttributeId = Request.DataAttributeId;
            Indicator.ComparisonOperator = Request.ComparisonOperator;
            Indicator.ThresholdValue = Request.ThresholdValue.Trim();
            Indicator.Severity = Request.Severity;
            Indicator.Priority = Request.Priority;
            Indicator.SupportCategoryId = Request.SupportCategoryId;
        }

        // Helper: load one Indicator with its attribute, category and creator
        private async Task<Indicator> GetIndicatorAsync(Guid IndicatorId)
        {
            return (await GetIndicatorsAsync(i => i.IndicatorId == IndicatorId)).FirstOrDefault()
                ?? throw new NotFoundException("Indicator not found.");
        }

        // Helper: load Indicators with their attribute, category and creator, newest first
        private async Task<List<Indicator>> GetIndicatorsAsync(Expression<Func<Indicator, bool>> Predicate)
        {
            return await _indicatorRepository.SearchAsyncIncludeOrderBy(Predicate, i => i.CreatedAt, false,
                i => i.DataAttribute, i => i.SupportCategory, i => i.CreatedByNavigation);
        }

        // Helper: the rule after a change, with the flag check that ran
        private async Task<IndicatorChangeResponse> ToChangeResponseAsync(Guid IndicatorId, Contracts.Responses.IndicatorFlag.CheckIndicatorFlagResponse? Check)
        {
            var response = (await ToResponsesAsync(new List<Indicator> { await GetIndicatorAsync(IndicatorId) })).Single();
            return new IndicatorChangeResponse
            {
                IndicatorId = response.IndicatorId,
                IndicatorName = response.IndicatorName,
                Description = response.Description,
                DataAttributeId = response.DataAttributeId,
                AttributeName = response.AttributeName,
                DataType = response.DataType,
                ComparisonOperator = response.ComparisonOperator,
                ThresholdValue = response.ThresholdValue,
                Severity = response.Severity,
                Priority = response.Priority,
                SupportCategoryId = response.SupportCategoryId,
                CategoryName = response.CategoryName,
                SupportType = response.SupportType,
                CreatedBy = response.CreatedBy,
                CreatorFullName = response.CreatorFullName,
                CreatedAt = response.CreatedAt,
                UpdatedAt = response.UpdatedAt,
                OpenFlagCount = response.OpenFlagCount,
                FlagCount = response.FlagCount,
                Status = response.Status,
                RaisedCount = Check?.RaisedCount,
                ClearedCount = Check?.ClearedCount
            };
        }

        // Helper: map rules to responses with their open and total flag counts
        private async Task<List<IndicatorResponse>> ToResponsesAsync(List<Indicator> Indicators)
        {
            var ids = Indicators.Select(i => i.IndicatorId).ToList();
            var flags = ids.Count == 0
                ? new List<Indicatorflag>()
                : await _indicatorFlagRepository.SearchAsync(f => ids.Contains(f.IndicatorId));

            return Indicators.Select(i => new IndicatorResponse
            {
                IndicatorId = i.IndicatorId,
                IndicatorName = i.IndicatorName,
                Description = i.Description ?? string.Empty,
                DataAttributeId = i.DataAttributeId,
                AttributeName = i.DataAttribute?.AttributeName ?? string.Empty,
                DataType = i.DataAttribute?.DataType ?? string.Empty,
                ComparisonOperator = i.ComparisonOperator,
                ThresholdValue = i.ThresholdValue,
                Severity = i.Severity,
                Priority = i.Priority,
                SupportCategoryId = i.SupportCategoryId,
                CategoryName = i.SupportCategory?.CategoryName ?? string.Empty,
                SupportType = i.SupportCategory?.SupportType ?? string.Empty,
                CreatedBy = i.CreatedBy,
                CreatorFullName = i.CreatedByNavigation?.FullName ?? string.Empty,
                CreatedAt = i.CreatedAt,
                UpdatedAt = i.UpdatedAt,
                OpenFlagCount = flags.Count(f => f.IndicatorId == i.IndicatorId && f.Status == "open"),
                FlagCount = flags.Count(f => f.IndicatorId == i.IndicatorId),
                Status = i.Status
            }).ToList();
        }
    }
}
