using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using SkyNotepad.Helpers;
using SkyNotepad.Services;
using SkyNotepad.Views;
using Microsoft.Windows.AppLifecycle;
using Windows.ApplicationModel.Activation;
using Windows.Storage;

namespace SkyNotepad
{
    /// <summary>
    /// Provides application-specific behavior to supplement the default Application class.
    /// </summary>
    public partial class App : Application
    {
        /// <summary>
        /// The one and only window of the application.
        /// WinUI 3 has no Window.Current, so everything that used to call it goes through this property.
        /// </summary>
        public static Window MainWindow { get; private set; }

        /// <summary>
        /// Files this launch was asked to open (File Explorer, "Open with", a path on the command line)
        /// that the main page has not opened yet
        /// </summary>
        private static readonly List<StorageFile> pendingFiles = new List<StorageFile>();

        /// <summary>
        /// Raised on the UI thread when files are waiting in <see cref="TakePendingFiles"/>
        /// </summary>
        public static event EventHandler FilesActivated;

        /// <summary>
        /// Initializes the singleton application object.  This is the first line of authored code
        /// executed, and as such is the logical equivalent of main() or WinMain().
        /// </summary>
        public App()
        {
            this.InitializeComponent();
        }

        /// <summary>
        /// Invoked when the application is launched normally by the end user.  Other entry points
        /// will be used such as when the application is launched to open a specific file.
        /// </summary>
        /// <param name="args">Details about the launch request and process.</param>
        protected override async void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            // Read before the page is made, so it finds the files when it restores the session
            await AddPendingFilesAsync(AppInstance.GetCurrent().GetActivatedEventArgs());

            MainWindow = new Window()
            {
                Title = "SkyNotepad"
            };

            // The pages draw their own title bar (menu bar + drag region)
            MainWindow.ExtendsContentIntoTitleBar = true;

            // Create a Frame to act as the navigation context and navigate to the first page
            Frame rootFrame = new Frame();
            rootFrame.NavigationFailed += OnNavigationFailed;
            MainWindow.Content = rootFrame;

            // Apply the saved theme (Light, Dark or the Windows setting)
            ThemeService.ApplyTheme();

            rootFrame.Navigate(typeof(MainPage));

            MainWindow.Activate();
        }

        /// <summary>
        /// Gives the files that are waiting to be opened, and forgets them
        /// </summary>
        public static List<StorageFile> TakePendingFiles()
        {
            List<StorageFile> files = new List<StorageFile>(pendingFiles);
            pendingFiles.Clear();
            return files;
        }

        /// <summary>
        /// Another launch (a file opened from File Explorer while the app is open) was sent here.
        /// Runs on a background thread.
        /// </summary>
        public static void OnRedirectedActivation(object sender, AppActivationArguments args)
        {
            MainWindow?.DispatcherQueue.TryEnqueue(async () =>
            {
                await AddPendingFilesAsync(args);
                MainWindow.Activate();
                WindowHelper.BringToFront();
                FilesActivated?.Invoke(null, EventArgs.Empty);
            });
        }

        /// <summary>
        /// Adds the files of an activation to the files waiting to be opened
        /// </summary>
        private static async Task AddPendingFilesAsync(AppActivationArguments activation)
        {
            if (activation?.Kind == ExtendedActivationKind.File && activation.Data is IFileActivatedEventArgs fileArgs)
            {
                pendingFiles.AddRange(fileArgs.Files.OfType<StorageFile>());
            }
            else if (activation?.Kind == ExtendedActivationKind.Launch && activation.Data is ILaunchActivatedEventArgs launchArgs)
            {
                // SkyNotepad.exe "C:\notes\todo.md"
                foreach (string path in SplitCommandLine(launchArgs.Arguments))
                {
                    try
                    {
                        pendingFiles.Add(await StorageFile.GetFileFromPathAsync(Path.GetFullPath(path)));
                    }
                    catch
                    {
                        // Not a file, or one that can not be opened
                    }
                }
            }
        }

        /// <summary>
        /// Splits command line arguments, keeping quoted paths with spaces together
        /// </summary>
        private static IEnumerable<string> SplitCommandLine(string arguments)
        {
            if (string.IsNullOrWhiteSpace(arguments))
            {
                yield break;
            }

            System.Text.StringBuilder current = new System.Text.StringBuilder();
            bool inQuotes = false;
            foreach (char c in arguments)
            {
                if (c == '"')
                {
                    inQuotes = !inQuotes;
                }
                else if (char.IsWhiteSpace(c) && !inQuotes)
                {
                    if (current.Length > 0)
                    {
                        yield return current.ToString();
                        current.Clear();
                    }
                }
                else
                {
                    current.Append(c);
                }
            }
            if (current.Length > 0)
            {
                yield return current.ToString();
            }
        }

        /// <summary>
        /// Invoked when Navigation to a certain page fails
        /// </summary>
        /// <param name="sender">The Frame which failed navigation</param>
        /// <param name="e">Details about the navigation failure</param>
        void OnNavigationFailed(object sender, NavigationFailedEventArgs e)
        {
            throw new Exception("Failed to load Page " + e.SourcePageType.FullName);
        }
    }
}
