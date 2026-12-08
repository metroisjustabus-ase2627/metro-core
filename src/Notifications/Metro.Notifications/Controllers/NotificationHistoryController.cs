using Metro.Notifications.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Metro.Notifications.Controllers
{
    [ApiController]
    [Route("api/v1/staff/history/notifications")]
    [Authorize("Staff")]
    public sealed class NotificationHistoryController : ControllerBase
    {
        private readonly NotificationsDbContext _db;

        public NotificationHistoryController(NotificationsDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<IActionResult> GetHistory(
            [FromQuery] string? from,
            [FromQuery] string? to,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            CancellationToken cancellationToken = default)
        {
            if (!DateOnly.TryParseExact(from, "yyyy-MM-dd", out var fromDate)
                || !DateOnly.TryParseExact(to, "yyyy-MM-dd", out var toDate))
            {
                return BadRequest(new { message = "Query parameters 'from' and 'to' are required in yyyy-MM-dd format." });
            }

            if (fromDate > toDate || (toDate.DayNumber - fromDate.DayNumber) > 366)
            {
                return BadRequest(new { message = "Date range must satisfy from <= to and span at most 366 days." });
            }

            if (page < 1 || pageSize < 1 || pageSize > 100)
            {
                return BadRequest(new { message = "Page must be >= 1 and pageSize must be between 1 and 100." });
            }

            var fromUtc = fromDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            var toExclusiveUtc = toDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

            var query = _db.InAppNotifications
                .AsNoTracking()
                .Where(x => x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc < toExclusiveUtc);

            var totalCount = await query.CountAsync(cancellationToken);
            var items = await query
                .OrderByDescending(x => x.CreatedAtUtc)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new InAppNotificationDto(
                    x.Id,
                    x.OwnerUserId,
                    x.SourceMessageId,
                    x.EventType,
                    x.CorrelationId,
                    x.Title,
                    x.Body,
                    x.EmailDispatched,
                    x.CreatedAtUtc,
                    x.ReadAtUtc))
                .ToListAsync(cancellationToken);

            return Ok(new
            {
                status = 0,
                message = "OK",
                data = new
                {
                    items,
                    page,
                    pageSize,
                    totalCount
                }
            });
        }
    }
}
