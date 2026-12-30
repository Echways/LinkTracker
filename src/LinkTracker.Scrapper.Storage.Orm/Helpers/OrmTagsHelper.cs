using LinkTracker.Scrapper.Storage.Orm.Entities;
using Microsoft.EntityFrameworkCore;

namespace LinkTracker.Scrapper.Storage.Orm.Helpers;

internal static class OrmTagsHelper
{
    public static async Task<Dictionary<string, TagEntity>> GetOrCreateTagsAsync(
        AppDbContext dbContext,
        IReadOnlyCollection<string> tagNames,
        CancellationToken ct)
    {
        var normalizedTagNames = tagNames
            .Where(static x => string.IsNullOrWhiteSpace(x) is false)
            .Select(static x => x.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        await dbContext.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO tags (name)
            SELECT name FROM unnest({normalizedTagNames}) AS names(name) ORDER BY name COLLATE "C"
            ON CONFLICT (name) DO UPDATE SET name = EXCLUDED.name
            """, ct);

        return await dbContext.Tags
            .Where(x => normalizedTagNames.Contains(x.Name))
            .ToDictionaryAsync(x => x.Name, StringComparer.Ordinal, ct);
    }

    public static async Task DeleteOrphanTagByNameAsync(
        AppDbContext dbContext,
        string tagName,
        CancellationToken ct)
    {
        await dbContext.Database.ExecuteSqlAsync(
            $"SELECT id FROM tags WHERE name = {tagName} FOR UPDATE", ct);
        await dbContext.Tags
            .Where(x => x.Name == tagName && !x.SubscriptionTags.Any())
            .ExecuteDeleteAsync(ct);
    }
}