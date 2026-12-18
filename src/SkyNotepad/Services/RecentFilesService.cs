// Imported Librarys
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Storage.AccessCache;

namespace SkyNotepad.Services
{
    /// <summary>
    /// One entry of the recent files list
    /// </summary>
    public class RecentFile
    {
        // Token of the file in the MostRecentlyUsedList, gives access to the file after a restart
        public string Token { get; set; }

        public string Path { get; set; }

        [JsonIgnore]
        public string Name => System.IO.Path.GetFileName(Path);
    }

    /// <summary>
    /// Keeps the list of recently opened and saved files (File > Open recent).
    /// The order is kept in a JSON file, the access to each file in the MostRecentlyUsedList.
    /// </summary>
    public static class RecentFilesService
    {
        /// <summary>
        /// Most files shown in the menu
        /// </summary>
        public const int MaxCount = 10;

        private const string FileName = "recent-files.json";

        private static List<RecentFile> files;

        /// <summary>
        /// Raised after the list changed, so the menu can be built again
        /// </summary>
        public static event EventHandler Changed;

        /// <summary>
        /// Recent files, newest first
        /// </summary>
        public static IReadOnlyList<RecentFile> Files
        {
            get
            {
                files ??= Load();
                return files;
            }
        }

        private static string FilePath => System.IO.Path.Combine(ApplicationData.Current.LocalFolder.Path, FileName);

        /// <summary>
        /// Puts a file at the top of the list
        /// </summary>
        /// <param name="storageFile">Opened or saved file</param>
        public static void Add(StorageFile storageFile)
        {
            if (storageFile == null || string.IsNullOrEmpty(storageFile.Path))
            {
                return;
            }

            try
            {
                files ??= Load();
                RemoveEntries(entry => string.Equals(entry.Path, storageFile.Path, StringComparison.OrdinalIgnoreCase));

                string token = StorageApplicationPermissions.MostRecentlyUsedList.Add(storageFile, storageFile.Path);
                files.Insert(0, new RecentFile() { Token = token, Path = storageFile.Path });

                while (files.Count > MaxCount)
                {
                    RemoveEntries(entry => ReferenceEquals(entry, files[files.Count - 1]));
                }

                SaveAndNotify();
            }
            catch
            {
                // The recent files list is only a convenience, it must never stop an open or a save
            }
        }

        /// <summary>
        /// Gets the file of an entry. Returns null and removes the entry when the file is gone.
        /// </summary>
        /// <param name="recentFile">Entry of the list</param>
        public static async Task<StorageFile> GetFileAsync(RecentFile recentFile)
        {
            try
            {
                StorageFile storageFile = await StorageApplicationPermissions.MostRecentlyUsedList.GetFileAsync(recentFile.Token);

                // Windows follows a renamed file, so the entry with the old name is dropped;
                // opening the file adds it again with its new name
                if (!string.Equals(storageFile.Path, recentFile.Path, StringComparison.OrdinalIgnoreCase))
                {
                    Remove(recentFile);
                }
                return storageFile;
            }
            catch
            {
                Remove(recentFile);
                return null;
            }
        }

        /// <summary>
        /// Removes one entry
        /// </summary>
        /// <param name="recentFile">Entry of the list</param>
        public static void Remove(RecentFile recentFile)
        {
            files ??= Load();
            RemoveEntries(entry => entry.Token == recentFile.Token);
            SaveAndNotify();
        }

        /// <summary>
        /// Empties the list
        /// </summary>
        public static void Clear()
        {
            files ??= Load();
            RemoveEntries(entry => true);
            SaveAndNotify();
        }

        private static void RemoveEntries(Func<RecentFile, bool> match)
        {
            foreach (RecentFile entry in files.Where(match).ToList())
            {
                try
                {
                    StorageApplicationPermissions.MostRecentlyUsedList.Remove(entry.Token);
                }
                catch
                {
                    // Windows may have dropped the token already
                }
                files.Remove(entry);
            }
        }

        private static List<RecentFile> Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    List<RecentFile> loaded = JsonSerializer.Deserialize<List<RecentFile>>(File.ReadAllText(FilePath));
                    if (loaded != null)
                    {
                        // Entries whose token Windows no longer knows can not be opened
                        var list = StorageApplicationPermissions.MostRecentlyUsedList;
                        return loaded
                            .Where(entry => !string.IsNullOrEmpty(entry?.Token) && list.ContainsItem(entry.Token))
                            .Take(MaxCount)
                            .ToList();
                    }
                }
            }
            catch
            {
                // A broken file starts an empty list
            }
            return new List<RecentFile>();
        }

        private static void SaveAndNotify()
        {
            try
            {
                File.WriteAllText(FilePath, JsonSerializer.Serialize(files));
            }
            catch
            {
                // Not saved: the list still works until the app closes
            }
            Changed?.Invoke(null, EventArgs.Empty);
        }
    }
}
