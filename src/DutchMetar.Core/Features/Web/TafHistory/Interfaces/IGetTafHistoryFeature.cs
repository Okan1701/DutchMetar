using DutchMetar.Core.Features.Web.TafHistory.Models;

namespace DutchMetar.Core.Features.Web.TafHistory.Interfaces;

public interface IGetTafHistoryFeature
{
    Task<GetTafHistoryResult> GetHistoryAsync(GetTafHistoryRequest request, CancellationToken cancellationToken = default);
}
