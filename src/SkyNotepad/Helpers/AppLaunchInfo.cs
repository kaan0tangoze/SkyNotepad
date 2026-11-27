// Librarys
using Windows.ApplicationModel;
using Windows.Storage;

namespace SkyNotepad.Helpers
{
    /// <summary>
    /// Tiny replacement for Microsoft.Toolkit.Uwp.Helpers.SystemInformation (IsFirstRun / IsAppUpdated),
    /// so the project doesn't need the UWP toolkit anymore.
    /// </summary>
    public static class AppLaunchInfo
    {
        private const string LastLaunchedVersionKey = "LastLaunchedVersion";

        /// <summary>
        /// True if the application is launched for the very first time
        /// </summary>
        public static bool IsFirstRun { get; }

        /// <summary>
        /// True if the application version changed since the last launch
        /// </summary>
        public static bool IsAppUpdated { get; }

        static AppLaunchInfo()
        {
            PackageVersion v = Package.Current.Id.Version;
            string current = $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}";

            var values = ApplicationData.Current.LocalSettings.Values;
            string last = values[LastLaunchedVersionKey] as string;

            IsFirstRun = last == null;
            IsAppUpdated = last != null && last != current;

            values[LastLaunchedVersionKey] = current;
        }
    }
}
