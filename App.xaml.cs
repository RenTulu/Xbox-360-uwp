using System;
using Windows.ApplicationModel.Activation;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Lumen
{
    sealed partial class App : Application
    {
        public App()
        {
            InitializeComponent();
            RequiresPointerMode = ApplicationRequiresPointerMode.WhenRequested;
            UnhandledException += (s, e) =>
            {
                e.Handled = true;
                ShowError(e.Exception);
            };
        }

        protected override void OnLaunched(LaunchActivatedEventArgs e) => ShowMain();

        protected override void OnActivated(IActivatedEventArgs args)
        {
            ShowMain();
            if (Window.Current.Content is Frame frame && frame.Content is MainPage page)
                page.OnReturnedFromEmulator();
        }

        void ShowMain()
        {
            if (!(Window.Current.Content is Frame frame))
            {
                frame = new Frame();
                Window.Current.Content = frame;
            }
            if (frame.Content == null) frame.Navigate(typeof(MainPage));
            ApplicationView.GetForCurrentView().Title = "Neo360";
            SystemNavigationManager.GetForCurrentView().BackRequested -= OnBackRequested;
            SystemNavigationManager.GetForCurrentView().BackRequested += OnBackRequested;
            Window.Current.Activate();
        }

        void OnBackRequested(object sender, BackRequestedEventArgs e)
        {
            e.Handled = true;
            if (Window.Current.Content is Frame frame && frame.Content is MainPage page)
                page.HandleBackRequest();
        }

        static void ShowError(Exception ex)
        {
            Window.Current.Content = new ScrollViewer
            {
                Background = new SolidColorBrush(Windows.UI.Colors.Black),
                Content = new TextBlock
                {
                    Text = "Neo360 error\n\n" + ex,
                    Foreground = new SolidColorBrush(Windows.UI.Colors.White),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(40),
                    FontSize = 18
                }
            };
            Window.Current.Activate();
        }
    }
}
