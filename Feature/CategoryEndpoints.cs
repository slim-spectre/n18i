using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Net.Http.Headers;
using prject.Resources;

public record CreateCategoryRequest(string Name, string Description);

public static class CategoryEndpoints
{
    public static void MapCategoryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/categories");

        group.MapGet("/", async (HttpContext ctx, AppDbContext db) =>
        {
            ctx.Response.GetTypedHeaders().CacheControl = new CacheControlHeaderValue
            {
                Public = true,
                MaxAge = TimeSpan.FromSeconds(60)
            };

            return Results.Ok(await db.Categories.AsNoTracking().ToListAsync());
        });

        group.MapGet("/{id:guid}", async (
            Guid id,
            HttpContext ctx,
            AppDbContext db,
            IStringLocalizer<SharedResource> localizer) =>
        {
            var category = await db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
            if (category is null)
                return Results.NotFound(new { message = localizer["Category_NotFound"].Value });

            ctx.Response.GetTypedHeaders().CacheControl = new CacheControlHeaderValue
            {
                Public = true,
                MaxAge = TimeSpan.FromSeconds(60)
            };

            return Results.Ok(category);
        });

        group.MapPost("/", async (
            CreateCategoryRequest req,
            AppDbContext db,
            IStringLocalizer<SharedResource> localizer) =>
        {
            if (string.IsNullOrWhiteSpace(req.Name))
                return Results.BadRequest(new { message = localizer["Category_NameRequired"].Value });

            var category = new Category
            {
                Id = Guid.NewGuid(),
                Name = req.Name.Trim(),
                Description = req.Description?.Trim() ?? string.Empty,
                CreatedAt = DateTime.UtcNow
            };

            db.Categories.Add(category);
            await db.SaveChangesAsync();

            return Results.Created($"/categories/{category.Id}", new
            {
                message = localizer["Category_Created"].Value,
                category
            });
        });
    }
}