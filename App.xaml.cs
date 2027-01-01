using System;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.ApplicationModel.Core;
using Windows.Storage;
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
            UnhandledException += OnUnhandled;
            TaskScheduler.UnobservedTaskException += OnUnobserved;
            Suspending += OnSuspending;
            CoreApplication.Resuming += OnResuming;
        }

        void OnSuspending(object sender, SuspendingEventArgs e)
        {
            var deferral = e.SuspendingOperation.GetDeferral();
            deferral.Complete();
        }

        void OnResuming(object sender, object e)
        {
            try
            {
                if (Window.Current?.Content is Frame frame && frame.Content is MainPage page)
                    page.OnReturnedFromEmulator();
            }
            catch (Exception ex)
            {
                Report(ex);
            }
        }

        protected override void OnLaunched(LaunchActivatedEventArgs e) => ShowMain();

        protected override void OnActivated(IActivatedEventArgs args)
        {
            ShowMain();
            if (args != null && args.Kind == ActivationKind.Protocol &&
                Window.Current.Content is Frame frame && frame.Content is MainPage page)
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
            try
            {
                if (Window.Current.Content is Frame frame && frame.Content is MainPage page)
                    page.HandleBackRequest();
            }
            catch (Exception ex)
            {
                Report(ex);
            }
        }

        void OnUnhandled(object sender, Windows.UI.Xaml.UnhandledExceptionEventArgs e)
        {
            e.Handled = true;
            Report(e.Exception);
        }

        void OnUnobserved(object sender, UnobservedTaskExceptionEventArgs e)
        {
            e.SetObserved();
            Report(e.Exception);
        }

        static void Report(Exception ex)
        {
            try
            {
                var path = System.IO.Path.Combine(ApplicationData.Current.LocalFolder.Path, "crash.log");
                System.IO.File.AppendAllText(path, DateTime.Now.ToString("u") + "\n" + ex + "\n\n");
            }
            catch { }

            try
            {
                if (Window.Current.Content is Frame frame && frame.Content is MainPage page)
                {
                    page.ShowCrash(ex == null ? "Unknown error" : ex.ToString());
                    return;
                }
            }
            catch { }

            try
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
            catch { }
        }
    }
}
