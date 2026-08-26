using Avalonia.Controls;
using StandUpNow.ViewModels;

namespace StandUpNow.Views;

public partial class WizardWindow : Window
{
    public WizardWindow(WizardViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        Icon = IconFactory.CreateAppIcon();
        vm.FinishRequested += Close;
    }
}
