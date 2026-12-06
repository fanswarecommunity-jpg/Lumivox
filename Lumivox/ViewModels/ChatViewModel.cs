using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lumivox.Services;
using Lumivox.Shared.Contracts;
using Lumivox.Shared.Models;
using Microsoft.Win32;

namespace Lumivox.ViewModels;

public sealed partial class MessageItemViewModel : ObservableObject
{
    public Guid Id { get; }
    public Guid ChannelId { get; }
    public Guid AuthorId { get; }
    public string AuthorName { get; }
    public string AuthorHex { get; }
    public DateTimeOffset CreatedAt { get; }
    public bool IsAiGenerated { get; }
    public bool CanModify { get; }
    public string BaseUrl { get; }

    [ObservableProperty] private string _content;
    [ObservableProperty] private DateTimeOffset? _editedAt;
    [ObservableProperty] private bool _isPinned;
    [ObservableProperty] private bool _isFlagged;
    [ObservableProperty] private string? _flagReason;
    [ObservableProperty] private bool _isEditing;
    [ObservableProperty] private string _editDraft = string.Empty;
    [ObservableProperty] private string? _translatedText;

    public ObservableCollection<ReactionDto> Reactions { get; } = [];
    public ObservableCollection<AttachmentViewItem> Attachments { get; } = [];

    public bool HasReactions => Reactions.Count > 0;
    public bool HasAttachments => Attachments.Count > 0;

    public MessageItemViewModel(MessageDto dto, Guid currentUserId, string baseUrl)
    {
        Id = dto.Id;
        ChannelId = dto.ChannelId;
        AuthorId = dto.AuthorId;
        AuthorName = dto.AuthorName;
        AuthorHex = dto.AuthorHex;
        CreatedAt = dto.CreatedAt;
        IsAiGenerated = dto.IsAiGenerated;
        CanModify = dto.AuthorId == currentUserId;
        BaseUrl = baseUrl.TrimEnd('/');

        _content = dto.Content;
        _editedAt = dto.EditedAt;
        _isPinned = dto.IsPinned;
        _isFlagged = dto.IsFlagged;
        _flagReason = dto.FlagReason;

        SyncCollections(dto);
    }

    public void UpdateFromDto(MessageDto dto)
    {
        Content = dto.Content;
        EditedAt = dto.EditedAt;
        IsPinned = dto.IsPinned;
        IsFlagged = dto.IsFlagged;
        FlagReason = dto.FlagReason;
        SyncCollections(dto);
    }

    private void SyncCollections(MessageDto dto)
    {
        Reactions.Clear();
        foreach (var r in dto.Reactions) Reactions.Add(r);

        Attachments.Clear();
        foreach (var a in dto.Attachments)
        {
            var fullUrl = a.Url.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? a.Url
                : BaseUrl + a.Url;
            Attachments.Add(new AttachmentViewItem(a.Id, a.FileName, a.ContentType, a.SizeBytes, fullUrl, a.IsImage));
        }

        OnPropertyChanged(nameof(HasReactions));
        OnPropertyChanged(nameof(HasAttachments));
    }
}

public sealed record AttachmentViewItem(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes,
    string FullUrl,
    bool IsImage);

public sealed record MentionSuggestion(string Trigger, string Display, string InsertText);

public sealed partial class ChatViewModel : ObservableObject
{
    private readonly LumivoxApiClient _api;
    private readonly RealtimeService _realtime;
    private readonly IToastService _toast;

    private CancellationTokenSource? _loadCts;
    private Guid? _nextCursorId;

    [ObservableProperty] private Guid _channelId;
    [ObservableProperty] private string _channelName = "plaza";
    [ObservableProperty] private string _channelDescription = string.Empty;
    [ObservableProperty] private string _messageText = string.Empty;
    [ObservableProperty] private string _typingText = string.Empty;
    [ObservableProperty] private bool _isTypingVisible;
    [ObservableProperty] private bool _hasMoreHistory;
    [ObservableProperty] private bool _isLoading;

    // Popovers / drawers
    [ObservableProperty] private bool _isEmojiPickerOpen;
    [ObservableProperty] private bool _isGifPickerOpen;
    [ObservableProperty] private bool _isGifProviderAvailable;
    [ObservableProperty] private string _gifSearchQuery = "celebrate";
    [ObservableProperty] private bool _isPinsOpen;
    [ObservableProperty] private bool _isSearchOpen;
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private bool _isMentionPopupOpen;

