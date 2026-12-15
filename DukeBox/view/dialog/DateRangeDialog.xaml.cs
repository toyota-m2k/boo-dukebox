using DukeBox.DI.contract;
using DukeBox.view.viewmodel;
using Microsoft.UI.Xaml.Controls;
using Reactive.Bindings;
using System;
using System.Threading.Tasks;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace DukeBox.view.dialog;

public sealed partial class DateRangeDialog : ContentDialog {
    ReactiveProperty<bool> StartDateEnabled { get; }
    ReactiveProperty<DateTimeOffset?> StartDate { get; }
    ReactiveProperty<bool> EndDateEnabled { get; }
    ReactiveProperty<DateTimeOffset?> EndDate { get; }

    private DateRangeDialog(ServerPageViewModel viewModel) {
        StartDateEnabled = new(viewModel.StartDateEnabled.Value);
        StartDate = new(viewModel.StartDate.Value);
        EndDateEnabled = new(viewModel.EndDateEnabled.Value);
        EndDate = new(viewModel.EndDate.Value);
        InitializeComponent();
    }

    private void ApplyTo(ServerPageViewModel viewModel) {
        if (StartDate.Value is DateTimeOffset start) {
            viewModel.StartDate.Value = start;
        }
        if (EndDate.Value is DateTimeOffset end) {
            viewModel.EndDate.Value = end;
        }
        viewModel.StartDateEnabled.Value = StartDateEnabled.Value && StartDate.Value != null;
        viewModel.EndDateEnabled.Value = EndDateEnabled.Value && EndDate.Value != null;
    }

    public static async Task<bool> Show(IDialogService dialogService, ServerPageViewModel viewModel) {
        var dialog = new DateRangeDialog(viewModel);
        var result = await dialogService
            .Builder(dialog)
            .ShowOkCancel();
        if (result) {
            dialog.ApplyTo(viewModel);
        }
        return result;
    }
}
