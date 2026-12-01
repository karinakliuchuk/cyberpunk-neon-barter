using System.Security.Claims;
using CyberpunkNeonBarter.Domain.Enums;
using CyberpunkNeonBarter.Infrastructure.Data;
using CyberpunkNeonBarter.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CyberpunkNeonBarter.Api.Endpoints;

public static class DealEndpoints
{
    public static IEndpointRouteBuilder MapDealEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/deals").WithTags("Deals").RequireAuthorization();

        // 1. Підтвердження участі в угоді
        group.MapPost("/{dealId:guid}/confirm", async (
            Guid dealId,
            ClaimsPrincipal userClaim,
            BarterDbContext db,
            IOfferRepository offerRepo,
            CancellationToken ct) =>
        {
            var userIdStr = userClaim.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(userIdStr, out var userId)) return Results.Unauthorized();

            var deal = await db.BarterDeals
                .Include(d => d.Participants).ThenInclude(p => p.GiveOffer)
                .Include(d => d.Participants).ThenInclude(p => p.NeedOffer) // Додано Include для NeedOffer
                .FirstOrDefaultAsync(d => d.Id == dealId, ct);

            if (deal is null) return Results.NotFound(new { message = "Угоду не знайдено" });
            if (deal.Status != DealStatus.Proposed)
                return Results.Conflict(new { message = "Угода вже не очікує підтвердження" });

            var participant = deal.Participants.FirstOrDefault(p => p.UserId == userId);
            if (participant is null)
                return Results.BadRequest(new { message = "Користувач не є учасником цієї угоди" });

            if (participant.TransferConfirmed)
                return Results.Ok(new { message = "Ви вже підтвердили участь" });

            participant.TransferConfirmed = true;
            
            // Якщо всі підтвердили
            if (deal.Participants.All(p => p.TransferConfirmed))
            {
                deal.Status = DealStatus.Completed; // Угода успішно завершена
                foreach (var p in deal.Participants)
                {
                    if (p.GiveOffer != null)
                    {
                        p.GiveOffer.Status = OfferStatus.Completed; // Закриваємо Give
                        await offerRepo.UpdateAsync(p.GiveOffer, ct);
                    }
                    if (p.NeedOffer != null)
                    {
                        p.NeedOffer.Status = OfferStatus.Completed; // Закриваємо Need
                        await offerRepo.UpdateAsync(p.NeedOffer, ct);
                    }
                }
            }

            await db.SaveChangesAsync(ct);
            return Results.Ok(new
            {
                dealId = deal.Id,
                status = deal.Status.ToString(),
                message = deal.Status == DealStatus.Completed ? "Всі підтвердили! Угода успішно завершена." : "Згоду зафіксовано. Очікуємо інших."
            });
        }).WithName("ConfirmDeal").WithOpenApi();

        // 2. Скасування угоди
        group.MapPost("/{dealId:guid}/cancel", async (
            Guid dealId,
            ClaimsPrincipal userClaim,
            BarterDbContext db,
            IOfferRepository offerRepo,
            CancellationToken ct) =>
        {
            var userIdStr = userClaim.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(userIdStr, out var userId)) return Results.Unauthorized();

            var deal = await db.BarterDeals
                .Include(d => d.Participants).ThenInclude(p => p.GiveOffer)
                .Include(d => d.Participants).ThenInclude(p => p.NeedOffer)
                .FirstOrDefaultAsync(d => d.Id == dealId, ct);

            if (deal is null) return Results.NotFound();

            var participant = deal.Participants.FirstOrDefault(p => p.UserId == userId);
            if (participant is null) return Results.Forbid();

            if (deal.Status == DealStatus.Completed || deal.Status == DealStatus.Cancelled)
                return Results.Conflict(new { message = "Угода вже завершена або скасована" });

            deal.Status = DealStatus.Cancelled;
            foreach (var p in deal.Participants)
            {
                if (p.GiveOffer != null)
                {
                    p.GiveOffer.Status = OfferStatus.Active;
                    await offerRepo.UpdateAsync(p.GiveOffer, ct);
                }
                if (p.NeedOffer != null)
                {
                    p.NeedOffer.Status = OfferStatus.Active;
                    await offerRepo.UpdateAsync(p.NeedOffer, ct);
                }
            }

            await db.SaveChangesAsync(ct);
            return Results.Ok(new { dealId = deal.Id, status = deal.Status.ToString() });
        }).WithName("CancelDeal").WithOpenApi();

        // 3. Отримати угоди поточного користувача
        group.MapGet("/my", async (
            BarterDbContext db,
            ClaimsPrincipal userClaim,
            CancellationToken ct) =>
        {
            var userIdStr = userClaim.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Guid.TryParse(userIdStr, out var userId)) return Results.Unauthorized();

            var deals = await db.BarterDeals
                .Include(d => d.Participants)
                .Where(d => d.Participants.Any(p => p.UserId == userId))
                .ToListAsync(ct);

            var response = deals.Select(d => new 
            {
                DealId = d.Id,
                Status = d.Status.ToString(),
                CreatedAt = d.CreatedAtUtc,
                MyConfirmation = d.Participants.FirstOrDefault(p => p.UserId == userId)?.TransferConfirmed ?? false
            });

            return Results.Ok(response);
        }).WithName("GetMyDeals").WithOpenApi();

        return app;
    }
}