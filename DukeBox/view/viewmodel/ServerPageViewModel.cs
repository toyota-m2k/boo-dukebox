using DukeBox.DB;
using DukeBox.DI.contract;
using DukeBox.model;
using DukeBox.scanner;
using DukeBox.view.dialog;
using io.github.toyota32k.BooLib.Server.mdns;
using io.github.toyota32k.BooLib.Utils;
using Reactive.Bindings;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reactive.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Tasks;
using static DukeBox.model.MediaFilter;

namespace DukeBox.view.viewmodel;

public class ServerPageViewModel: IMediaListSource {
    private readonly UtLog Logger = new UtLog("ServerPageViewModel");
    private readonly IHttpService _httpService;
    private readonly IListingFileService _listingFileService;
    private readonly IPageService _pageService;
    private readonly IDBService _dBService;
    private readonly ISettingsService _settingsService;
    private readonly IDialogService _dialogService;

    public ReactiveCommand StopServerCommand { get; } = new ReactiveCommand();
    public ReactiveCommand ShowQRCodeCommand { get; } = new ReactiveCommand();

    public ReactiveCommand OpenLogFolderCommand { get; } = new ReactiveCommand();

    #region Filter

    // Category (Channel) 

    public List<ICategory> CategoryList { get; }
    public ReactiveProperty<ICategory> SelectedCategory { get; } = new(CategoryEntry.ALL);

    // Rating
    public ReactiveProperty<bool> RatingFilterEnabled { get; } = new(false);
    public ReactiveProperty<bool> Rating1Checked { get; } = new(true);
    public ReactiveProperty<bool> Rating2Checked { get; } = new(true);
    public ReactiveProperty<bool> Rating3Checked { get; } = new(true);
    public ReactiveProperty<bool> Rating4Checked { get; } = new(true);
    public ReactiveProperty<bool> Rating5Checked { get; } = new(true);
    public ReadOnlyReactiveProperty<IList<bool>?> RatingFilterParam{ get; }
    // Mark
    public ReactiveProperty<bool> MarkFilterEnabled { get; } = new(false);
    public ReactiveProperty<bool> Mark0Checked { get; } = new(true);
    public ReactiveProperty<bool> Mark1Checked { get; } = new(true);
    public ReactiveProperty<bool> Mark2Checked { get; } = new(true);
    public ReactiveProperty<bool> Mark3Checked { get; } = new(true);
    public ReadOnlyReactiveProperty<IList<bool>?> MarkFilterParam { get; }

    // Type
    public ReactiveProperty<bool> TypeFilterEnabled { get; } = new(false);
    public ReactiveProperty<bool> TypeVideoChecked { get; } = new(true);
    public ReactiveProperty<bool> TypeAudioChecked { get; } = new(true);
    public ReactiveProperty<bool> TypePhotoChecked { get; } = new(true);
    public ReadOnlyReactiveProperty<IList<MediaType>?> TypeFilterParam { get; }

    public ReactiveProperty<DateType> DateTarget { get; } = new(DateType.CreationDate);
    public ReactiveProperty<bool> StartDateEnabled { get; } = new(false);
    public ReactiveProperty<bool> EndDateEnabled { get; } = new(false);
    public ReactiveProperty<DateTimeOffset> StartDate { get; } = new(DateTimeOffset.Now-TimeSpan.FromDays(30));
    public ReactiveProperty<DateTimeOffset> EndDate { get; } = new(DateTimeOffset.Now);
    public ReadOnlyReactiveProperty<bool> IsDateRangeActive { get; }
    public ReadOnlyReactiveProperty<bool> IsDateRangeInactive { get; }
    public ReadOnlyReactiveProperty<string> DateRangeLabel { get; }

    public ReactiveProperty<string> SearchText { get; } = new(string.Empty);

    public ReadOnlyReactiveProperty<IMediaFilter> Filter { get; }


    #endregion

    #region Media File List

