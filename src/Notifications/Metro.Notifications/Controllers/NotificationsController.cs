using System.Security.Claims;
using Metro.Notifications.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Metro.Notifications.Controllers
{
    public sealed record InAppNotificationDto(
        Guid Id,
        Guid OwnerUserId,
        Guid SourceMessageId,
        string EventType,
        string CorrelationId,
        string Title,
        string Body,
        bool EmailDispatched,
        DateTime CreatedAtUtc,
        DateTime? ReadAtUtc);

    [ApiController]
    [Route("api/v1/notifications")]
    [Authorize("Passenger")]
    public sealed class NotificationsController : ControllerBase
    {
        private readonly NotificationsDbContext _db;

        public NotificationsController(NotificationsDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<IActionResult> List(CancellationToken cancellationToken)
        {
            var userId = GetCallerUserId();
            if (!userId.HasValue)
            {
                return Unauthorized(new { message = "Unauthorized" });
            }

            var items = await _db.InAppNotifications
                .AsNoTracking()
                .Where(x => x.OwnerUserId == userId.Value)
                .OrderByDescending(x => x.CreatedAtUtc)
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

            return Ok(new { status = 0, message = "OK", data = items });
        }

        [HttpPost("{id:guid}/read")]
        public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
        {
            var userId = GetCallerUserId();
            if (!userId.HasValue)
            {
                return Unauthorized(new { message = "Unauthorized" });
            }

            var entity = await _db.InAppNotifications.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (entity is null)
            {
                return NotFound(new { message = "Notification not found." });
            }

            if (entity.OwnerUserId != userId.Value)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "You do not have permission to access this notification." });
            }

            entity.MarkRead(DateTime.UtcNow);
            await _db.SaveChangesAsync(cancellationToken);

            return Ok(new { status = 0, message = "Notification marked as read." });
        }

        private Guid? GetCallerUserId()
        {
            var raw = User.FindFirstValue(ClaimTypes.Name);
            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }
}
