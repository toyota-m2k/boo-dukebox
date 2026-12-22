using DukeBox.DI.contract;
using DukeBox.view.viewmodel;
using io.github.toyota32k.BooLib.Utils;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace DukeBox.view; 
public sealed partial class EntryPage : Page, INavigationAware {
    private readonly UtLog Logger = new UtLog("EntryPage");
    EntryPageViewModel ViewModel { get; } = App.GetService<EntryPageViewModel>();
    public EntryPage() {
        InitializeComponent();
    }

    private void Folders_DragOver(object sender, DragEventArgs e) {
        if (e.DataView.Contains(StandardDataFormats.StorageItems)) {
            e.AcceptedOperation = DataPackageOperation.Copy;
        }
        e.Handled = true;
    }

    private async void Folders_Drop(object sender, DragEventArgs e) {
        e.Handled = true;
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) {
            return;
        }

        IReadOnlyList<IStorageItem>? items = null;
        var deferral = e.GetDeferral();
        try {
            items = await e.DataView.GetStorageItemsAsync();
        }
        catch (Exception ex) when (ex is COMException or IOException or UnauthorizedAccessException) {
            Logger.Error(ex, "Failed to retrieve dropped items.");
        }
        finally {
            deferral.Complete();
        }
        if (items == null) {
            await App.GetService<IDialogService>().ShowMessage("Source Folder", "Could not retrieve the dropped items.");
            return;
        }

        var invalidItems = false;
        foreach (var item in items) {
            if (item is StorageFolder folder && !string.IsNullOrWhiteSpace(folder.Path)) {
                if (ReferenceEquals(sender, Channels)) {
                    await ViewModel.AddChannelAndPathAsync(folder.Name, folder.Path);
                }
                else {
                    await ViewModel.AddPathAsync(folder.Path);
                }
            }
            else {
                invalidItems = true;
            }
        }
        if (invalidItems) {
            await App.GetService<IDialogService>().ShowMessage("Source Folder", "Only folders with a local or network path can be added.");
        }
    }

    // OnNavigatedToより先に呼ばれる。
    public void OnPageActivated() {
        Logger.Debug("Activated EntryPage.");
        _ = ViewModel.Prepare();
    }

    public void OnPageLeaving() {
        Logger.Debug("Leaving EntryPage.");
    }

    protected override void OnNavigatedTo(NavigationEventArgs e) {
        Logger.Debug("Navigated to EntryPage.");
        if (ViewModel.FirstTime && ViewModel.AutoStartServer.Value) {
            ViewModel.StartServerCommand.Execute();
        }
        ViewModel.FirstTime = true;
    }
}
