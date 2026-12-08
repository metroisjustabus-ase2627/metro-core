using Metro.Application.Disruptions.Repositories;
using Metro.Application.Messaging;
using Metro.Application.Results;

namespace Metro.Application.Disruptions.Queries
{
    public sealed class ListActiveDisruptionsQuery : IQuery<ApiResult<IReadOnlyList<DisruptionViewModel>>>
    {
    }
}
