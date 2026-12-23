using DukeBox.DI.contract;
using DukeBox.model;
using DukeBox.scanner;
using io.github.toyota32k.BooLib.Media;
using io.github.toyota32k.BooLib.Media.builtin;
using io.github.toyota32k.BooLib.Utils;
using Reactive.Bindings;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using static io.github.toyota32k.BooLib.Media.MediaProcessor;

namespace DukeBox.DI.concrete; 
public class ListingFileService : IListingFileService {
    UtLog Logger = new UtLog("ListingFileService");
    IDBService DBService;
    ISettingsService SettingService;
    List<FileScanner> Scanners = new List<FileScanner>();
    public ReactiveProperty<bool> Ready { get; } = new(false);
    public ReactiveProperty<bool> IsRunning { get; } = new(false);
    public ObservableCollection<IMediaFile> MediaFiles { get; }
    public event EventHandler? MediaFileReplacing;
    public event EventHandler? MediaFileReplaced;

    IReadOnlyReactiveProperty<bool> IListingFileService.IsRunning => IsRunning;

    #region Scan の排他制御用

    private SemaphoreSlim lockSemaphoe = new SemaphoreSlim(1, 1);
    private AtomicBoolean busy = new AtomicBoolean(false);

    #endregion

    public ListingFileService(ISettingsService settingService, IDBService dBService) {
        this.DBService = dBService;
        this.SettingService = settingService;
        MediaFiles = new ObservableCollection<IMediaFile>(DBService.MediaFileStore.Enumerable());
        DBService.MediaFileStore.Changes.Subscribe(OnMediaFileStoreChanged);
    }


    public async Task UpdateScanners() {
        await StopScanAsync();
        await lockSemaphoe.WaitAsync();
        try {
            Scanners.Clear();
            await Task.Run(() => {
                var sourceDirectoryList = DBService.SourceDirectoryStore.List().ToList();
                // Settingsに登録されているTargetPathListに対してFileScanner を構築する
                foreach (var dir in sourceDirectoryList) {
                    var scanner = new FileScanner(dir.Path, dir.Category??0L);
                    // DBに登録されているファイル一覧
                    var files = DBService.MediaFileStore.List()
                                    .Where(rec => rec.Path.StartsWith(dir.Path, StringComparison.OrdinalIgnoreCase))
                                    .Select(rec => rec.Path);
                    // DBの登録を元に、FileScannerの内容を復元し、存在しないファイルをDBから削除する。
                    var removed = scanner.RestoreWith(files);
                    if (removed.Count > 0) {
                        // ファイルが存在しないエントリは、DBから削除する。
                        Logger.Info($"{removed.Count} files removed from DB.");
                        var removedEntries = DBService.MediaFileStore.List()
                            .Where(it => removed.Any(path => string.Equals(path, it.Path, StringComparison.OrdinalIgnoreCase)));
                        DBService.RemoveMediaFiles(removedEntries);
                    }
                    Scanners.Add(scanner);
                }
            });
        } finally {
            lockSemaphoe.Release();
        }
    }

    //private async Task CancelScan(bool keepLock=true) {
    //    await StopScanAsync();
    //   cancelling = true;
    //    Logger.Warn("Cancelling scan...");
    //    await lockSemaphoe.WaitAsync();
    //    cancelling = false;
    //    if (!keepLock) {
    //        lockSemaphoe.Release();
    //    }
    //}
    private class RetryInfo {
        public int Count { get; set; } = 0;
        public long Category { get; set; } = 0L;
    }
    private Dictionary<string, RetryInfo> _toBeRetried = new();

    private async Task<bool> TryUpsert(FileInfo file, long category) {
        return await DBService.EditMediaFileStore(async store => {
            var meta = await MediaMetaDataRetriever.FromPathAsync(file.FullName);
            if (meta==null) {
                if (_toBeRetried.TryGetValue(file.FullName, out RetryInfo? info) && info!=null) {
                    // リトライカウントをインクリメント
                    info.Count++;
                    if (info.Count >= 3) {
                        // ３回リトライしたがダメだった --> リトライリストから削除
                        _toBeRetried.Remove(file.FullName);
                    }
                }
                else {
                    // 初めてのエラー --> リトライリストに追加
                    _toBeRetried[file.FullName] = new RetryInfo { Category = category };
                }
                return false;
            }
            try {
                var duration = meta switch { 
                    VideoMetaData v => v.Duration.TotalMilliseconds, 
                    AudioMetaData a => a.Duration.TotalMilliseconds, 
                    _ => 0 
                };
                var mediaCreationDate = meta.CreationDate;
                var item = store.AddOrUpdate(file.FullName, meta.ItemName, file.Length, file.Extension, mediaCreationDate, (long)Math.Round(duration), category: category);
                // もし古いコンバート済みファイルがあれば削除しておく
                var convetedFile = DBService.GetConvertedFilePath(item);
                FileUtil.SafeDelete(convetedFile);
                if (duration > 0) {
                    // Video/Audio
                    using var stream = File.OpenRead(file.FullName);
                    var output = new OutputStreamFactory(convetedFile);
                    var fs = new FastStart { RemoveFreeAtom = false };
                    if (await fs.Process(stream, output)) {
                        Logger.Debug("FastStart processed: " + item.Name);
                        var fi = new FileInfo(convetedFile);
                        store.Update(item, converted: true, size: fi.Length);
                    }
                }
                else {
                    // Photo
                    if (await ImageConverter.ConvertToSafeSizedJpeg(file.FullName, convetedFile)) {
                        Logger.Debug("Image converted: " + item.Name);
                        var fi = new FileInfo(convetedFile);
                        store.Update(item, converted: true, size: fi.Length);
                    }
                }
                return true;    // updated
            } catch(Exception e) {
                Logger.Error(e);
                return false;
            }
        });
    }

