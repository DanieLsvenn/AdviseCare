using AdviseCare.Application.Contracts.Requests.Indicator;
using AdviseCare.Application.Contracts.Responses.Indicator;

namespace AdviseCare.Application.Interfaces.Services
{
    public interface IIndicatorService
    {
        Task<List<IndicatorResponse>> GetAll();
        Task<List<IndicatorResponse>> GetAllWithPaginationAsync(int page, int pageSize);
        Task<IndicatorResponse> GetByIdAsync(Guid IndicatorId);
        Task<List<IndicatorResponse>> SearchAsync(SearchIndicatorRequest request);
        Task<IndicatorChangeResponse> CreateAsync(Guid StewardId, CreateIndicatorRequest request);
        Task<IndicatorChangeResponse> UpdateAsync(Guid StewardId, Guid IndicatorId, UpdateIndicatorRequest request);
        Task<IndicatorChangeResponse> ActivateAsync(Guid StewardId, Guid IndicatorId);
        Task<IndicatorChangeResponse> ArchiveAsync(Guid StewardId, Guid IndicatorId);
    }
}