    //public Func<bool, IList<IMediaFile>>? GetDisplayedItemsProc;
    private WeakReference<IMediaListSource>? _displayedMediaListSource = null;
    public IMediaListSource? DisplayedMediaListSource {
        get => _displayedMediaListSource?.GetValue();
        set {
            _displayedMediaListSource = null;
            if (value != null) {
                _displayedMediaListSource = new (value);
            }
        }
    }

    public ObservableCollection<IMediaFile> MediaFiles => _listingFileService.MediaFiles;
    public IList<IMediaFile> AllFiles => _dBService.MediaFileStore.List();
    public IList<IMediaFile> GetMediaList(MediaListMode mode) {
        return DisplayedMediaListSource?.GetMediaList(mode) ?? AllFiles;
    }
    IMediaFile? IMediaListSource.CurrentItem {
        get => DisplayedMediaListSource?.CurrentItem;
        set => DisplayedMediaListSource?.CurrentItem = value;
    }


    public ServerPageViewModel(
        IHttpService httpService, 
        IListingFileService listingFileService, 
        IPageService pageService, 
        IDBService dBService,
        ISettingsService settings,
        IDialogService dialogService

        ) {
        _httpService = httpService;
        _listingFileService = listingFileService;
        _pageService = pageService;
        _dBService = dBService;
        _settingsService = settings;
        _dialogService = dialogService;

        StopServerCommand.Subscribe(StopServer);
        ShowQRCodeCommand.Subscribe(ShowQRCode);
        OpenLogFolderCommand.Subscribe(App.OpenLogFolder);

        CategoryList = [CategoryEntry.ALL, CategoryEntry.DEFAULT, .. _dBService.CategoryStore.Enumerable()];

        IsDateRangeActive = Observable.CombineLatest(StartDateEnabled, EndDateEnabled, (s, e) => s || e).ToReadOnlyReactiveProperty();
        IsDateRangeInactive = IsDateRangeActive.Select(v => !v).ToReadOnlyReactiveProperty();
        DateRangeLabel = Observable.CombineLatest(
            StartDateEnabled, StartDate, EndDateEnabled, EndDate,
            (startEnabled, start, endEnabled, end) => {
                if (!startEnabled && !endEnabled) return "Date Range";
                var s = startEnabled ? start.ToString("yyyy/MM/dd") : "";
                var e = endEnabled ? end.ToString("yyyy/MM/dd") : "";
                return $"{s} ~ {e}";
            }).ToReadOnlyReactiveProperty<string>();

        List<ReactiveProperty<bool>> ratings = [Rating1Checked, Rating2Checked, Rating3Checked, Rating4Checked, Rating5Checked];
        RatingFilterParam = Observable.CombineLatest(ratings, s => {
            if (s.All(it => it) || s.All(it => !it)) {
                return null;
            }
            return s;
        }).DistinctUntilChanged().ToReadOnlyReactiveProperty();
        List<ReactiveProperty<bool>> marks = [Mark0Checked, Mark1Checked, Mark2Checked, Mark3Checked];
        MarkFilterParam = Observable.CombineLatest(marks, s => {
            if (s.All(it => it) || s.All(it => !it)) {
                return null;
            }
            return s;
        }).DistinctUntilChanged().ToReadOnlyReactiveProperty();

        List<ReactiveProperty<bool>> types = [TypeVideoChecked, TypeAudioChecked, TypePhotoChecked];
        TypeFilterParam = Observable.CombineLatest(types, s => {
            if (s.All(it => it) || s.All(it => !it)) {
                return null;
            }
            IList<MediaType> result = new List<MediaType>();
            if (s[0]) result.Add(MediaType.VIDEO);
            if (s[1]) result.Add(MediaType.AUDIO);
            if (s[2]) result.Add(MediaType.PHOTO);
            return result;
        }).DistinctUntilChanged().ToReadOnlyReactiveProperty();

        Filter = Observable.CombineLatest(SelectedCategory, RatingFilterEnabled, RatingFilterParam, MarkFilterEnabled, MarkFilterParam, TypeFilterEnabled, TypeFilterParam,
                SearchText, StartDateEnabled, StartDate, EndDateEnabled, EndDate,
             (category, ratingEnabled, ratingParam, markEnabled, markParam, typeEnabled, typeParam, searchText, startDateEnabled, startDate, endDateEnabled, endDate) => {
                 //if (category.Id == CategoryEntry.ALL.Id && !ratingEnabled && !markEnabled && !typeEnabled) {
                 //    return MediaFilter.Empty;
                 //}
                 var filter = new MediaFilter();
                 if (category.Id != CategoryEntry.ALL.Id) {
                     filter.Category = category.Id;
                 }
                 if (ratingEnabled && ratingParam != null) {
                     filter.Ratings = new List<bool>(ratingParam);
                 }
                 if (markEnabled && markParam != null) {
                     filter.Marks = new List<bool>(markParam);
                 }
                 if (typeEnabled && typeParam != null) {
                     filter.TargetTypes = typeParam;
                 }
                 if (!string.IsNullOrEmpty(searchText)) {
                     filter.SearchText = searchText;
                 }
                 if (startDateEnabled) {
                     filter.StartDateEnabled = true;
                     filter.StartDate = startDate;
                 }
                 if (endDateEnabled) {
                     filter.EndDateEnabled = true;
                     filter.EndDate = endDate;
                 }
                 return filter as IMediaFilter;
             }).DistinctUntilChanged().ToReadOnlyReactiveProperty<IMediaFilter>();

        Filter.Subscribe(filter => {
            _listingFileService.SetFilter(filter);
        });

        // DIで循環参照にならないよう、ここで_httpServerにIMediaListSourceを注入
        _httpService.SetMediaListSource(this);
    }
    #endregion

