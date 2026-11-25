using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.App.ViewModels;

public partial class QuickTextViewModel : ObservableObject
{
    private readonly ISnippetRepository _snippetRepo;
    private readonly ISnippetCategoryRepository _categoryRepo;
    private readonly SnippetInsertionService _insertion;
    private readonly IProtectionService _protectionService;
    private readonly INotificationService _notificationService;

    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private SnippetCategory? _selectedCategory;
    [ObservableProperty] private Snippet? _selectedSnippet;
    [ObservableProperty] private bool _filterFavoritesOnly;

    // Editor properties
    [ObservableProperty] private string _editTitle = string.Empty;
    [ObservableProperty] private string _editContent = string.Empty;
    [ObservableProperty] private string _editTags = string.Empty;
    [ObservableProperty] private bool _editIsProtected;
    [ObservableProperty] private InsertionMode _editInsertionMode = InsertionMode.PasteToApplication;
    [ObservableProperty] private bool _isEditing;
    [ObservableProperty] private SnippetCategory? _editCategory;
    [ObservableProperty] private string _editStatus = "";

    public ObservableCollection<SnippetCategory> Categories { get; } = new();
    public IEnumerable<SnippetCategory> EditingCategories => Categories.Where(category => category.Id != "all");
    public IReadOnlyList<InsertionMode> InsertionModes { get; } = Enum.GetValues<InsertionMode>();
    public ObservableCollection<Snippet> Snippets { get; } = new();

    public QuickTextViewModel(
        ISnippetRepository snippetRepo,
        ISnippetCategoryRepository categoryRepo,
        SnippetInsertionService insertion,
        IProtectionService protectionService,
        INotificationService notificationService)
    {
        _snippetRepo = snippetRepo;
        _categoryRepo = categoryRepo;
        _insertion = insertion;
        _protectionService = protectionService;
        _notificationService = notificationService;
    }

    public async Task LoadAsync()
    {
        var cats = await _categoryRepo.GetOrderedAsync();
        Categories.Clear();
        Categories.Add(new SnippetCategory { Id = "all", Name = "All Snippets", IconGlyph = "" });
        foreach (var c in cats) Categories.Add(c);
        OnPropertyChanged(nameof(EditingCategories));
        SelectedCategory = Categories.First();
        await RefreshSnippetsAsync();
    }

    partial void OnSearchQueryChanged(string value) => _ = RefreshSnippetsAsync();
    partial void OnSelectedCategoryChanged(SnippetCategory? value) => _ = RefreshSnippetsAsync();
    partial void OnFilterFavoritesOnlyChanged(bool value) => _ = RefreshSnippetsAsync();

    partial void OnSelectedSnippetChanged(Snippet? value)
    {
        if (value != null)
        {
            EditTitle = value.Title;
            EditContent = value.IsProtected ? _protectionService.Unprotect(value.Content) : value.Content;
            EditTags = value.Tags;
            EditIsProtected = value.IsProtected;
            EditInsertionMode = value.InsertionMode;
            EditCategory = EditingCategories.FirstOrDefault(category => category.Id == value.CategoryId);
            IsEditing = true;
        }
        else
        {
            IsEditing = false;
        }
    }

    public async Task RefreshSnippetsAsync(string? selectId = null)
    {
        selectId ??= SelectedSnippet?.Id;
        IReadOnlyList<Snippet> list;
        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            list = await _snippetRepo.SearchAsync(SearchQuery.Trim());
        }
        else if (SelectedCategory != null && SelectedCategory.Id != "all")
        {
            list = await _snippetRepo.GetByCategoryAsync(SelectedCategory.Id);
        }
        else
        {
            list = await _snippetRepo.GetAllAsync();
        }

        if (FilterFavoritesOnly)
            list = list.Where(s => s.IsFavorite).ToList();

        Snippets.Clear();
        foreach (var s in list) Snippets.Add(s);
        if (selectId != null)
            SelectedSnippet = Snippets.FirstOrDefault(snippet => snippet.Id == selectId);
    }

    [RelayCommand]
    private void NewSnippet()
    {
        SelectedSnippet = null;
        EditTitle = "New Snippet";
        EditContent = "";
        EditTags = "";
        EditIsProtected = false;
        EditCategory = SelectedCategory?.Id == "all" ? EditingCategories.FirstOrDefault() : SelectedCategory;
        EditStatus = "";
        EditInsertionMode = InsertionMode.PasteToApplication;
        IsEditing = true;
    }

    [RelayCommand]
    private async Task SaveSnippetAsync()
    {
        if (string.IsNullOrWhiteSpace(EditTitle) || EditCategory == null)
        {
            EditStatus = "Enter a title and choose a category.";
            return;
        }

        var original = SelectedSnippet;
        try
        {
            var edited = new Snippet
            {
                Id = original?.Id ?? Guid.NewGuid().ToString(),
                Title = EditTitle.Trim(), Content = EditIsProtected ? _protectionService.Protect(EditContent) : EditContent,
                CategoryId = EditCategory.Id, Tags = EditTags, IsProtected = EditIsProtected, InsertionMode = EditInsertionMode,
                IconGlyph = original?.IconGlyph ?? "\uE8C8", Color = original?.Color ?? "#6366F1",
                HotkeyId = original?.HotkeyId, IsFavorite = original?.IsFavorite ?? false, IsPinned = original?.IsPinned ?? false,
                UsageCount = original?.UsageCount ?? 0, CreatedAt = original?.CreatedAt ?? DateTime.UtcNow
            };
            bool saved = original == null ? await _snippetRepo.InsertAsync(edited) : await _snippetRepo.UpdateAsync(edited);
            if (!saved)
            {
                EditStatus = "Orbit could not save the snippet.";
                return;
            }
            await RefreshSnippetsAsync(edited.Id);
            if (SelectedSnippet == null) SelectedSnippet = edited;
            EditStatus = "Snippet saved.";
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            EditStatus = "Windows could not protect this snippet.";
        }
        catch (System.Data.Common.DbException)
        {
            EditStatus = "Orbit could not save the snippet to the database.";
        }
    }

    [RelayCommand]
    private async Task DeleteSnippetAsync(Snippet? snippet)
    {
        if (snippet == null) return;
        if (!await _snippetRepo.DeleteAsync(snippet.Id))
        {
            EditStatus = "The snippet is gone or still assigned to an action, workflow step or shortcut.";
            return;
        }
        if (SelectedSnippet?.Id == snippet.Id) SelectedSnippet = null;
        await RefreshSnippetsAsync();
        _notificationService.ShowSuccess("Snippet deleted");
    }

    [RelayCommand]
    private async Task CopySnippetAsync(Snippet? snippet)
    {
        if (snippet == null) return;
        var result = await _insertion.UseAsync(snippet, paste: false, default);
        if (result.Success)
            _notificationService.ShowSuccess("Copied snippet to clipboard.");
        else
            _notificationService.ShowError(result.ErrorMessage ?? "Could not copy the snippet.");
    }

    [RelayCommand]
    private void PasteSnippet(Snippet? snippet)
    {
        if (snippet != null)
            _notificationService.ShowInfo("Open Quick Text from the destination application, or use Copy.");
    }

    [RelayCommand]
    private async Task ToggleFavoriteAsync(Snippet? snippet)
    {
        if (snippet == null) return;
        snippet.IsFavorite = !snippet.IsFavorite;
        await _snippetRepo.UpdateAsync(snippet);
        await RefreshSnippetsAsync();
    }
}
