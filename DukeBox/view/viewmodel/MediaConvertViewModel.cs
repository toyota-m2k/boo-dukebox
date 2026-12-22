using DukeBox.DI.concrete;
using DukeBox.DI.contract;
using DukeBox.model;
using DukeBox.scanner;
using io.github.toyota32k.BooLib.Media;
using io.github.toyota32k.BooLib.Media.ffmpeg;
using io.github.toyota32k.BooLib.Utils;
using Microsoft.UI;
using Microsoft.UI.Xaml.Media;
using Reactive.Bindings;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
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
    public ReactiveProperty<string> CRFHint { get; } = new();
    public ReactiveProperty<Brush> CRFHintBrush { get; } = new();
    public ReactiveProperty<int> MaxFrameRate = new(30);
    public ReactiveProperty<uint> MaxBitRate = new(2_000_000);

    public ReactiveProperty<IMediaFile?> SourceFile { get; } = new();
    public ReadOnlyReactiveProperty<string> SourceName { get; }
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
    //public ReactiveProperty<IAnalysis?> Analysis { get; } = new();

    //public ReactiveProperty<bool> ShowEditorPanel { get; } = new(true);
    public ReactiveCommand SaveAsCommand { get; } = new();
    
    public ReactiveCommand AnalyzeCommand { get; } = new();
    public ReadOnlyReactiveProperty<GGEncoder> Encoder { get; }
    public ReactiveProperty<GGEncoder?> BestEncoder { get; } = new();
    public ReadOnlyReactiveProperty<int> MinCRF { get; }
    public ReadOnlyReactiveProperty<string> EncoderName { get; }
    
    private readonly ISettingsService _settingsService;
    private readonly IDialogService _dialogService;
    private readonly IDBService _dBService;
    private IMediaListSource _mediaListSource;
    private List<IMediaFile> TargetList;

    public ReactiveProperty<bool> HasNext { get; } = new();
    public ReactiveProperty<bool> HasPrev { get; } = new();
    public ReactiveCommand NextCommand { get; } = new();
    public ReactiveCommand PrevCommand { get; } = new();

    public MediaConvertViewModel(ISettingsService settingsService, IDialogService dialogService, IDBService dBService, IMediaListSource source, IMediaFile initialFile) {
        _settingsService = settingsService;
        _dialogService = dialogService;
        _dBService = dBService;
        _mediaListSource = source;
        TargetList = _mediaListSource.GetMediaList(MediaListMode.LISTED).Where(it => it.BooMediaType == "v").ToList();
        SourceName = SourceFile.Select(f => f?.Name ?? "").ToReadOnlyReactiveProperty<string>();
        Task.Run(async () => {
            var best = GGEncoder.BestEncoder;
            _dialogService.DispatcherQueue?.TryEnqueue(() => {
                BestEncoder.Value = best;
            });
        });
        UseFFMpeg.Value = settingsService.UseFFMpeg;
        //MaxLengthInPixel.Value = settingsService.MaxLengthInPixel;
        Resolution.Value = LengthToResolution(settingsService.MaxLengthInPixel);
        CRF.Value = settingsService.CRF;
        MaxFrameRate.Value = settingsService.MaxFrameRate;
        MaxBitRate.Value = settingsService.MaxBitRate;
        CodecOption.Value = settingsService.OutputVideoCodec;

        Encoder = UseFFMpeg.CombineLatest(BestEncoder, (ffmpeg,best) => ffmpeg && best!=null ? best : GGEncoder.Software).ToReadOnlyReactiveProperty<GGEncoder>();
        MinCRF = Encoder.Select(enc => enc.MinCRF).ToReadOnlyReactiveProperty<int>();
        EncoderName = Encoder.Select(enc => enc.Label).ToReadOnlyReactiveProperty<string>();
        SourceFile.Subscribe(async (item) => {
            if (item == null) {
                SourceInfo.Value = null;
                DestinationInfo.Value = null;
            }
            else {
                //var processor = new MediaProcessor(ffmpeg);
                var processor = MediaProcessor.SharedInstance;
                var srcAnalysis = await processor.AnalyzeAsync(item.Path);
                var dstAnalysis = item.Converted ? await processor.AnalyzeAsync(ConvertedFilePath) : null;
                _dialogService.DispatcherQueue?.TryEnqueue(() => {
                    SourceInfo.Value = srcAnalysis;
                    DestinationInfo.Value = dstAnalysis;
                });
            }
        });

        NextCommand.Subscribe(() => {
            UpdateSourceFile(+1);
        });
        PrevCommand.Subscribe(() => {
            UpdateSourceFile(-1);
        });


        MaxBitRate.Subscribe(v => SelectedBitRate.Value = FindOrAddBitRate(v));
        SelectedBitRate.Subscribe(item => {
            if (item != null) MaxBitRate.Value = item.Value;
        });

        Observable.CombineLatest(Encoder, CRF, CodecOption, SourceInfo, (enc, crf, codec, analysis) => {
            SupportedCodec supportedCodec = codec switch {
                VideoCodecOption.H264 => SupportedCodec.AVC,
                VideoCodecOption.H265 => SupportedCodec.HEVC,
                _ => analysis?.Video.CodecName.Contains("HEVC", StringComparison.OrdinalIgnoreCase) == true ? SupportedCodec.HEVC : SupportedCodec.AVC 
            };
            var (minCRF, maxCRF) = supportedCodec switch { 
                SupportedCodec.AVC => (enc.PracticalMinCRF, enc.PracticalMaxCRF),
                SupportedCodec.HEVC => (enc.HevcPracticalMinCRF, enc.HevcPracticalMaxCRF),
                _ => (enc.PracticalMinCRF, enc.PracticalMaxCRF)
            };
            if (crf == enc.MinCRF && !string.IsNullOrEmpty(enc.MinCRFDescription)) {
                CRFHint.Value = enc.MinCRFDescription;
                CRFHintBrush.Value = new SolidColorBrush(Colors.Red);
            }
            else if (crf < minCRF) {
                CRFHint.Value = "Excessive";
                CRFHintBrush.Value = new SolidColorBrush(Colors.Red);
            }
            else if (crf <= Math.Max(maxCRF-2, 23)) {
                CRFHint.Value = "Practical";
                CRFHintBrush.Value = new SolidColorBrush(Colors.Green);
            }
            else if (crf < maxCRF+3) {
                CRFHint.Value = "Compact";
                CRFHintBrush.Value = new SolidColorBrush(Colors.Blue);
            }
            else {
                CRFHint.Value = "Poor";
                CRFHintBrush.Value = new SolidColorBrush(Colors.Red);
            }
            return System.Reactive.Unit.Default;
        }).Subscribe();

        SetSourceFile(initialFile);
    }

    public void SetSourceFile(IMediaFile file) {
        var list = TargetList;
        SetSourceFileByIndex(list.IndexOfEx(it=>it.Id==file.Id));
    }

    public void SetSourceFileByIndex(int index) {
        var list = TargetList;
        if (index < 0 || list.Count<=index) return;

        var item = list[index];
        SourceFile.Value = item;
        HasNext.Value = index + 1 < list.Count;
        HasPrev.Value = 0 < index;
        _mediaListSource.CurrentItem = item;
        IsProcessed.Value = false;
    }

    public void UpdateSourceFile(int offset) {
        var list = TargetList;
        var current = SourceFile.Value;
        if (current == null) return;
        var index = list.IndexOfEx(it => it.Id == current.Id);
        if (index < 0) return;
        SetSourceFileByIndex(index + offset);
    }

    public void SaveSettings() {
        _settingsService.UseFFMpeg = UseFFMpeg.Value;
        _settingsService.MaxLengthInPixel = MaxLengthInPixel;
        _settingsService.CRF = CRF.Value;
        _settingsService.MaxFrameRate = MaxFrameRate.Value;
        _settingsService.OutputVideoCodec = CodecOption.Value;
        _settingsService.Save();
    }

    #region Conversion

    public ReactiveProperty<bool> IsConverting { get; } = new(false);
    public ReactiveProperty<bool> IsProcessed { get; } = new(false);
    public ReactiveProperty<double> Progress { get; } = new(0.0);
    public ReactiveProperty<string> ProgressMessage { get; } = new();

    private CancellationTokenSource? _cancellationSource;

    public string ConvertedFilePath => (SourceFile.Value!=null) ? _dBService.GetConvertedFilePath(SourceFile.Value) : string.Empty;

    public async Task<bool> Convert() {
        if (IsConverting.Value || _cancellationSource!=null) {
            Logger.Error("Convert() called while already converting.");
            return false;
        }
        var file = SourceFile.Value;
        if (file == null) {
            Logger.Error("SourceFile is null.");
            return false;
        }
        var orgMeta = await MediaMetaDataRetriever.FromPathAsync(file.Path) as IAVMetaData;
        if (orgMeta == null) {
            Logger.Error($"Failed to retrieve metadata for file: {file.Path}");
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
                    store.Update(file, converted: true, size: result.After.Size, duration:(long)result.After.Duration.TotalMilliseconds);
                    return true;
                });
                SaveSettings();
                IsProcessed.Value = true;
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
            var fi = new FileInfo(file.Path);
            _dBService.EditMediaFileStore(store => {
                store.Update(file, converted: false, size: fi.Length, duration:(long)orgMeta.Duration.TotalMilliseconds);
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