    private void StopServer() {
        _pageService.GoBack();
    }

    private async void ShowQRCode() {
        var dlg = new PairingQRCodeDialog {
            XamlRoot = App.MainWindow.Content.XamlRoot,
            ServerName = _settingsService.EnsureServerName,
            Port = _settingsService.EnableSSL ? _settingsService.SSLServerPort : _settingsService.ServerPort,
            IsHttps = _settingsService.EnableSSL,
            Fingerprint = ComputeFingerprintIfPossible()
        };
        await dlg.ShowAsync();
    }

    public void UpdateMediaFile(IMediaFile file) {
        _dBService.EditMediaFileStore(store => {
            store.Update(file);
            return true;
        });
    }

    public async Task EditItemProps(IMediaFile? file, IMediaListSource sources) {
        if (file == null) {
            Logger.Warn("EditItemProps: file is null.");
            return;
        }
        await ItemPropertyDialog.EditItemProps(_dialogService, _dBService, file, sources);
        //var orgName = file.Name;
        //var newName = await _dialogService.ShowInputText("Name", defaultText: orgName);
        //if (!string.IsNullOrEmpty(newName) && newName != orgName) {
        //    Logger.Debug($"Name changed: {orgName} -> {newName}");
        //    _dBService.EditMediaFileStore(store => {
        //        store.Update(file, name: newName);
        //        return true;
        //    });
        //}
    }


    private string ComputeFingerprintIfPossible() {
        if (!_settingsService.EnableSSL) return "";
        if (string.IsNullOrEmpty(_settingsService.PFXFilePath) || !File.Exists(_settingsService.PFXFilePath)) return "";
        try {
            // EphemeralKeySet: MSIX サンドボックス下でも OS ストアアクセスを発生させない
            using var cert = X509CertificateLoader.LoadPkcs12FromFile(
                _settingsService.PFXFilePath!, _settingsService.PFXPassword,
                X509KeyStorageFlags.EphemeralKeySet);
            //using var cert = new System.Security.Cryptography.X509Certificates.X509Certificate2(
            //    settings.PfxPath!, settings.PfxPassword,
            //    System.Security.Cryptography.X509Certificates.X509KeyStorageFlags.EphemeralKeySet);
            return CertificateGenerator.ComputeSha256Fingerprint(cert);
        }
        catch (Exception e) {
            Debug.WriteLine(e);
            return "";
        }
    }

}