    // Gemini Hydrogen AI UI state
    [ObservableProperty] private bool _isAiAvailable;
    [ObservableProperty] private string? _channelSummary;
    [ObservableProperty] private bool _isSummaryVisible;
    [ObservableProperty] private bool _isSummarizing;

    public ObservableCollection<MessageItemViewModel> Messages { get; } = [];
    public ObservableCollection<AttachmentDto> PendingAttachments { get; } = [];
    public ObservableCollection<MessageDto> PinnedMessages { get; } = [];
    public ObservableCollection<MessageDto> SearchResults { get; } = [];
    public ObservableCollection<GifResultDto> GifResults { get; } = [];
    public ObservableCollection<string> SmartReplyChips { get; } = [];
    public ObservableCollection<MentionSuggestion> MentionSuggestions { get; } = [];

    public IReadOnlyList<string> QuickEmojis { get; } =
        ["😄", "🔥", "✨", "❤️", "👍", "🚀", "🎉", "👀", "😂", "🙌", "🎵", "⚡"];

    public IReadOnlyList<string> QuickReactions { get; } = ["👍", "🔥", "❤️", "😄", "🚀"];

    private IReadOnlyList<MemberDto> _serverMembers = [];
    private IReadOnlyList<ChannelDto> _serverChannels = [];

    public ChatViewModel(LumivoxApiClient api, RealtimeService realtime, IToastService toast)
    {
        _api = api;
        _realtime = realtime;
        _toast = toast;

        _realtime.MessageCreated += OnMessageCreated;
        _realtime.MessageUpdated += OnMessageUpdated;
        _realtime.MessageDeleted += OnMessageDeleted;
        _realtime.MessageChunkReceived += OnMessageChunkReceived;
        _realtime.TypingIndicator += OnTypingIndicator;
        _realtime.AiUnavailable += msg => Application.Current?.Dispatcher.Invoke(() => _toast.Show(msg));
    }

