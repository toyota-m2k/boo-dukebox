using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using DukeBox.DI.contract;
using DukeBox.model;
using io.github.toyota32k.BooLib.Media;
using io.github.toyota32k.BooLib.Utils;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Reactive.Bindings;
using Reactive.Bindings.TinyLinq;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace DukeBox.view.dialog;

public sealed partial class FastStartDialog : ContentDialog
{
    public class FastStartViewModel {
        private readonly UtLog Logger = new UtLog("FastStartViewModel");
        public enum State {
            CHECKING,
            CHECKED,
            CONVERTING,
            DONE
        }
        public FastStartProcessor Processor { get; } = new FastStartProcessor();
        public List<IMediaFile> Sources { get; } = new List<IMediaFile>();

        public ReactiveProperty<State> CurrentState { get; } = new ReactiveProperty<State>(State.CHECKING);
        public ReadOnlyReactiveProperty<string> MessageOnWaitingForUser { get; }
        public ReadOnlyReactiveProperty<bool> NeedToConvert { get; }
        public ReactiveProperty<IList<IMediaFile>?> ItemsNeedToConvert { get; } = new();

        #region Progress on Processing

        public ReadOnlyReactiveProperty<bool> IsProcessing { get; }
        public ReactiveProperty<Progress.Id> ProcessId { get; } = new(Progress.Id.ANALYZING);
        public ReactiveProperty<double> ProgressRate { get; } = new(0.0);
        public ReactiveProperty<string> ProgressMessage { get; } = new("");
        public ReadOnlyReactiveProperty<string> ProcessLabel { get; }
        
        #endregion

        private readonly IDBService _dbService;
        public FastStartViewModel(IDBService dbService) {
            _dbService = dbService;
            Sources = dbService.MediaFileStore.Enumerable().Where(it => it.BooMediaType != "p").ToList();
            ProcessLabel = ProcessId.Select(it => {
                return it switch {
                    Progress.Id.ANALYZING => "Checking...",
                    Progress.Id.OPTIMIZING => "Converting...",
                    _ => "Processing..."
                };
            }).ToReadOnlyReactiveProperty<string>();
            IsProcessing = CurrentState.Select(it => it == State.CHECKING || it == State.CONVERTING).ToReadOnlyReactiveProperty();
            Processor.Progress.OnProgressChanged += (p) => {
                ProcessId.Value = p.ProcessId;
                ProgressRate.Value = p.PercentOfCount;
                ProgressMessage.Value = p.ComposeCountProgress();
            };
            NeedToConvert = ItemsNeedToConvert.Select(it => it?.Count > 0).ToReadOnlyReactiveProperty();
            MessageOnWaitingForUser =  System.Reactive.Linq.Observable.CombineLatest(ItemsNeedToConvert, CurrentState, (needs,state) => {
                if (state == State.DONE) {
                    if (Processor.ErrorFiles.Count>0) {
                        return $"{Processor.ErrorFiles.Count} files failed to convert.";
                    }
                    else {
                        return "All files converted.";
                    }
                }
                else {
                    if (needs != null && needs.Count > 0) {
                        return $"{needs.Count} files require Fast Start.";
                    }
                    else {
                        return "All files are OK.";
                    }
                }
            }).ToReadOnlyReactiveProperty<string>();
        }
        public async void StartCheck() {
            CurrentState.Value = State.CHECKING;
            var r = await Task.Run(async () => {
                return await Processor.Check(Sources.Select(it => _dbService.GetResolvedFilePath(it)).ToList());
            });

            CurrentState.Value = State.CHECKED;
            if (r.Count > 0) {
                ItemsNeedToConvert.Value = Sources.Where(it => r.Contains(it.Path)).ToList();
                foreach (var f in ItemsNeedToConvert.Value) {
                    Logger.Debug($"Need to convert: {f.Id} - {f.Name}");
                }
            }
        }

        public void SetCheckedList(IList<IMediaFile> checkedList) {
            CurrentState.Value = State.CHECKED;
            ItemsNeedToConvert.Value = checkedList;
            if (checkedList.Count == 0) {
                CurrentState.Value = State.DONE;
            }
        }

        public async void StartConvert() {
            var items = ItemsNeedToConvert.Value;
            if (items==null || items.Count == 0) {
                return;
            }
            CurrentState.Value = State.CONVERTING;
            
            var r = await Task.Run(async ()=>{
                return await Processor.Convert(items.Select(it => (it.Path, _dbService.GetConvertedFilePath(it))).ToList(), ioFile => {
                    _dbService.EditMediaFileStore(store => {
                        var rec = store.Enumerable().FirstOrDefault(it => string.Equals(it.Path, ioFile.inFile, StringComparison.OrdinalIgnoreCase));
                        if (rec != null) {
                            store.Update(rec, converted: true);
                        }
                        return true;
                    });
                });
            });
            CurrentState.Value = State.DONE;
            ItemsNeedToConvert.Value = null;
        }

        public void Cancel() {
            Processor.Cancel();
        }
    }

    public FastStartViewModel ViewModel { get; }

    public FastStartDialog(FastStartViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        CloseButtonText = "Cancel";
       
        ViewModel.NeedToConvert.Subscribe(need => {
            PrimaryButtonText = need ? "Convert" : "";
            CloseButtonText = need ? "Cancel" : "Close";
            DefaultButton = need ? ContentDialogButton.Primary : ContentDialogButton.Close;
        });
        CloseButtonClick += (sender, args) => {
            ViewModel.Processor.Cancel();
        };
        PrimaryButtonClick += (sender, args) => {
            args.Cancel = true;
            ViewModel.StartConvert();
        };
    }

    public static async Task ShowForCheckAndConvertAsync() {
        var model = new FastStartViewModel(App.GetService<IDBService>());
        var dialog = new FastStartDialog(model);
        await App.GetService<IDialogService>().Builder(dialog).ShowAsync();
    }

    public static async Task ShowForConvertAsync(List<IMediaFile> items) {
        var model = new FastStartViewModel(App.GetService<IDBService>());
        var dialog = new FastStartDialog(model);
        await App.GetService<IDialogService>().Builder(dialog).ShowAsync();
    }

    private void OnLoaded(object sender, RoutedEventArgs e) {
        DispatcherQueue.TryEnqueue(ViewModel.StartCheck);
    }
}
