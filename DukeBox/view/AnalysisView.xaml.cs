using io.github.toyota32k.BooLib.Media;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Foundation;
using Windows.Foundation.Collections;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace DukeBox.view; 
public sealed partial class AnalysisView : UserControl {
    #region Analysis DependencyProperty
    public static readonly DependencyProperty AnalysisProperty =
        DependencyProperty.Register(
            nameof(Analysis),
            typeof(IAnalysis),
            typeof(AnalysisView),
            new PropertyMetadata(null, OnViewModelChanged));

    public IAnalysis? Analysis {
        get => (IAnalysis?)GetValue(AnalysisProperty);
        set => SetValue(AnalysisProperty, value);
    }
    public static readonly DependencyProperty SecondaryAnalysisProperty =
        DependencyProperty.Register(
            nameof(SecondaryAnalysis),
            typeof(IAnalysis),
            typeof(AnalysisView),
            new PropertyMetadata(null, OnViewModelChanged));

    public IAnalysis? SecondaryAnalysis {
        get => (IAnalysis?)GetValue(SecondaryAnalysisProperty);
        set => SetValue(SecondaryAnalysisProperty, value);
    }


    private static void OnViewModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
        if (d is AnalysisView view) {
            view.Update();
        }
    }

    #endregion


    public AnalysisView() {
        InitializeComponent();
        Update();
    }

    public void Update() {
        _grid.Children.Clear();
        _grid.RowDefinitions.Clear();
        _grid.ColumnDefinitions.Clear();
        if (Analysis is null || Analysis.IsEmpty) {
            return;
        }
        _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });  // label
        _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        if (SecondaryAnalysis is not null && !SecondaryAnalysis.IsEmpty) {
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            AddHeaderRow("Source", "Converted");
        }

        AddSectionRow("General");
        AddRow("File Size", FormatSize(Analysis.Size), SecondaryAnalysis is not null ? FormatSize(SecondaryAnalysis.Size) : null);
        AddRow("Duration", FormatDuration(Analysis.Duration), SecondaryAnalysis is not null ? FormatDuration(SecondaryAnalysis.Duration) : null);
        AddRow("Creation Date", Analysis.CreationDate?.ToLocalTime().ToString("yyyy/MM/dd HH:mm:ss") ?? "-", SecondaryAnalysis?.CreationDate?.ToLocalTime().ToString("yyyy/MM/dd HH:mm:ss") ?? null);

        AddSectionRow("Video");
        var v = Analysis.Video;
        var v2 = SecondaryAnalysis?.Video;
        if (v.IsEmpty) {
            AddRow("", "No video stream", "-");
        } else {
            AddRow("Codec", Or(v, v.CodecName), v2 is not null ? Or(v2, v2.CodecName) : null);
            AddRow("Profile", Or(v, v.Profile), v2 is not null ? Or(v2, v2.Profile) : null);
            AddRow("Resolution", Or(v, $"{v.Width} x {v.Height}"), v2 is not null ? Or(v2, $"{v2.Width} x {v2.Height}") : null);
            AddRow("Frame Rate", Or(v, $"{v.FrameRate.ToString("0.##", CultureInfo.InvariantCulture)} fps"), v2 is not null ? $"{v2.FrameRate.ToString("0.##", CultureInfo.InvariantCulture)} fps" : null);
            AddRow("Bit Rate", Or(v, FormatBitRate(v.BitRate)), v2 is not null ? FormatBitRate(v2.BitRate) : null);
            AddRow("Duration", Or(v, FormatDuration(v.Duration)), v2 is not null ? FormatDuration(v2.Duration) : null);
        }

        AddSectionRow("Audio");
        var a = Analysis.Audio;
        var a2 = SecondaryAnalysis?.Audio;
        if (a.IsEmpty) {
            AddRow("", "No audio stream", "-");
        }
        else {
            AddRow("Codec", Or(a, a.CodecName), a2 is not null ? Or(a2, a2.CodecName) : null);
            AddRow("Profile", Or(a, a.Profile), a2 is not null ? Or(a2, a2.Profile) : null);
            AddRow("Channels", Or(a, a.Channels.ToString()), a2 is not null ? Or(a2, a2.Channels.ToString()) : null);
            AddRow("Sample Rate", Or(a, $"{a.SampleRate:N0} Hz"), a2 is not null ? $"{a2.SampleRate:N0} Hz" : null);
            AddRow("Bit Rate", Or(a, FormatBitRate(a.BitRate)), a2 is not null ? FormatBitRate(a2.BitRate) : null);
            AddRow("Duration", Or(a, FormatDuration(a.Duration)), a2 is not null ? FormatDuration(a2.Duration) : null);
        }
    }

    private static string Or(IMediaInfo info, string value) {
        if (info.IsEmpty) return "-";
        return string.IsNullOrEmpty(value) ? "-" : value;
    }

    private int NextRow() {
        _grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        return _grid.RowDefinitions.Count - 1;
    }

    private void AddHeaderRow(string first, string second) {
        var row = NextRow();
        var tb = new TextBlock { Text = first, FontWeight = FontWeights.SemiBold };
        Grid.SetRow(tb, row);
        Grid.SetColumn(tb, 1);
        _grid.Children.Add(tb);

        tb = new TextBlock { Text = second, FontWeight = FontWeights.SemiBold };
        Grid.SetRow(tb, row);
        Grid.SetColumn(tb, 2);
        _grid.Children.Add(tb);
    }

    private void AddSectionRow(string title) {
        var row = NextRow();
        var tb = new TextBlock {
            Text = title,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)Application.Current.Resources["AccentTextFillColorPrimaryBrush"],
            Margin = new Thickness(0, row == 0 ? 0 : 8, 0, 0),
        };
        Grid.SetRow(tb, row);
        Grid.SetColumnSpan(tb, _grid.ColumnDefinitions.Count);
        _grid.Children.Add(tb);
    }

    private void AddRow(string label, string value, string? value2) {
        var row = NextRow();
        var labelText = new TextBlock {
            Text = label,
            Margin = new Thickness(12, 0, 0, 0),
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
        };
        Grid.SetRow(labelText, row);
        Grid.SetColumn(labelText, 0);
        _grid.Children.Add(labelText);

        var valueText = new TextBlock { Text = value, IsTextSelectionEnabled = true, TextWrapping = TextWrapping.Wrap };
        Grid.SetRow(valueText, row);
        Grid.SetColumn(valueText, 1);
        _grid.Children.Add(valueText);

        if (value2 is not null) {
            var value2Text = new TextBlock { Text = value2, IsTextSelectionEnabled = true, TextWrapping = TextWrapping.Wrap };
            Grid.SetRow(value2Text, row);
            Grid.SetColumn(value2Text, 2);
            _grid.Children.Add(value2Text);
        }
    }

    private static string FormatSize(long size) {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double v = size;
        int i = 0;
        while (v >= 1024 && i < units.Length - 1) {
            v /= 1024;
            i++;
        }
        return i == 0 ? $"{size} {units[i]}" : $"{v:F1} {units[i]} ({size:N0} B)";
    }

    private static string FormatBitRate(long bps) {
        if (bps <= 0) return "-";
        if (bps >= 1_000_000) return $"{bps / 1_000_000.0:F2} Mbps";
        if (bps >= 1_000) return $"{bps / 1_000.0:F0} kbps";
        return $"{bps} bps";
    }

    private static string FormatDuration(TimeSpan d) {
        return d.TotalHours >= 1 ? d.ToString(@"h\:mm\:ss\.fff") : d.ToString(@"m\:ss\.fff");
    }
}
