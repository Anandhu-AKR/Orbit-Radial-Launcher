using Orbit.Core.Models;

namespace Orbit.Core.Interfaces;

public interface ISnippetRepository : IRepository<Snippet>
{
    Task<IReadOnlyList<Snippet>> GetByCategoryAsync(string categoryId);
    Task<IReadOnlyList<Snippet>> SearchAsync(string query);
    Task<IReadOnlyList<Snippet>> GetFavoritesAsync();
    Task<IReadOnlyList<Snippet>> GetPinnedAsync();
    Task IncrementUsageAsync(string id);
}

public interface ISnippetCategoryRepository : IRepository<SnippetCategory>
{
    Task<IReadOnlyList<SnippetCategory>> GetOrderedAsync();
}
