using DukeBox.DI.contract;
using DukeBox.model;
using DukeBox.view.viewmodel;
using io.github.toyota32k.BooLib.Utils;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Linq;
using System.Reactive.Linq;
using System.Threading.Tasks;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace DukeBox.view.dialog;

public sealed partial class ConvertItemDialog : ContentDialog {
    public MediaConvertViewModel ConvertModel { get; }

    public ConvertItemDialog(MediaConvertViewModel vm) {
        ConvertModel = vm;
        InitializeComponent();
        ConvertModel.IsConverting.Subscribe(isConverting => {
            if (isConverting) {
                IsPrimaryButtonEnabled = false;
                CloseButtonText = "Cancel";
            } else {
                IsPrimaryButtonEnabled = true;
                CloseButtonText = "Close";
            }
        });
        ConvertModel.IsProcessed.Subscribe(isProcessed => {
            if (isProcessed) {
                DefaultButton = ContentDialogButton.Close;
            } else {
                DefaultButton = ContentDialogButton.Primary;
            }
        });
        var uiContext = new DispatcherQueueSynchronizationContext(DispatcherQueue);
        ConvertModel.SourceInfo.ObserveOn(uiContext).Subscribe(it => {
            AnalysisView.Analysis = it;
        });
        ConvertModel.DestinationInfo.ObserveOn(uiContext).Subscribe(it => {
            AnalysisView.SecondaryAnalysis = it;
        });
        //ConvertModel.UseFFMpeg.Subscribe(async it => {
        //    var proc = new MediaProcessor(it);
        //    ConvertModel.SourceInfo.Value = await proc.AnalyzeAsync(file.Path);
        //    if (file.Converted) {
        //        ConvertModel.DestinationInfo.Value = await proc.AnalyzeAsync(ConvertModel.ConvertedFilePath);
        //    }
        //});
        PrimaryButtonText = "Convert";
        CloseButtonText = "Close";
        DefaultButton = ContentDialogButton.Primary;
        PrimaryButtonClick += OnPrimaryButtonClick;
        CloseButtonClick += OnCloseButtonClick;
    }

    private async void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args) {
        args.Cancel = true; // ダイアログは閉じない
        if (ConvertModel.IsConverting.Value) return;
        CloseButtonText = "Cancel";
        await ConvertModel.Convert();
    }

    private void OnCloseButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args) {
        if (ConvertModel.IsConverting.Value) {
            args.Cancel = true;
            ConvertModel.Cancel();
        }
    }

    private void OnBitRateTextSubmitted(ComboBox sender, ComboBoxTextSubmittedEventArgs args) {
        args.Handled = true;
        var model = ConvertModel;
        if (model == null) return;
        var text = args.Text.Trim().ToLowerInvariant().Replace("mbps", "").Replace("m", "").Trim();
        if (double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) && v > 0) {
            // 1000未満はMbps、それ以上はbpsとみなす
            var bps = v < 1000 ? (uint)Math.Round(v * 1_000_000) : (uint)Math.Round(v);
            model.MaxBitRate.Value = bps;
        }
        sender.SelectedItem = model.SelectedBitRate.Value;
        sender.Text = model.SelectedBitRate.Value?.Label ?? string.Empty;
    }

    public static async Task ConvertItem(IMediaFile file, IMediaListSource listSource ) {
        var dialogService = App.GetService<IDialogService>();
        var dbService = App.GetService<IDBService>();
        var settingsService = App.GetService<ISettingsService>();
        var vm = new MediaConvertViewModel(settingsService, dialogService, dbService, listSource, file);
        var dlg = new ConvertItemDialog(vm);
        var r = await dialogService.Builder(dlg)
            .Title("Transcode")
            .ShowAsync();
    }
}
