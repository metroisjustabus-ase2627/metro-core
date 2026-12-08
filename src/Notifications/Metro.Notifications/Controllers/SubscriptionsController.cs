using System.Security.Claims;
using Metro.Notifications.Data;
using Metro.Notifications.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Metro.Notifications.Controllers
{
    public sealed record CreateSubscriptionRequest(
        SubscriptionTargetType TargetType,
        Guid TargetId,
        bool EmailEnabled = false,
        bool InAppEnabled = true,
        bool IsMuted = false,
        string? SubscriberEmail = null);

    public sealed record UpdateSubscriptionRequest(
        bool EmailEnabled,
        bool InAppEnabled,
        bool IsMuted,
        string? SubscriberEmail = null);

    public sealed record SubscriptionDto(
        Guid Id,
        Guid OwnerUserId,
        string TargetType,
        Guid TargetId,
        bool EmailEnabled,
        bool InAppEnabled,
        bool IsMuted,
        string? SubscriberEmail,
        DateTime CreatedAtUtc);

    [ApiController]
    [Route("api/v1/subscriptions")]
    [Authorize("Passenger")]
    public sealed class SubscriptionsController : ControllerBase
    {
        private readonly NotificationsDbContext _db;

        public SubscriptionsController(NotificationsDbContext db)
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

            var items = await _db.Subscriptions
                .AsNoTracking()
                .Where(x => x.OwnerUserId == userId.Value)
                .OrderByDescending(x => x.CreatedAtUtc)
                .Select(x => new SubscriptionDto(
                    x.Id,
                    x.OwnerUserId,
                    x.TargetType.ToString(),
                    x.TargetId,
                    x.EmailEnabled,
                    x.InAppEnabled,
                    x.IsMuted,
                    x.SubscriberEmail,
                    x.CreatedAtUtc))
                .ToListAsync(cancellationToken);

            return Ok(new { status = 0, message = "OK", data = items });
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateSubscriptionRequest request, CancellationToken cancellationToken)
        {
            var userId = GetCallerUserId();
            if (!userId.HasValue)
            {
                return Unauthorized(new { message = "Unauthorized" });
            }

            if (!Enum.IsDefined(request.TargetType) || request.TargetId == Guid.Empty)
            {
                return BadRequest(new { message = "Valid TargetType and TargetId are required." });
            }

            var duplicate = await _db.Subscriptions.AnyAsync(
                x => x.OwnerUserId == userId.Value
                    && x.TargetType == request.TargetType
                    && x.TargetId == request.TargetId,
                cancellationToken);

            if (duplicate)
            {
                return Conflict(new { message = "Subscription already exists for this target." });
            }

            var entity = new Subscription(
                userId.Value,
                request.TargetType,
                request.TargetId,
                request.EmailEnabled,
                request.InAppEnabled,
                request.IsMuted,
                request.SubscriberEmail,
                DateTime.UtcNow);

            _db.Subscriptions.Add(entity);
            await _db.SaveChangesAsync(cancellationToken);

            var dto = new SubscriptionDto(
                entity.Id,
                entity.OwnerUserId,
                entity.TargetType.ToString(),
                entity.TargetId,
                entity.EmailEnabled,
                entity.InAppEnabled,
                entity.IsMuted,
                entity.SubscriberEmail,
                entity.CreatedAtUtc);

            return StatusCode(StatusCodes.Status201Created, new { status = 1, message = "Subscription created.", data = dto });
        }

        [HttpPut("{id:guid}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] UpdateSubscriptionRequest request, CancellationToken cancellationToken)
        {
            var userId = GetCallerUserId();
            if (!userId.HasValue)
            {
                return Unauthorized(new { message = "Unauthorized" });
            }

            var entity = await _db.Subscriptions.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (entity is null)
            {
                return NotFound(new { message = "Subscription not found." });
            }

            if (entity.OwnerUserId != userId.Value)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "You do not have permission to modify this subscription." });
            }

            entity.UpdatePreferences(request.EmailEnabled, request.InAppEnabled, request.IsMuted, request.SubscriberEmail);
            await _db.SaveChangesAsync(cancellationToken);

            return Ok(new { status = 0, message = "Subscription updated." });
        }

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
        {
            var userId = GetCallerUserId();
            if (!userId.HasValue)
            {
                return Unauthorized(new { message = "Unauthorized" });
            }

            var entity = await _db.Subscriptions.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (entity is null)
            {
                return NotFound(new { message = "Subscription not found." });
            }

            if (entity.OwnerUserId != userId.Value)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "You do not have permission to delete this subscription." });
            }

            _db.Subscriptions.Remove(entity);
            await _db.SaveChangesAsync(cancellationToken);

            return Ok(new { status = 0, message = "Subscription removed." });
        }

        private Guid? GetCallerUserId()
        {
            var raw = User.FindFirstValue(ClaimTypes.Name);
            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }
}