    public async Task LoadChannelAsync(
        ChannelDto channel,
        IReadOnlyList<MemberDto> serverMembers,
        IReadOnlyList<ChannelDto> serverChannels,
        CancellationToken ct = default)
    {
        _loadCts?.Cancel();
        _loadCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var token = _loadCts.Token;

        if (ChannelId != Guid.Empty && ChannelId != channel.Id)
            await _realtime.LeaveChannelAsync(ChannelId, CancellationToken.None);

        ChannelId = channel.Id;
        ChannelName = channel.Name;
        ChannelDescription = channel.Description;
        _serverMembers = serverMembers;
        _serverChannels = serverChannels;

        IsTypingVisible = false;
        TypingText = string.Empty;
        IsSummaryVisible = false;
        ChannelSummary = null;
        IsPinsOpen = false;
        IsSearchOpen = false;
        SmartReplyChips.Clear();
        Messages.Clear();
        PendingAttachments.Clear();
        IsLoading = true;

        try
        {
            await _realtime.JoinChannelAsync(channel.Id, token);

            var paged = await _api.GetMessagesAsync(channel.Id, null, 40, token);
            _nextCursorId = paged.NextCursorId;
            HasMoreHistory = paged.HasMore;

            var uid = _api.CurrentUser?.Id ?? Guid.Empty;
            foreach (var m in paged.Items)
                Messages.Add(new MessageItemViewModel(m, uid, _api.BaseUrl));

            IsGifProviderAvailable = await _api.IsGifProviderConfiguredAsync(token);

            var aiStatus = await _api.GetAiStatusAsync(channel.Id, token);
            IsAiAvailable = aiStatus.Available && aiStatus.ServerEnabled && aiStatus.UserOptIn;

            if (IsAiAvailable && Messages.Count > 0)
                _ = LoadSmartRepliesAsync(channel.Id, token);
        }
        catch (OperationCanceledException)
        {
            // channel switched
        }
        catch (Exception ex)
        {
            _toast.Show($"Failed to load #{channel.Name}: {ex.Message}");
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task LoadSmartRepliesAsync(Guid channelId, CancellationToken ct)
    {
        try
        {
            var resp = await _api.GetSmartRepliesAsync(channelId, ct);
            if (ChannelId != channelId) return;
            SmartReplyChips.Clear();
            foreach (var s in resp.Suggestions)
                SmartReplyChips.Add(s);
        }
        catch
        {
            // graceful degradation
        }
    }

    partial void OnMessageTextChanged(string value)
    {
        if (ChannelId != Guid.Empty && !string.IsNullOrEmpty(value))
            _ = _realtime.SendTypingAsync(ChannelId, true);

        UpdateMentionAutocomplete(value);
    }

    private void UpdateMentionAutocomplete(string text)
    {
        MentionSuggestions.Clear();
        if (string.IsNullOrEmpty(text))
        {
            IsMentionPopupOpen = false;
            return;
        }

        int lastSpace = text.LastIndexOf(' ');
        var token = lastSpace >= 0 ? text[(lastSpace + 1)..] : text;

        if (token.StartsWith('@'))
        {
            var q = token[1..].ToLowerInvariant();
            foreach (var m in _serverMembers.Where(x => x.DisplayName.ToLowerInvariant().Contains(q)).Take(6))
                MentionSuggestions.Add(new MentionSuggestion("@", m.DisplayName, $"@{m.DisplayName} "));
            if ("lumi".Contains(q) && !MentionSuggestions.Any(s => s.Display.Equals("Lumi", StringComparison.OrdinalIgnoreCase)))
                MentionSuggestions.Add(new MentionSuggestion("@", "Lumi (AI)", "@Lumi "));
        }
        else if (token.StartsWith('#'))
        {
            var q = token[1..].ToLowerInvariant();
            foreach (var c in _serverChannels.Where(x => x.Name.ToLowerInvariant().Contains(q)).Take(6))
                MentionSuggestions.Add(new MentionSuggestion("#", c.Name, $"#{c.Name} "));
        }

        IsMentionPopupOpen = MentionSuggestions.Count > 0;
    }

    [RelayCommand]
    private void ApplyMention(MentionSuggestion suggestion)
    {
        int lastSpace = MessageText.LastIndexOf(' ');
        var prefix = lastSpace >= 0 ? MessageText[..(lastSpace + 1)] : string.Empty;
        MessageText = prefix + suggestion.InsertText;
        IsMentionPopupOpen = false;
    }

    [RelayCommand]
    private async Task LoadOlderMessagesAsync(CancellationToken ct)
    {
        if (!_nextCursorId.HasValue || ChannelId == Guid.Empty) return;
        try
        {
            var paged = await _api.GetMessagesAsync(ChannelId, _nextCursorId, 30, ct);
            _nextCursorId = paged.NextCursorId;
            HasMoreHistory = paged.HasMore;
            var uid = _api.CurrentUser?.Id ?? Guid.Empty;
            for (int i = paged.Items.Count - 1; i >= 0; i--)
                Messages.Insert(0, new MessageItemViewModel(paged.Items[i], uid, _api.BaseUrl));
        }
        catch (Exception ex)
        {
            _toast.Show(ex.Message);
        }
    }

    [RelayCommand]
    private async Task SendMessageAsync(CancellationToken ct)
    {
        var content = MessageText.Trim();
        if (string.IsNullOrWhiteSpace(content) && PendingAttachments.Count == 0)
            return;

        var attIds = PendingAttachments.Select(a => a.Id).ToList();
        var originalText = MessageText;
        MessageText = string.Empty;
        IsMentionPopupOpen = false;
        SmartReplyChips.Clear();

        try
        {
            await _api.SendMessageAsync(ChannelId, new SendMessageRequest(content, attIds), ct);
            PendingAttachments.Clear();
            await _realtime.SendTypingAsync(ChannelId, false, ct);
        }
        catch (Exception ex)
        {
            MessageText = originalText;
            _toast.Show($"Could not send: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task UseSmartReplyAsync(string suggestion, CancellationToken ct)
    {
        MessageText = suggestion;
        await SendMessageAsync(ct);
    }

    [RelayCommand]
    private async Task AttachFileAsync(CancellationToken ct)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Select a file to attach",
            Filter = "All Files (*.*)|*.*|Images (*.png;*.jpg;*.jpeg;*.gif;*.webp)|*.png;*.jpg;*.jpeg;*.gif;*.webp"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            var uploaded = await _api.UploadAttachmentAsync(dlg.FileName, ct);
            PendingAttachments.Add(uploaded);
            _toast.Show($"📎 Attached {Path.GetFileName(dlg.FileName)}");
        }
        catch (Exception ex)
        {
            _toast.Show($"Upload failed: {ex.Message}");
        }
    }

    [RelayCommand]
    private void RemovePendingAttachment(AttachmentDto att) => PendingAttachments.Remove(att);

    [RelayCommand]
    private void ToggleEmojiPicker() => IsEmojiPickerOpen = !IsEmojiPickerOpen;

    [RelayCommand]
    private void InsertEmoji(string emoji)
    {
        MessageText += emoji;
        IsEmojiPickerOpen = false;
    }

    [RelayCommand]
    private async Task ToggleGifPickerAsync(CancellationToken ct)
    {
        if (!IsGifProviderAvailable)
        {
            _toast.Show("GIF provider disabled (no server Gif:ApiKey configured).");
            return;
        }
        IsGifPickerOpen = !IsGifPickerOpen;
        if (IsGifPickerOpen && GifResults.Count == 0)
            await SearchGifsAsync(ct);
    }

    [RelayCommand]
    private async Task SearchGifsAsync(CancellationToken ct)
    {
        try
        {
            var results = await _api.SearchGifsAsync(GifSearchQuery, ct);
            GifResults.Clear();
            foreach (var r in results) GifResults.Add(r);
        }
        catch (Exception ex)
        {
            _toast.Show(ex.Message);
        }
    }

    [RelayCommand]
    private async Task SendGifAsync(GifResultDto gif, CancellationToken ct)
    {
        IsGifPickerOpen = false;
        MessageText = gif.MediaUrl;
        await SendMessageAsync(ct);
    }

    [RelayCommand]
    private void StartEdit(MessageItemViewModel item)
    {
        item.EditDraft = item.Content;
        item.IsEditing = true;
    }

    [RelayCommand]
    private void CancelEdit(MessageItemViewModel item) => item.IsEditing = false;

    [RelayCommand]
    private async Task SaveEditAsync(MessageItemViewModel item, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(item.EditDraft)) return;
        try
        {
            var updated = await _api.EditMessageAsync(ChannelId, item.Id, item.EditDraft, ct);
            item.UpdateFromDto(updated);
            item.IsEditing = false;
        }
        catch (Exception ex)
        {
            _toast.Show(ex.Message);
        }
    }

    [RelayCommand]
    private async Task DeleteMessageAsync(MessageItemViewModel item, CancellationToken ct)
    {
        try
        {
            await _api.DeleteMessageAsync(ChannelId, item.Id, ct);
            Messages.Remove(item);
        }
        catch (Exception ex)
        {
            _toast.Show(ex.Message);
        }
    }

    [RelayCommand]
    private async Task TogglePinAsync(MessageItemViewModel item, CancellationToken ct)
    {
        try
        {
            var updated = await _api.TogglePinAsync(ChannelId, item.Id, ct);
            item.UpdateFromDto(updated);
            _toast.Show(updated.IsPinned ? "📌 Message pinned" : "📌 Message unpinned");
        }
        catch (Exception ex)
        {
            _toast.Show(ex.Message);
        }
    }

    [RelayCommand]
    private async Task ReactAsync(object? param, CancellationToken ct)
    {
        if (param is not object[] arr || arr.Length != 2) return;
        if (arr[0] is not MessageItemViewModel item || arr[1] is not string emoji) return;
        await ToggleReactionOnItemAsync(item, emoji, ct);
    }

    public async Task ToggleReactionOnItemAsync(MessageItemViewModel item, string emoji, CancellationToken ct = default)
    {
        try
        {
            var updated = await _api.ToggleReactionAsync(ChannelId, item.Id, emoji, ct);
            item.UpdateFromDto(updated);
        }
        catch (Exception ex)
        {
            _toast.Show(ex.Message);
        }
    }

    [RelayCommand]
    private async Task TranslateMessageAsync(MessageItemViewModel item, CancellationToken ct)
    {
        try
        {
            var resp = await _api.TranslateMessageAsync(ChannelId, item.Id, "Spanish", ct);
            item.TranslatedText = $"{resp.TranslatedText} (AI-generated)";
        }
        catch (Exception ex)
        {
            _toast.Show($"Translation unavailable: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task DismissFlagAsync(MessageItemViewModel item, CancellationToken ct)
    {
        try
        {
            var updated = await _api.DismissFlagAsync(ChannelId, item.Id, ct);
            item.UpdateFromDto(updated);
            _toast.Show("Guardian flag cleared.");
        }
        catch (Exception ex)
        {
            _toast.Show(ex.Message);
        }
    }

    public async Task OpenPinnedMessagesAsync(CancellationToken ct = default)
    {
        IsPinsOpen = !IsPinsOpen;
        if (!IsPinsOpen || ChannelId == Guid.Empty) return;

        try
        {
            var pins = await _api.GetPinsAsync(ChannelId, ct);
            PinnedMessages.Clear();
            foreach (var p in pins) PinnedMessages.Add(p);
            if (pins.Count == 0) _toast.Show("📌 No pinned messages yet.");
        }
        catch (Exception ex)
        {
            _toast.Show(ex.Message);
        }
    }

    public async Task RunSearchAsync(string query, CancellationToken ct = default)
    {
        SearchQuery = query;
        if (string.IsNullOrWhiteSpace(query) || ChannelId == Guid.Empty)
        {
            IsSearchOpen = false;
            return;
        }

        try
        {
            var matches = await _api.SearchMessagesAsync(ChannelId, query, ct);
            SearchResults.Clear();
            foreach (var m in matches) SearchResults.Add(m);
            IsSearchOpen = true;
        }
        catch (Exception ex)
        {
            _toast.Show(ex.Message);
        }
    }

    [RelayCommand]
    private void CloseSearch() => IsSearchOpen = false;

    [RelayCommand]
    private void ClosePins() => IsPinsOpen = false;

    [RelayCommand]
    private void CloseSummary() => IsSummaryVisible = false;

    [RelayCommand]
    public async Task SummarizeChannelAsync(CancellationToken ct)
    {
        if (ChannelId == Guid.Empty) return;
        IsSummarizing = true;
        try
        {
            var resp = await _api.SummarizeChannelAsync(ChannelId, 30, ct);
            ChannelSummary = resp.Summary;
            IsSummaryVisible = true;
        }
        catch (Exception ex)
        {
            _toast.Show($"AI summary unavailable: {ex.Message}");
        }
        finally
        {
            IsSummarizing = false;
        }
    }

    private void OnMessageCreated(MessageDto dto)
    {
        if (dto.ChannelId != ChannelId) return;
        Application.Current?.Dispatcher.Invoke(() =>
        {
            if (Messages.Any(m => m.Id == dto.Id)) return;
            var uid = _api.CurrentUser?.Id ?? Guid.Empty;
            Messages.Add(new MessageItemViewModel(dto, uid, _api.BaseUrl));
            if (IsAiAvailable && !dto.IsAiGenerated)
                _ = LoadSmartRepliesAsync(ChannelId, CancellationToken.None);
        });
    }

    private void OnMessageUpdated(MessageDto dto)
    {
        if (dto.ChannelId != ChannelId) return;
        Application.Current?.Dispatcher.Invoke(() =>
        {
            var existing = Messages.FirstOrDefault(m => m.Id == dto.Id);
            existing?.UpdateFromDto(dto);
        });
    }

    private void OnMessageDeleted(Guid channelId, Guid messageId)
    {
        if (channelId != ChannelId) return;
        Application.Current?.Dispatcher.Invoke(() =>
        {
            var existing = Messages.FirstOrDefault(m => m.Id == messageId);
            if (existing is not null) Messages.Remove(existing);
        });
    }

    private void OnMessageChunkReceived(Guid channelId, Guid messageId, string accumulatedText, bool isComplete)
    {
        if (channelId != ChannelId) return;
        Application.Current?.Dispatcher.Invoke(() =>
        {
            var existing = Messages.FirstOrDefault(m => m.Id == messageId);
            if (existing is not null)
                existing.Content = accumulatedText;
        });
    }

    private void OnTypingIndicator(Guid channelId, Guid userId, string displayName, bool isTyping)
    {
        if (channelId != ChannelId || userId == _api.CurrentUser?.Id) return;
        Application.Current?.Dispatcher.Invoke(() =>
        {
            IsTypingVisible = isTyping;
            TypingText = isTyping ? $"{displayName} is typing…" : string.Empty;
        });
    }
}