    private async Task ScanNow(CancellationToken ct) {
        await Task.Run(async () => {
            if (!busy.CompareAndSet(false, true)) {
                Logger.Warn("Scan already in progress.");
                return;
            }
            try {
                await lockSemaphoe.WaitAsync();
                foreach (var scanner in Scanners) {
                    if (ct.IsCancellationRequested) { 
                        break;
                    }
                    //var fs = new FastStart { RemoveFreeAtom = false };
                    var (appended, removed, modified) = scanner.Scan();
                    if (appended.Count > 0|| modified.Count>0) {
                        Logger.Info($"{appended.Count} new files & {modified.Count} modified files found in {scanner.DirectoryPath}");
                        foreach (var file in Enumerable.Concat<FileInfo>(appended,modified)) {
                            if (ct.IsCancellationRequested) {
                                break;
                            }
                            await TryUpsert(file, scanner.Category);
                        }
                    }
                    if (_toBeRetried.Count>0) {
                        foreach(var path in _toBeRetried.Keys) {
                            if (ct.IsCancellationRequested) {
                                break;
                            }
                            await TryUpsert(new FileInfo(path), _toBeRetried[path].Category);
                        }
                    }
                    if (removed.Count>0) {
                        var removedFiles = removed.Select(it => DBService.MediaFileStore.GetByPath(it)).Where(it => it != null).OfType<IMediaFile>();
                        DBService.RemoveMediaFiles(removedFiles);
                    }
                }
            }
            catch (Exception ex) {
                Logger.Error(ex, "Error during scanning.");
            }
            finally {
                busy.Value = false;
                lockSemaphoe.Release();
                Logger.Info("Scanner Stopped.");
            }
        });
    }

    private IMediaFile? findById(long id) {
        return MediaFiles.FirstOrDefault(it => it.Id == id);
    }
    private int indexOf(long id) {
        var item = findById(id);
        if (item == null) return -1;
        return MediaFiles.IndexOf(item);
    }

    private void OnMediaFileStoreChanged(DataChangeInfo change) {

        switch (change.Type) {
            case DataChangeInfo.Change.Add:
                MediaFiles.Add(change.Item);
                break;
            case DataChangeInfo.Change.Update:
                var index = indexOf(change.Item.Id);
                if (index >= 0) {
                    MediaFileReplacing?.Invoke(this, EventArgs.Empty);
                    MediaFiles[index] = change.Item;
                    MediaFileReplaced?.Invoke(this, EventArgs.Empty);
                }
                break;
            case DataChangeInfo.Change.Remove:
                var del = findById(change.Item.Id);
                if (del!=null) {
                    MediaFiles.Remove(del);
                }
                break;
            case DataChangeInfo.Change.ResetAll:
                MediaFiles.Clear();
                foreach (var item in DBService.MediaFileStore.Enumerable()) {
                    MediaFiles.Add(item);
                }
                break;
        }
    }
    private CancellationTokenSource? cancellationTokenSource = null;
    public void StartScan() {
        var interval = SettingService.ScanInterval;
        if (IsRunning.Value) {
            Logger.Error("Scan already active.");
            return;
        }
        IsRunning.Value = true;
        var cts = new CancellationTokenSource();
        cancellationTokenSource = cts;
        Task.Run(async () => {
            try {
                while (!cts.IsCancellationRequested) {
                    await ScanNow(cts.Token);
                    await Task.Delay(interval, cts.Token);
                }
            }
            finally {
                IsRunning.Value = false;
                Logger.Info("ScanNow() finished.");
            }
        });
    }

    public async Task StopScanAsync() {
        cancellationTokenSource?.Cancel();
        cancellationTokenSource = null;
        try {
            await IsRunning.FirstAsync(it => !it).Timeout(TimeSpan.FromSeconds(30));
        }
        catch (TimeoutException) {
            Logger.Warn("StopScanAsync: Timeout waiting for scan to stop.");
        }
    }

    private IMediaFilter _filter = MediaFilter.Empty;
    public void SetFilter(IMediaFilter? filter) {
        if (filter == null) {
            filter = MediaFilter.Empty;
        }
        if (MediaFilter.IsEqual(_filter, filter)) {
            return;
        }
        _filter = filter;
        MediaFiles.Clear();
        foreach (var item in DBService.MediaFileStore.Enumerable()) {
            if (filter.Filter(item)) {
                MediaFiles.Add(item);
            }
        }
    }
}
