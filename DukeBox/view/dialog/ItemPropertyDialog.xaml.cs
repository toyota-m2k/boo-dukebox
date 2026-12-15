using DukeBox.DI.contract;
using DukeBox.model;
using io.github.toyota32k.BooLib.Media;
using io.github.toyota32k.BooLib.Utils;
using Microsoft.UI.Xaml.Controls;
using Reactive.Bindings;
using System;
using System.Threading.Tasks;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace DukeBox.view.dialog; 

public sealed partial class ItemPropertyDialog : ContentDialog {
    public class ItemPropertyDialogViewModel {
        public ReactiveProperty<string> Name { get; } = new("");
        public ReactiveProperty<int> Rating { get; } = new(3);
        public ReactiveProperty<int> Mark { get; } = new(0);
        public ReactiveCommand AnalyzeCommand { get; } = new();
        private IDBService _dbService;
        private IMediaListSource _mediaListSource;
        private IMediaFile _mediaFile;
        //private IAnalysis? _analysis;
        public ReactiveProperty<bool> CanAnalyze { get; } = new(false);
        public ReactiveProperty<bool> ShowAnalysisView { get; } = new(false);
        public IMediaFile MediaFile => _mediaFile;
        public ReactiveProperty<bool> HasNext { get; } = new();
        public ReactiveProperty<bool> HasPrev { get; } = new();
        public ReactiveCommand NextCommand { get; } = new();
        public ReactiveCommand PrevCommand { get; } = new();

        public ItemPropertyDialogViewModel(IDBService dbService, IMediaListSource source, IMediaFile initialFile) {
            _dbService = dbService;
            _mediaListSource = source;
            _mediaFile = initialFile;
            NextCommand.Subscribe(() => {
                var list = _mediaListSource.GetMediaList(MediaListMode.LISTED);
                var index = list.IndexOfEx(it => it.Id == _mediaFile.Id);
                if (index + 1 < list.Count) {
                    SetCurrentItem(list[index + 1]);
                }
            });
            PrevCommand.Subscribe(() => {
                var list = _mediaListSource.GetMediaList(MediaListMode.LISTED);
                var index = list.IndexOfEx(it => it.Id == _mediaFile.Id);
                if (0<index) { 
                    SetCurrentItem(list[index-1]);
                }
            });
        }

        public void InitFirst() {
            SetCurrentItem(_mediaFile);
        }

        //public void InitByItem(IMediaFile file, IMediaListSource? source) {

        //    _mediaFile = file;
        //    Name.Value = file.Name;
        //    Rating.Value = file.ComplementalRating;
        //    Mark.Value = file.Mark;
        //    CanAnalyze.Value = file.BooMediaType switch {
        //        "a" or "v" => true,
        //        _ => false
        //    };
        //}

        private void SetCurrentItem(IMediaFile file) {
            if (_mediaFile.Id!=file.Id) {
                UpdateItem();
                _mediaListSource.CurrentItem = file;
            }
            _mediaFile = file;
            var list = _mediaListSource.GetMediaList(MediaListMode.LISTED);
            var index = list.IndexOfEx(it => it.Id == file.Id);
            HasNext.Value = index + 1 < list.Count;
            HasPrev.Value = 0 < index;

            Name.Value = file.Name;
            Rating.Value = file.ComplementalRating;
            Mark.Value = file.Mark;
            CanAnalyze.Value = file.BooMediaType switch {
                /*"a" or*/ "v" => true,
                _ => false
            };
            AnalyzeCommand.Execute();
        }

        public void UpdateItem() {
            var file = _mediaFile;
            if (file == null) return;
            var name = !string.IsNullOrEmpty(Name.Value) && Name.Value != file.Name ? Name.Value : null;
            var rating = Rating.Value != file.ComplementalRating ? Rating.Value : (int?)null;
            var mark = Mark.Value != file.Mark ? Mark.Value : (int?)null;
            if (name == null && rating == null && mark == null) {
                return;
            }

            _dbService.EditMediaFileStore(store => {
                store.Update(file, name: name, rating: rating, mark: mark);
                return true;
            });
        }
    }

    public ItemPropertyDialogViewModel ViewModel { get; }

    // Rating(1..5) <--> RadioButtons.SelectedIndex(0..4)
    public static int RatingToIndex(int rating) => rating - 1;
    public void SetRatingIndex(int index) {
        if (index >= 0) {
            ViewModel.Rating.Value = index + 1;
        }
    }

    private ItemPropertyDialog(ItemPropertyDialogViewModel vm) {
        ViewModel = vm;
        InitializeComponent();

        ViewModel.AnalyzeCommand.Subscribe(async () => {
            ViewModel.ShowAnalysisView.Value = false;
            if (ViewModel.CanAnalyze.Value) {
                var file = ViewModel.MediaFile;
                AnalysisView.Analysis = await MediaProcessor.SharedInstance.AnalyzeAsync(file.Path);
                if (ViewModel.MediaFile.Converted) {
                    var dbService = App.GetService<IDBService>();
                    AnalysisView.SecondaryAnalysis = await MediaProcessor.SharedInstance.AnalyzeAsync(dbService.GetConvertedFilePath(file));
                }
                ViewModel.ShowAnalysisView.Value = true;
            }
        });

        ViewModel.CanAnalyze.Subscribe(it => {
            PrimaryButtonText = it ? "Transcode" : null;
        });
        ViewModel.InitFirst();
    }

    public static async Task EditItemProps(IDialogService dlgService, IDBService dbService, IMediaFile file, IMediaListSource source) {
        var vm = new ItemPropertyDialogViewModel(dbService, source, file);
        var dlg = new ItemPropertyDialog(vm);
        var r = await dlgService.Builder(dlg)
            .Title("Property")
            .CloseButton("Close", isDefault: true, onClick: null)
            .ShowAsync();
        if (r == ContentDialogResult.Primary) {
            dlgService.DispatcherQueue?.TryEnqueue(async () => {
                await ConvertItemDialog.ConvertItem(vm.MediaFile, source);
            });
        }

    }


}
