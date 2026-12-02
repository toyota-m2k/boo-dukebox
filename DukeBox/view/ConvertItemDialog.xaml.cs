using DukeBox.DI.contract;
using DukeBox.model;
using DukeBox.view.viewmodel;
using io.github.toyota32k.BooLib.Media;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Reactive.Linq;
using System.Threading.Tasks;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace DukeBox.view;

public sealed partial class ConvertItemDialog : ContentDialog {
    public MediaConvertViewModel ConvertModel { get; }

    public ConvertItemDialog(IMediaFile file) {
        ConvertModel = App.GetService<MediaConvertViewModel>();
        InitializeComponent();
        ConvertModel.SourceName.Value = file.Name;
        ConvertModel.IsConverting.Subscribe(isConverting => {
            IsPrimaryButtonEnabled = !isConverting;
        });
        var uiContext = new DispatcherQueueSynchronizationContext(DispatcherQueue);
        ConvertModel.SourceInfo.ObserveOn(uiContext).Subscribe(it => {
            AnalysisView.Analysis = it;
        });
        ConvertModel.DestinationInfo.ObserveOn(uiContext).Subscribe(it => {
            AnalysisView.SecondaryAnalysis = it;
        });
        ConvertModel.UseFFMpeg.Subscribe(async it => {
            var proc = new MediaProcessor(it);
            ConvertModel.SourceInfo.Value = await proc.AnalyzeAsync(file.Path);
        });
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

    public static async Task ConvertItem(IDialogService dialogService, IMediaFile file) {
        var dlg = new ConvertItemDialog(file);
        await dialogService.Builder(dlg)
            .Title("Transcode")
            .CloseButton("Cancel", isDefault:false, onClick:(s,e) => {
                dlg.ConvertModel.Cancel();
            })
            .PrimaryButton("Convert", isDefault:true, onClick:async (s,e) => {
                e.Cancel = true; // ダイアログは閉じない
                if (await dlg.ConvertModel.Convert(file)) {
                    dlg.CloseButtonText = "Close";
                }
            })
            .ShowAsync();

    }
}
