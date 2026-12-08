using Metro.Application.Messaging;
using Metro.Application.Results;
using Metro.Application.Tickets.Commands;
using Metro.Application.Tickets.Queries;
using Metro.Application.Tickets.Repositories;
using Metro.Application.Tickets.ViewModels;
using Metro.Domain.Tickets.Entities;
using Metro.Domain.Tickets.Repositories;
using Metro.Shared.Data;

namespace Metro.Application.Tickets.Handlers
{
    public sealed class CreateTicketTypeHandler : IHandler<CreateTicketTypeCommand, CreatedId>
    {
        private readonly IUnityOfWork _unityOfWork;
        private readonly ITicketTypeRepository _ticketTypeRepository;

        public CreateTicketTypeHandler(IUnityOfWork unityOfWork, ITicketTypeRepository ticketTypeRepository)
        {
            _unityOfWork = unityOfWork;
            _ticketTypeRepository = ticketTypeRepository;
        }

        public async Task<ApiResult<CreatedId>> Handle(CreateTicketTypeCommand request, CancellationToken cancellationToken)
        {
            var ticketType = new TicketType(
                request.Name,
                request.Price,
                request.ValidityDurationMinutes,
                request.ConditionsOfUse,
                request.PermittedJourneys);

            await _unityOfWork.BeginAsync(cancellationToken);
            try
            {
                await _ticketTypeRepository.CreateAsync(ticketType, cancellationToken);
                await _unityOfWork.CommitAsync(cancellationToken);
                return ApiResult<CreatedId>.Created(new CreatedId(ticketType.Id));
            }
            catch
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                throw;
            }
        }
    }

    public sealed class UpdateTicketTypeHandler : IHandler<UpdateTicketTypeCommand, object?>
    {
        private readonly IUnityOfWork _unityOfWork;
        private readonly ITicketTypeRepository _ticketTypeRepository;

        public UpdateTicketTypeHandler(IUnityOfWork unityOfWork, ITicketTypeRepository ticketTypeRepository)
        {
            _unityOfWork = unityOfWork;
            _ticketTypeRepository = ticketTypeRepository;
        }

        public async Task<ApiResult<object?>> Handle(UpdateTicketTypeCommand request, CancellationToken cancellationToken)
        {
            var ticketType = await _ticketTypeRepository.GetByIdAsync(request.Id, cancellationToken);
            if (ticketType is null)
            {
                return ApiResult<object?>.NotFound("Ticket type not found.");
            }

            ticketType.Update(
                request.Name,
                request.Price,
                request.ValidityDurationMinutes,
                request.ConditionsOfUse,
                request.PermittedJourneys,
                request.IsOnSale);

            await _unityOfWork.BeginAsync(cancellationToken);
            try
            {
                await _ticketTypeRepository.UpdateAsync(ticketType, cancellationToken);
                await _unityOfWork.CommitAsync(cancellationToken);
                return ApiResult<object?>.Ok(message: "Ticket type updated successfully.");
            }
            catch
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                throw;
            }
        }
    }

    public sealed class WithdrawTicketTypeHandler : IHandler<WithdrawTicketTypeCommand, object?>
    {
        private readonly IUnityOfWork _unityOfWork;
        private readonly ITicketTypeRepository _ticketTypeRepository;

        public WithdrawTicketTypeHandler(IUnityOfWork unityOfWork, ITicketTypeRepository ticketTypeRepository)
        {
            _unityOfWork = unityOfWork;
            _ticketTypeRepository = ticketTypeRepository;
        }

        public async Task<ApiResult<object?>> Handle(WithdrawTicketTypeCommand request, CancellationToken cancellationToken)
        {
            var ticketType = await _ticketTypeRepository.GetByIdAsync(request.Id, cancellationToken);
            if (ticketType is null)
            {
                return ApiResult<object?>.NotFound("Ticket type not found.");
            }

            ticketType.Withdraw();

            await _unityOfWork.BeginAsync(cancellationToken);
            try
            {
                await _ticketTypeRepository.UpdateAsync(ticketType, cancellationToken);
                await _unityOfWork.CommitAsync(cancellationToken);
                return ApiResult<object?>.Ok(message: "Ticket type withdrawn from sale.");
            }
            catch
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                throw;
            }
        }
    }

    public sealed class AcquireTicketHandler : IHandler<AcquireTicketCommand, TicketDto>
    {
        private readonly IUnityOfWork _unityOfWork;
        private readonly ITicketTypeRepository _ticketTypeRepository;
        private readonly ITicketRepository _ticketRepository;
        private readonly ITicketQueryRepository _ticketQueryRepository;

        public AcquireTicketHandler(
            IUnityOfWork unityOfWork,
            ITicketTypeRepository ticketTypeRepository,
            ITicketRepository ticketRepository,
            ITicketQueryRepository ticketQueryRepository)
        {
            _unityOfWork = unityOfWork;
            _ticketTypeRepository = ticketTypeRepository;
            _ticketRepository = ticketRepository;
            _ticketQueryRepository = ticketQueryRepository;
        }

        public async Task<ApiResult<TicketDto>> Handle(AcquireTicketCommand request, CancellationToken cancellationToken)
        {
            var key = request.IdempotencyKey.Trim();
            var existing = await _ticketQueryRepository.GetByIdempotencyKeyAsync(request.OwnerUserId, key, cancellationToken);
            if (existing is not null)
            {
                return ApiResult<TicketDto>.Ok(existing, "Ticket already issued for this Idempotency-Key.");
            }

            var ticketType = await _ticketTypeRepository.GetByIdAsync(request.TicketTypeId, cancellationToken);
            if (ticketType is null)
            {
                return ApiResult<TicketDto>.NotFound("Ticket type not found.");
            }

            if (!ticketType.IsOnSale)
            {
                return ApiResult<TicketDto>.Conflict("Ticket type is no longer on sale.");
            }

            // D-01: simulated payment always succeeds.
            var now = DateTime.UtcNow;
            var ticket = new Ticket(ticketType, request.OwnerUserId, key, now);

            await _unityOfWork.BeginAsync(cancellationToken);
            try
            {
                await _ticketRepository.CreateAsync(ticket, cancellationToken);
                await _unityOfWork.CommitAsync(cancellationToken);

                var dto = ToDto(ticket, now);
                return ApiResult<TicketDto>.Created(dto);
            }
            catch (Exception ex) when (DatabaseExceptionInspector.IsUniqueViolation(ex))
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                var raceTicket = await _ticketQueryRepository.GetByIdempotencyKeyAsync(request.OwnerUserId, key, cancellationToken);
                if (raceTicket is not null)
                {
                    return ApiResult<TicketDto>.Ok(raceTicket, "Ticket already issued for this Idempotency-Key.");
                }

                throw;
            }
            catch
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                throw;
            }
        }

        private static TicketDto ToDto(Ticket ticket, DateTime utcNow) => new(
            ticket.Id,
            ticket.TicketTypeId,
            ticket.TypeNameSnapshot,
            ticket.PriceSnapshot,
            ticket.ConditionsOfUseSnapshot,
            ticket.ValidityDurationMinutesSnapshot,
            ticket.PermittedJourneysSnapshot,
            ticket.OwnerUserId,
            ticket.IdempotencyKey,
            ticket.RemainingJourneys,
            ticket.PurchasedAtUtc,
            ticket.ActivatedAtUtc,
            ticket.ValidFromUtc,
            ticket.ExpiresAtUtc,
            ticket.ResolveState(utcNow).ToString());
    }

    public sealed class ListTicketTypesHandler : IQueryHandler<ListTicketTypesQuery, ApiResult<IReadOnlyList<TicketTypeDto>>>
    {
        private readonly ITicketQueryRepository _ticketQueryRepository;

        public ListTicketTypesHandler(ITicketQueryRepository ticketQueryRepository)
        {
            _ticketQueryRepository = ticketQueryRepository;
        }

        public async Task<ApiResult<IReadOnlyList<TicketTypeDto>>> Handle(
            ListTicketTypesQuery request,
            CancellationToken cancellationToken)
        {
            var items = await _ticketQueryRepository.ListTicketTypesAsync(request.OnSaleOnly, cancellationToken);
            return ApiResult<IReadOnlyList<TicketTypeDto>>.Ok(items);
        }
    }

    public sealed class ListMyTicketsHandler : IQueryHandler<ListMyTicketsQuery, ApiResult<IReadOnlyList<TicketDto>>>
    {
        private readonly ITicketQueryRepository _ticketQueryRepository;

        public ListMyTicketsHandler(ITicketQueryRepository ticketQueryRepository)
        {
            _ticketQueryRepository = ticketQueryRepository;
        }

        public async Task<ApiResult<IReadOnlyList<TicketDto>>> Handle(
            ListMyTicketsQuery request,
            CancellationToken cancellationToken)
        {
            var items = await _ticketQueryRepository.ListByOwnerAsync(request.OwnerUserId, cancellationToken);
            return ApiResult<IReadOnlyList<TicketDto>>.Ok(items);
        }
    }

    public sealed class GetTicketByIdHandler : IQueryHandler<GetTicketByIdQuery, ApiResult<TicketDto>>
    {
        private readonly ITicketQueryRepository _ticketQueryRepository;

        public GetTicketByIdHandler(ITicketQueryRepository ticketQueryRepository)
        {
            _ticketQueryRepository = ticketQueryRepository;
        }

        public async Task<ApiResult<TicketDto>> Handle(GetTicketByIdQuery request, CancellationToken cancellationToken)
        {
            var ticket = await _ticketQueryRepository.GetByIdAsync(request.TicketId, cancellationToken);
            if (ticket is null)
            {
                return ApiResult<TicketDto>.NotFound("Ticket not found.");
            }

            // TKT-D3 / FR-ACC-03: accessing another passenger's ticket returns 403 Forbidden.
            if (!request.IsStaff && ticket.OwnerUserId != request.CallerUserId)
            {
                return ApiResult<TicketDto>.Forbidden("You do not have permission to access this ticket.");
            }

            return ApiResult<TicketDto>.Ok(ticket);
        }
    }
}
