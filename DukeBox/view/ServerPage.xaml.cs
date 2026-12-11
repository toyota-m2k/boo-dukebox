using DukeBox.DI.contract;
using DukeBox.model;
using DukeBox.view.dialog;
using DukeBox.view.viewmodel;
using io.github.toyota32k.BooLib.Utils;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using static io.github.toyota32k.BooLib.Media.Progress;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace DukeBox.view;

/// <summary>
/// An empty page that can be used on its own or navigated to within a Frame.
/// </summary>
public sealed partial class ServerPage : Page, INavigationAware, IMediaListSource {
    private readonly UtLog Logger = new UtLog("ServerPage");
    private readonly IListingFileService _listingFileService = App.GetService<IListingFileService>();
    private HashSet<long>? _pendingSelectionIds;
    private IMediaFile? _contextItem;
    public ServerPageViewModel ViewModel { get; } = App.GetService<ServerPageViewModel>();

    public ServerPage() {
        InitializeComponent();
    }

    private void OnMediaFileReplacing(object? sender, EventArgs e) {
        // Keep the original selection across replacements until the queued restoration runs.
        _pendingSelectionIds ??= tableView.SelectedItems.OfType<IMediaFile>()
            .Select(it => it.Id).ToHashSet();
    }

    private void OnMediaFileReplaced(object? sender, EventArgs e) {
        var selectedIds = _pendingSelectionIds;
        if (selectedIds == null) return;

        if (!DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => {
            if (!ReferenceEquals(_pendingSelectionIds, selectedIds)) return;
            _pendingSelectionIds = null;

            var selected = tableView.Items.OfType<IMediaFile>()
                .Where(it => selectedIds.Contains(it.Id)).ToArray();
            tableView.SelectedItems.Clear();
            foreach (var item in selected) {
                tableView.SelectedItems.Add(item);
            }
        })) {
            _pendingSelectionIds = null;
            Logger.Warn("Failed to enqueue selection restoration.");
        }
    }

    private void OnCategorySelectionChanged(object sender, SelectionChangedEventArgs e) {
        categoryFlyout.Hide();
    }

    private void OnCellEditing(object sender, WinUI.TableView.TableViewCellEditEndingEventArgs e) {
    }

    /**
     * 現在の TableView にはバグがある。
     * 1. セルをダブルクリックして、編集状態にする。
     * 2. 編集中のセルの外側（他のセルなど）をクリックして編集を解除しようとする。
     * この操作を行うと、
     *  App.UnhandledException --> ArgumentOutOfRangeException
     * で強制終了する。
     * 
     * バグが修正されない限り回避できそうにないので、
     * OnBeginningEdit() で編集開始をキャンセルして、編集用ダイアログを表示することとした。
     * 将来、バグが改修されたら、OnCellEditedの処理を復活したい。
     */
    private void OnCellEdited(object sender, WinUI.TableView.TableViewCellEditEndedEventArgs e) {
        Logger.Debug($"{e.Cell}/{e.Column.Header}");
        if (e.EditAction == WinUI.TableView.TableViewEditAction.Commit) {
            Logger.Debug("Edit committed");
            if (e.DataItem is model.IMediaFile file) {
                ViewModel.UpdateMediaFile(file);
            }
        }
    }

    private void OnCellDoubleTapped(object sender, WinUI.TableView.TableViewCellDoubleTappedEventArgs e) {
        Logger.Debug($"{e.Cell.Name} - {(e.Item as IMediaFile)?.Name??"null"}");

    }

    private void OnRowDoubleTapped(object sender, WinUI.TableView.TableViewRowDoubleTappedEventArgs e) {
        Logger.Debug($"ROW: {(e.Item as IMediaFile)?.Name ?? "null"}");
    }

    private void OnBeginningEdit(object sender, WinUI.TableView.TableViewBeginningEditEventArgs e) {
        Logger.Debug($"{e.Column.Header} - {(e.DataItem as IMediaFile)?.Name ?? "null"}");
        e.Cancel = true;
        _ = ViewModel.EditItemProps(e.DataItem as IMediaFile, this);
    }

    private void OnCellContextFlyoutOpening(object sender, WinUI.TableView.TableViewCellContextFlyoutEventArgs e) {
        _contextItem = null;
        if (e.Cell.Column != nameColumn || e.Item is not IMediaFile file) {
            e.Handled = true;
            return;
        }
        _contextItem = file;
        convertMenuItem.IsEnabled = file.BooMediaType == "v";
    }

    private async void OnPropertyClick(object sender, RoutedEventArgs e) {
        if (_contextItem is { } file) {
            await ViewModel.EditItemProps(file, this);
        }
    }

    private async void OnConvertClick(object sender, RoutedEventArgs e) {
        if (_contextItem is { } file) {
            await ConvertItemDialog.ConvertItem(App.GetService<IDialogService>(), file, this);
        }
    }

    private async void OnPlayClick(object sender, RoutedEventArgs e) {
        if (_contextItem is not { } file) return;
        try {
            if (FileUtil.OpenWithAssociatedApp(file.Path)) return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
            Logger.Error(ex, $"Failed to open '{file.Path}'");
        }
        Logger.Error($"Failed to open '{file.Path}'");
        await App.GetService<IDialogService>().ShowMessage("Play", $"Could not open file: {file.Path}");
    }

    private async void OnOpenInExplorerClick(object sender, RoutedEventArgs e) {
        if (_contextItem is not { } file) return;
        try {
            var directory = Path.GetDirectoryName(file.Path);
            if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory)) {
                var startInfo = new ProcessStartInfo { FileName = "explorer.exe", UseShellExecute = true };
                startInfo.ArgumentList.Add(directory);
                using var process = Process.Start(startInfo);
                return;
            }
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
            Logger.Error(ex, $"Failed to open the directory for '{file.Path}'");
        }
        Logger.Error($"Failed to open the directory for '{file.Path}'");
        await App.GetService<IDialogService>().ShowMessage("Open in Explorer", $"Could not open the directory for: {file.Path}");
    }

    IList<IMediaFile> IMediaListSource.GetMediaList(MediaListMode mode) {
        switch (mode) {
            case MediaListMode.SELECTED:
                return tableView.SelectedItems.OfType<IMediaFile>().ToList();
            case MediaListMode.LISTED:
                return tableView.Items.OfType<IMediaFile>().ToList();
            case MediaListMode.ALL:
            default:
                return ViewModel.AllFiles;
        }
    }
    IMediaFile? IMediaListSource.CurrentItem {
        get {
            return App.GetService<IMainThreadService>().Run(() => {
                return tableView.SelectedItem as IMediaFile;
            });
        }
        set {
            if (value != null) {
                DispatcherQueue.TryEnqueue(() => {
                    var item = tableView.Items.OfType<IMediaFile>()
                        .FirstOrDefault(it => it.Id == value.Id);

                    if (item == null) {
                        Logger.Warn($"Item is not displayed: Id={value.Id}");
                        return;
                    }
                    tableView.SelectedItem = item;
                    tableView.ScrollIntoView(item);
                });
            }
        }
    }

    public void OnPageActivated() {
        ViewModel.DisplayedMediaListSource = this;
        _listingFileService.MediaFileReplacing += OnMediaFileReplacing;
        _listingFileService.MediaFileReplaced += OnMediaFileReplaced;
        //_ = FastStartDialog.ShowForCheckAndConvertAsync();
    }

    public void OnPageLeaving() {
        _listingFileService.MediaFileReplacing -= OnMediaFileReplacing;
        _listingFileService.MediaFileReplaced -= OnMediaFileReplaced;
        _pendingSelectionIds = null;
        ViewModel.DisplayedMediaListSource = null;  // WeakReferenceにしているけど、確実にクリア
    }

    private async void OnDateRangeClick(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) {
        await DateRangeDialog.Show(App.GetService<DI.contract.IDialogService>(), ViewModel);

    }
}
