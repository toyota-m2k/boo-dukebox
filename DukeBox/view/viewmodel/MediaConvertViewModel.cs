using DukeBox.DI.concrete;
using DukeBox.DI.contract;
using DukeBox.model;
using io.github.toyota32k.BooLib.Media;
using io.github.toyota32k.BooLib.Utils;
using Microsoft.UI;
using Microsoft.UI.Xaml.Media;
using Reactive.Bindings;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Concurrency;
using System.Reactive.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DukeBox.view.viewmodel;

public class MediaConvertViewModel {
    private UtLog Logger = new UtLog("MediaConvertViewModel");
    private int ResolutionToLength(VideoResolution res) {
        switch (res) {
            case VideoResolution.SD: return 720;
            default:
            case VideoResolution.HD: return 1280;
            case VideoResolution.FHD: return 1920;
            case VideoResolution.QHD: return 2560;
            case VideoResolution.UHD: return 3840;
        }
    }

    private VideoResolution LengthToResolution(int length) {
        if (length <= 720) return VideoResolution.SD;
        if (length <= 1280) return VideoResolution.HD;
        if (length <= 1920) return VideoResolution.FHD;
        if (length <= 2560) return VideoResolution.QHD;
        else return VideoResolution.UHD;
    }

    public ReactiveProperty<bool> UseFFMpeg = new(false);
    public ReactiveProperty<VideoResolution> Resolution = new(VideoResolution.HD);
    public VideoResolution[] ResolutionList { get; } = Enum.GetValues<VideoResolution>();
    public int MaxLengthInPixel => ResolutionToLength(Resolution.Value);
    public ReactiveProperty<int> CRF = new(ImmediateScheduler.Instance, 23);
    public ReadOnlyReactiveProperty<string> CRFHint { get; }
    public ReadOnlyReactiveProperty<Brush> CRFHintBrush { get; }
    public ReactiveProperty<int> MaxFrameRate = new(30);
    public ReactiveProperty<uint> MaxBitRate = new(2_000_000);

    public ReactiveProperty<string> SourceName { get; } = new();
    public ReactiveProperty<bool> HasError { get; } = new();
    public ReactiveProperty<IAnalysis?> SourceInfo { get; } = new();
    public ReactiveProperty<IAnalysis?> DestinationInfo { get; } = new();

    public record BitRateItem(uint Value) {
        public string Label => $"{Value / 1_000_000.0:0.#} Mbps";
        public override string ToString() => Label;
    }
    public ObservableCollection<BitRateItem> BitRateList { get; } = [
        new(1_000_000), new(2_000_000), new(4_000_000), new(8_000_000), new(16_000_000)
    ];

    private BitRateItem FindOrAddBitRate(uint value) {
        var item = BitRateList.FirstOrDefault(it => it.Value == value);
        if (item != null) return item;
        item = new BitRateItem(value);
        int index = 0;
        while (index < BitRateList.Count && BitRateList[index].Value < value) index++;
        BitRateList.Insert(index, item);
        return item;
    }
    public ReactiveProperty<bool> AutoBitRate = new(true);
    public ReactiveProperty<PresetQuality> AutoQuality = new(PresetQuality.Std);
    public BitrateDirective MaxBitRateDirective => new BitrateDirective(AutoBitRate.Value, AutoQuality.Value, MaxBitRate.Value);
    public ReactiveProperty<BitRateItem?> SelectedBitRate = new();
    public ReactiveProperty<VideoCodecOption> CodecOption = new(VideoCodecOption.NoChange);
    public VideoCodecOption[] CodecOptionList { get; } = Enum.GetValues<VideoCodecOption>();

    //public ReactiveProperty<bool> ShowEditorPanel { get; } = new(true);
    public ReactiveCommand SaveAsCommand { get; } = new();
    private readonly ISettingsService _settingsService;
    private readonly IDialogService _dialogService;
    private readonly IDBService _dBService;

    public MediaConvertViewModel(ISettingsService settingsService, IDialogService dialogService, IDBService dBService) {
        _settingsService = settingsService;
        _dialogService = dialogService;
        _dBService = dBService;
        UseFFMpeg.Value = settingsService.UseFFMpeg;
        //MaxLengthInPixel.Value = settingsService.MaxLengthInPixel;
        Resolution.Value = LengthToResolution(settingsService.MaxLengthInPixel);
        CRF.Value = settingsService.CRF;
        MaxFrameRate.Value = settingsService.MaxFrameRate;
        MaxBitRate.Value = settingsService.MaxBitRate;
        CodecOption.Value = settingsService.OutputVideoCodec;

        MaxBitRate.Subscribe(v => SelectedBitRate.Value = FindOrAddBitRate(v));
        SelectedBitRate.Subscribe(item => {
            if (item != null) MaxBitRate.Value = item.Value;
        });

        //SaveSettingsAsDefaultCommand.Subscribe(() => {
        //    settingsService.UseFFMpeg = UseFFMpeg.Value;
        //    //settingsService.MaxLengthInPixel = MaxLengthInPixel.Value;
        //    settingsService.MaxLengthInPixel = MaxLengthInPixel;
        //    settingsService.CRF = CRF.Value;
        //    settingsService.MaxFrameRate = MaxFrameRate.Value;
        //    settingsService.OutputVideoCodec = CodecOption.Value;
        //    settingsService.Save();
        //});
        //HideEditorPanelCommand.Subscribe(() => ShowEditorPanel.Value = false);
        //ShowEditorPanelCommand.Subscribe(() => ShowEditorPanel.Value = true);

        CRFHint = CRF.Select(crf => crf switch {
            0 => "Lossless",
            < 18 => "Extreme",
            < 22 => "High",
            23 => "Standard",
            < 26 => "Practical",
            < 30 => "Compact",
            _ => "Dreadful"
        }).ToReadOnlyReactiveProperty<string>();

        CRFHintBrush = CRF.Select(crf => crf switch {
            < 18 => new SolidColorBrush(Colors.Red),
            < 22 => new SolidColorBrush(Colors.Blue),
            < 26 => new SolidColorBrush(Colors.Green),
            < 30 => new SolidColorBrush(Colors.Orange),
            _ => new SolidColorBrush(Colors.Red)
        }).ToReadOnlyReactiveProperty<Brush>();
    }

