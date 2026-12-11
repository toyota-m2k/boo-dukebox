using DukeBox.DI.contract;
using DukeBox.model;
using io.github.toyota32k.BooLib.Media;
using io.github.toyota32k.BooLib.Utils;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;
using Reactive.Bindings;
using System.Collections.Generic;
using System.Threading.Tasks;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace DukeBox.view; 

public sealed partial class ItemPropertyDialog : ContentDialog {
    public class ItemPropertyDialogViewModel {
        public ReactiveProperty<string> Name { get; } = new("");
        public ReactiveProperty<int> Rating { get; } = new(3);
        public ReactiveProperty<int> Mark { get; } = new(0);
        public ReactiveCommand AnalyzeCommand { get; } = new();
        private IMediaFile? _mediaFile;
        private IAnalysis? _analysis;
        public ReactiveProperty<bool> CanAnalyze { get; } = new(false);
        public ReactiveProperty<bool> ShowAnalysisView { get; } = new(false);


        public void InitByItem(IMediaFile file) {
            _mediaFile = file;
            Name.Value = file.Name;
            Rating.Value = file.ComplementalRating;
            Mark.Value = file.Mark;
            CanAnalyze.Value = file.BooMediaType switch {
                "a" or "v" => true,
                _ => false
            };
        }

        public void UpdateItem(IDBService dbService) {
            var file = _mediaFile;
            if (file == null) return;
            var name = !string.IsNullOrEmpty(Name.Value) && Name.Value != file.Name ? Name.Value : null;
            var rating = Rating.Value != file.ComplementalRating ? Rating.Value : (int?)null;
            var mark = Mark.Value != file.Mark ? Mark.Value : (int?)null;
            if (name == null && rating == null && mark == null) {
                return;
            }

            dbService.EditMediaFileStore(store => {
                store.Update(file, name: name, rating: rating, mark: mark);
                return true;
            });
        }
        public ItemPropertyDialogViewModel() {
        }

        public async Task<IAnalysis?> Analyze() {
            if (_mediaFile==null) {
                return null;
            }
            if (_analysis == null) {
                _analysis = await MediaProcessor.SharedInstance.AnalyzeAsync(_mediaFile.Path);
            }
            return _analysis;
        }
    }

    public ItemPropertyDialogViewModel ViewModel { get; } = new();

    // Rating(1..5) <--> RadioButtons.SelectedIndex(0..4)
    public static int RatingToIndex(int rating) => rating - 1;
    public void SetRatingIndex(int index) {
        if (index >= 0) {
            ViewModel.Rating.Value = index + 1;
        }
    }

    public ItemPropertyDialog(IMediaFile file) {
        ViewModel.InitByItem(file);
        InitializeComponent();

        ViewModel.AnalyzeCommand.Subscribe(async () => {
            if (ViewModel.ShowAnalysisView.Value) {
                ViewModel.ShowAnalysisView.Value = false;
            }
            else {
                ViewModel.ShowAnalysisView.Value = true;
                var analysis = await ViewModel.Analyze();
                AnalysisView.Analysis = analysis;
                if (file.Converted) {
                    var convPath = App.GetService<IDBService>().GetConvertedFilePath(file);
                    AnalysisView.SecondaryAnalysis = await MediaProcessor.SharedInstance.AnalyzeAsync(convPath);
                }
            }
        });

        if (ViewModel.CanAnalyze.Value) {
            ViewModel.AnalyzeCommand.Execute();
        }
    }

    public static async Task EditItemProps(IDialogService dlgService, IDBService dbService, IMediaFile file, IMediaListSource sources) {
        var dlg = new ItemPropertyDialog(file);
        await dlgService.Builder(dlg)
            .Title("Property")
            .CloseButton("Cancel", isDefault: false, onClick: null)
            .PrimaryButton("OK", isDefault: true, onClick: (s,e) => {
                dlg.ViewModel.UpdateItem(dbService);
            })
            .Apply((builder) => {
                if (dlg.ViewModel.CanAnalyze.Value) {
                    builder
                    .SecondaryButton("Convert", isDefault: false, onClick: (s,e) => {
                        dlgService.DispatcherQueue?.TryEnqueue(async () => {
                            await ConvertItemDialog.ConvertItem(dlgService, file, sources);
                        });
                    });
                }
            })
            .ShowAsync();
    }


}
