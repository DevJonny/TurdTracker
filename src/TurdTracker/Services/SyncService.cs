using TurdTracker.Models;

namespace TurdTracker.Services;

public class SyncService : ISyncService, IDisposable
{
    private readonly IDiaryService _diaryService;
    private readonly IGoogleAuthService _authService;
    private readonly IGoogleDriveService _driveService;
    private readonly IFibreService? _fibreService;

    private CancellationTokenSource? _debounceCts;
    private static readonly TimeSpan DebounceDelay = TimeSpan.FromSeconds(2);
    private const int MaxRetries = 3;

    public SyncStatus SyncStatus { get; private set; } = SyncStatus.NotSignedIn;
    public string? LastError { get; private set; }
    public DateTime? LastSyncedUtc { get; private set; }
    public event Action? OnSyncStatusChanged;
    public event Action? OnDataMerged;

    public SyncService(
        IDiaryService diaryService,
        IGoogleAuthService authService,
        IGoogleDriveService driveService,
        IFibreService? fibreService = null)
    {
        _diaryService = diaryService;
        _authService = authService;
        _driveService = driveService;
        _fibreService = fibreService;

        _diaryService.OnDataChanged += OnDataChanged;
        if (_fibreService != null)
        {
            _fibreService.OnDataChanged += OnDataChanged;
        }
    }

    public async Task InitializeAsync()
    {
        await _authService.InitializeAsync();

        if (await _authService.IsSignedInAsync())
        {
            SetStatus(SyncStatus.Idle);
            await SyncAsync();
        }
        else if (await _authService.HasPreviousSessionAsync())
        {
            // Previous session exists but no active token yet — set Idle
            // and let SyncAsync acquire a token when triggered
            SetStatus(SyncStatus.Idle);
        }
        else
        {
            SetStatus(SyncStatus.NotSignedIn);
        }
    }

    public async Task SyncAsync()
    {
        if (SyncStatus == SyncStatus.Syncing)
            return;

        if (!await _authService.IsSignedInAsync())
        {
            // If user previously signed in, prompt for a new token
            if (await _authService.HasPreviousSessionAsync())
            {
                var token = await _authService.SignInAsync();
                if (token == null)
                {
                    SetStatus(SyncStatus.NotSignedIn);
                    return;
                }
            }
            else
            {
                LastError = null;
                SetStatus(SyncStatus.NotSignedIn);
                return;
            }
        }

        LastError = null;
        SetStatus(SyncStatus.Syncing);

        try
        {
            await SyncWithRetryAsync();

            // Re-check auth state in case sign-out occurred during the sync
            if (!await _authService.IsSignedInAsync())
            {
                SetStatus(SyncStatus.NotSignedIn);
                return;
            }

            LastSyncedUtc = DateTime.UtcNow;
            SetStatus(SyncStatus.Synced);
        }
        catch (HttpRequestException ex) when (ex.StatusCode is null)
        {
            // Offline / network failure — skip silently, revert to previous good state
            SetStatus(LastSyncedUtc.HasValue ? SyncStatus.Synced : SyncStatus.Idle);
        }
        catch (HttpRequestException ex)
        {
            // Real HTTP error (403, 429, 500, etc.) — surface as error
            LastError = ex.Message;
            SetStatus(SyncStatus.Error);
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            SetStatus(SyncStatus.Error);
        }
    }

