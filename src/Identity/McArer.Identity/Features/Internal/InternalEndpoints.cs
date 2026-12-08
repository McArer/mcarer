using FluentValidation;
using McArer.Identity.Data;
using McArer.ServiceDefaults;
using Microsoft.EntityFrameworkCore;

namespace McArer.Identity.Features.Internal;

public record LookupRequest(Guid[] Ids);
public record LookupUser(Guid Id, string DisplayName);

public class LookupRequestValidator : AbstractValidator<LookupRequest>
{
    public LookupRequestValidator() => RuleFor(x => x.Ids).NotNull().Must(x => x.Length <= 500).WithMessage("At most 500 ids");
}

public static class InternalEndpoints
{
    public static void MapInternalEndpoints(this WebApplication app) =>
        app.MapInternal().MapPost("/users/lookup", async (LookupRequest req, IdentityDb db) =>
            await db.Users.AsNoTracking().Where(u => req.Ids.Contains(u.Id))
                .Select(u => new LookupUser(u.Id, u.DisplayName)).ToListAsync())
            .Validate<LookupRequest>();
}
