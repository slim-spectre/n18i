using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using prject.Resources;

public record CreateUserRequest(string Username, string Email);

public static class UserEndpoints
{
    public static void MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/users");

        group.MapPost("/", async (
            CreateUserRequest req,
            AppDbContext db,
            IStringLocalizer<SharedResource> localizer) =>
        {
            if (string.IsNullOrWhiteSpace(req.Username))
                return Results.BadRequest(new { message = localizer["User_NameRequired"].Value });

            if (string.IsNullOrWhiteSpace(req.Email) || !req.Email.Contains('@'))
                return Results.BadRequest(new { message = localizer["User_InvalidEmail"].Value });

            var exists = await db.Users.AnyAsync(u => u.Email == req.Email);
            if (exists)
                return Results.Conflict(new { message = localizer["User_EmailExists"].Value });

            var user = new User
            {
                Id = Guid.NewGuid(),
                Username = req.Username.Trim(),
                Email = req.Email.Trim(),
                CreatedAt = DateTime.UtcNow
            };

            db.Users.Add(user);
            await db.SaveChangesAsync();

            return Results.Created($"/users/{user.Id}", new
            {
                message = localizer["User_Created"].Value,
                user
            });
        });

        group.MapGet("/{id:guid}", async (
            Guid id,
            AppDbContext db,
            IStringLocalizer<SharedResource> localizer) =>
        {
            var user = await db.Users.FindAsync(id);
            if (user is null)
                return Results.NotFound(new { message = localizer["User_NotFound"].Value });

            return Results.Ok(user);
        });
    }
}