    private async Task SyncWithRetryAsync()
    {
        for (int attempt = 0; attempt < MaxRetries; attempt++)
        {
            try
            {
                await PerformSyncAsync();
                return;
            }
            catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.PreconditionFailed)
            {
                // 412 conflict — re-download and retry
                if (attempt == MaxRetries - 1)
                    throw;
            }
            catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                // 401 — only attempt re-auth if still signed in (not an intentional sign-out)
                if (!await _authService.IsSignedInAsync())
                    throw;

                var token = await _authService.SignInAsync();
                if (token == null)
                    throw;
                // Retry after re-auth
                if (attempt == MaxRetries - 1)
                    throw;
            }
        }
    }

    private async Task PerformSyncAsync()
    {
        // 1. Get local entries (including deleted for merge)
        var localEntries = await _diaryService.GetAllIncludingDeletedAsync();
        var localFoodItems = _fibreService != null
            ? await _fibreService.GetAllFoodItemsIncludingDeletedAsync()
            : [];
        var localFibreLogs = _fibreService != null
            ? await _fibreService.GetAllLogEntriesIncludingDeletedAsync()
            : [];

        // 2. Download remote
        var (fileId, etag) = await _driveService.FindSyncFileAsync();

        SyncEnvelope? remoteEnvelope = null;
        if (fileId != null)
        {
            remoteEnvelope = await _driveService.DownloadSyncFileAsync(fileId);
        }

        var remoteEntries = remoteEnvelope?.Entries ?? [];
        var remoteFoodItems = remoteEnvelope?.FibreFoodItems ?? [];
        var remoteFibreLogs = remoteEnvelope?.FibreLogEntries ?? [];

        // 3. Merge
        var result = MergeEngine.Merge(localEntries, remoteEntries);
        var foodResult = _fibreService != null
            ? MergeEngine.MergeFoodItems(localFoodItems, remoteFoodItems)
            : new MergeResult<FibreFoodItem> { MergedItems = remoteFoodItems };
        var logResult = _fibreService != null
            ? MergeEngine.MergeLogEntries(localFibreLogs, remoteFibreLogs)
            : new MergeResult<FibreLogEntry> { MergedItems = remoteFibreLogs };

        var anyLocalChanged = result.LocalChanged || foodResult.LocalChanged || logResult.LocalChanged;
        var anyRemoteChanged = result.RemoteChanged || foodResult.RemoteChanged || logResult.RemoteChanged;

        // 4. Save local if changed
        if (anyLocalChanged)
        {
            // Temporarily unsubscribe to avoid triggering a sync loop
            _diaryService.OnDataChanged -= OnDataChanged;
            if (_fibreService != null)
            {
                _fibreService.OnDataChanged -= OnDataChanged;
            }

            try
            {
                if (result.LocalChanged)
                {
                    await _diaryService.ReplaceAllAsync(result.MergedEntries);
                }

                if (_fibreService != null && foodResult.LocalChanged)
                {
                    await _fibreService.ReplaceAllFoodItemsAsync(foodResult.MergedItems);
                }

                if (_fibreService != null && logResult.LocalChanged)
                {
                    await _fibreService.ReplaceAllLogEntriesAsync(logResult.MergedItems);
                }
            }
            finally
            {
                _diaryService.OnDataChanged += OnDataChanged;
                if (_fibreService != null)
                {
                    _fibreService.OnDataChanged += OnDataChanged;
                }
            }

            // Notify pages that merged data is available for refresh
            try { OnDataMerged?.Invoke(); } catch { /* subscriber errors must not fail sync */ }
        }

        // 5. Upload if changed
        if (anyRemoteChanged)
        {
            var envelope = new SyncEnvelope
            {
                LastSyncedUtc = DateTime.UtcNow,
                Entries = result.MergedEntries,
                FibreFoodItems = foodResult.MergedItems,
                FibreLogEntries = logResult.MergedItems
            };
            await _driveService.UploadSyncFileAsync(envelope, fileId, etag);
        }
    }

    private void OnDataChanged()
    {
        // Debounce: cancel any pending sync and schedule a new one
        var previousCts = _debounceCts;
        previousCts?.Cancel();
        previousCts?.Dispose();
        _debounceCts = new CancellationTokenSource();
        var token = _debounceCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(DebounceDelay, token);
                if (!token.IsCancellationRequested)
                {
                    await SyncAsync();
                }
            }
            catch (TaskCanceledException)
            {
                // Debounce cancelled — expected
            }
        });
    }

    private void SetStatus(SyncStatus status)
    {
        if (SyncStatus != status)
        {
            SyncStatus = status;
            OnSyncStatusChanged?.Invoke();
        }
    }

    public void Dispose()
    {
        _diaryService.OnDataChanged -= OnDataChanged;
        if (_fibreService != null)
        {
            _fibreService.OnDataChanged -= OnDataChanged;
        }
        _debounceCts?.Cancel();
        _debounceCts?.Dispose();
    }
}