    /// <summary>
    /// 設定値の変更通知
    /// </summary>
    public IObservable<System.Reactive.Unit> SettingsChanged =>
        Observable.Merge(
            UseFFMpeg.Select(_ => System.Reactive.Unit.Default),
            Resolution.Select(_ => System.Reactive.Unit.Default),
            CRF.Select(_ => System.Reactive.Unit.Default),
            MaxFrameRate.Select(_ => System.Reactive.Unit.Default),
            MaxBitRate.Select(_ => System.Reactive.Unit.Default),
            AutoBitRate.Select(_ => System.Reactive.Unit.Default),
            AutoQuality.Select(_ => System.Reactive.Unit.Default),
            CodecOption.Select(_ => System.Reactive.Unit.Default));

    //public EditConvertSettings ToSettings() {
    //    return new EditConvertSettings {
    //        UseFFMpeg = UseFFMpeg.Value,
    //        MaxLengthInPixel = MaxLengthInPixel,
    //        CRF = CRF.Value,
    //        MaxFrameRate = MaxFrameRate.Value,
    //        MaxBitRate = MaxBitRate.Value,
    //        AutoBitRate = AutoBitRate.Value,
    //        AutoQuality = AutoQuality.Value,
    //        CodecOption = CodecOption.Value,
    //    };
    //}

    //public void ApplySettings(EditConvertSettings settings) {
    //    Resolution.Value = LengthToResolution(settings.MaxLengthInPixel);
    //    CRF.Value = settings.CRF;
    //    MaxFrameRate.Value = settings.MaxFrameRate;
    //    MaxBitRate.Value = settings.MaxBitRate;
    //    AutoBitRate.Value = settings.AutoBitRate;
    //    AutoQuality.Value = settings.AutoQuality;
    //    CodecOption.Value = settings.CodecOption;
    //}


    #region Conversion

    public ReactiveProperty<bool> IsConverting { get; } = new(false);
    public ReactiveProperty<double> Progress { get; } = new(0.0);
    public ReactiveProperty<string> ProgressMessage { get; } = new();

    private CancellationTokenSource? _cancellationSource;

    public async Task<bool> Convert(IMediaFile file) {
        if (IsConverting.Value || _cancellationSource!=null) {
            return false;
        }
        HasError.Value = false;
        DestinationInfo.Value = null;
        IsConverting.Value = true;
        _cancellationSource = new CancellationTokenSource();

        var inFile = file.Path;
        var outFile = _dBService.GetConvertedFilePath(file);

        try {
            var converter = new MediaProcessor(UseFFMpeg.Value) {
                PreferCodec = CodecOption.Value,
                MaxLengthInPixel = MaxLengthInPixel,
                MaxFrameRate = MaxFrameRate.Value,
                MaxBitRate = MaxBitRateDirective,
                CRF = CRF.Value
            };
            var progress = new Progress();
            progress.OnProgressChanged += (p) => {
                Progress.Value = p.PercentOfTime;
                ProgressMessage.Value = p.ComposeDurationMessage();
            };
            var result = await converter.CompressAsync(inFile, outFile, progress, _cancellationSource.Token);
            if (result.Result) {
                DestinationInfo.Value = result.After;
                _dBService.EditMediaFileStore(store => {
                    store.Update(file, converted: true);
                    return true;
                });
                return true;
            }
            else {
                throw new Exception($"Conversion failed.", result.Exception);
            }
        }
        catch (OperationCanceledException) {
            return false;
        }
        catch (Exception ex) {
            Logger.Error(ex, "Error during conversion.");
            FileUtil.SafeDelete(outFile);
            _dBService.EditMediaFileStore(store => {
                store.Update(file, converted: false);
                return true;
            });
            HasError.Value = true;
            return false;
        }
        finally {
            _cancellationSource.Dispose();
            _cancellationSource = null;
            IsConverting.Value = false;
        }
    }

    public void Cancel() {
        _cancellationSource?.Cancel();
    }

    #endregion
}
