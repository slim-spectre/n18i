using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Localization;
using prject.Resources;

public record CreatePostRequest(
    Guid AuthorId,
    Guid CategoryId,
    string Title,
    string Content,
    string Slug);

public static class PostEndpoints
{
    public static void MapPostEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/posts");

        group.MapGet("/", async (
            AppDbContext db,
            IDistributedCache cache,
            IStringLocalizer<SharedResource> localizer,
            ILoggerFactory loggerFactory,
            CancellationToken ct) =>
        {
            var logger = loggerFactory.CreateLogger("PostEndpoints");
            var culture = CultureInfo.CurrentUICulture.Name;
            var cacheKey = $"posts:all:{culture}";

            var result = await cache.GetOrCreateAsync(
                key: cacheKey,
                factory: async token =>
                {
                    var posts = await db.Posts.AsNoTracking().ToListAsync(token);
                    return posts.Select(p => new
                    {
                        p.Id,
                        p.Title,
                        p.Slug,
                        p.Content,
                        p.AuthorId,
                        p.CategoryId,
                        p.CreatedAt,
                        p.UpdatedAt,
                        p.IsPublished,
                        status = p.IsPublished
                            ? localizer["Post_StatusPublished"].Value
                            : localizer["Post_StatusDraft"].Value
                    }).ToList();
                },
                logger: logger,
                ct: ct);

            return Results.Ok(result);
        });

        group.MapGet("/{id:guid}", async (
            Guid id,
            AppDbContext db,
            IDistributedCache cache,
            IStringLocalizer<SharedResource> localizer,
            ILoggerFactory loggerFactory,
            CancellationToken ct) =>
        {
            var logger = loggerFactory.CreateLogger("PostEndpoints");
            var culture = CultureInfo.CurrentUICulture.Name;
            var cacheKey = $"posts:id:{id}:{culture}";

            var result = await cache.GetOrCreateAsync(
                key: cacheKey,
                factory: async token =>
                {
                    var post = await db.Posts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, token);
                    if (post is null) return null;

                    return new
                    {
                        post.Id,
                        post.Title,
                        post.Slug,
                        post.Content,
                        post.AuthorId,
                        post.CategoryId,
                        post.CreatedAt,
                        post.UpdatedAt,
                        post.IsPublished,
                        status = post.IsPublished
                            ? localizer["Post_StatusPublished"].Value
                            : localizer["Post_StatusDraft"].Value
                    };
                },
                logger: logger,
                ct: ct);

            if (result is null)
                return Results.NotFound(new { message = localizer["Post_NotFound"].Value });

            return Results.Ok(result);
        });

        group.MapPost("/", async (
            CreatePostRequest req,
            AppDbContext db,
            IDistributedCache cache,
            IStringLocalizer<SharedResource> localizer,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.Title))
                return Results.BadRequest(new { message = localizer["Post_TitleRequired"].Value });

            if (string.IsNullOrWhiteSpace(req.Content))
                return Results.BadRequest(new { message = localizer["Post_ContentRequired"].Value });

            if (!await db.Users.AnyAsync(u => u.Id == req.AuthorId, ct))
                return Results.NotFound(new { message = localizer["User_NotFound"].Value });

            if (!await db.Categories.AnyAsync(c => c.Id == req.CategoryId, ct))
                return Results.NotFound(new { message = localizer["Category_NotFound"].Value });

            var post = new Post
            {
                Id = Guid.NewGuid(),
                AuthorId = req.AuthorId,
                CategoryId = req.CategoryId,
                Title = req.Title.Trim(),
                Content = req.Content.Trim(),
                Slug = req.Slug.Trim(),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                IsPublished = false
            };

            db.Posts.Add(post);
            await db.SaveChangesAsync(ct);

            
            await cache.RemoveAsync("posts:all:uk", ct);
            await cache.RemoveAsync("posts:all:en", ct);

            return Results.Created($"/posts/{post.Id}", new
            {
                message = localizer["Post_Created"].Value,
                post
            });
        });

        group.MapPatch("/{id:guid}/publish", async (
            Guid id,
            AppDbContext db,
            IDistributedCache cache,
            IStringLocalizer<SharedResource> localizer,
            CancellationToken ct) =>
        {
            var post = await db.Posts.FindAsync([id], ct);
            if (post is null)
                return Results.NotFound(new { message = localizer["Post_NotFound"].Value });

            post.IsPublished = true;
            post.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            await cache.RemoveAsync("posts:all:uk", ct);
            await cache.RemoveAsync("posts:all:en", ct);
            await cache.RemoveAsync($"posts:id:{id}:uk", ct);
            await cache.RemoveAsync($"posts:id:{id}:en", ct);

            return Results.Ok(new
            {
                message = localizer["Post_Published"].Value,
                post
            });
        });

        group.MapDelete("/{id:guid}", async (
            Guid id,
            AppDbContext db,
            IDistributedCache cache,
            IStringLocalizer<SharedResource> localizer,
            CancellationToken ct) =>
        {
            var post = await db.Posts.FindAsync([id], ct);
            if (post is null)
                return Results.NotFound(new { message = localizer["Post_NotFound"].Value });

            db.Posts.Remove(post);
            await db.SaveChangesAsync(ct);

            await cache.RemoveAsync("posts:all:uk", ct);
            await cache.RemoveAsync("posts:all:en", ct);
            await cache.RemoveAsync($"posts:id:{id}:uk", ct);
            await cache.RemoveAsync($"posts:id:{id}:en", ct);

            return Results.Ok(new { message = localizer["Post_Deleted"].Value });
        });
    }
}