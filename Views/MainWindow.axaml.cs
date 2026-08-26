using Avalonia.Controls;
using Avalonia.Interactivity;
using StandUpNow.ViewModels;

namespace StandUpNow.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Icon = IconFactory.CreateAppIcon();
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        (DataContext as MainViewModel)?.Start();
    }
}
