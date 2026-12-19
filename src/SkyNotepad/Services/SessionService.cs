// Imported Librarys
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Windows.Storage;

// Project Folders
using SkyNotepad.Models;

namespace SkyNotepad.Services
{
    /// <summary>
    /// State of one open document, as it is written to the session file
    /// </summary>
    public class SessionDocument
    {
        // Token of the file in the FutureAccessList, empty for a document that was never saved
        public string FileToken { get; set; }
        public string FilePath { get; set; }
        public string FileName { get; set; }
        public string FileType { get; set; }

        // True when the text below has changes that are not in the file
        public bool IsDirty { get; set; }

        // Only kept for unsaved changes; a clean file is read from the disk again
        public string Text { get; set; }
    }

    /// <summary>
    /// Everything that is restored on the next launch
    /// </summary>
    public class SessionState
    {
        public int Version { get; set; } = 1;

        // A list, so the session can hold one document per tab later
        public List<SessionDocument> Documents { get; set; } = new List<SessionDocument>();

        public int ActiveIndex { get; set; }
    }

    /// <summary>
    /// Saves the open documents and their unsaved text, so they come back after the app is closed or crashes
    /// </summary>
    public static class SessionService
    {
        private const string SettingKey = "RestoreSession";
        private const string FileName = "session.json";

        private static string FilePath => Path.Combine(ApplicationData.Current.LocalFolder.Path, FileName);

        /// <summary>
        /// Settings > Editor > Restore previous session. On by default, as in Windows 11 Notepad.
        /// </summary>
        public static bool IsEnabled
        {
            get => !bool.TryParse(ApplicationSettings.GetSettings(SettingKey), out bool value) || value;
            set
            {
                ApplicationSettings.SaveSettings(SettingKey, value);
                if (!value)
                {
                    Clear();
                }
            }
        }

        /// <summary>
        /// Converts a document into its session entry
        /// </summary>
        /// <param name="document">Open document</param>
        public static SessionDocument FromDocument(DocumentModel document)
        {
            return new SessionDocument()
            {
                FileToken = document.IsSaved ? document.FileToken : null,
                FilePath = document.FilePath,
                FileName = document.FileName,
                FileType = document.FileType,
                IsDirty = document.IsDirty,
                Text = document.IsDirty ? document.Text : null
            };
        }

        /// <summary>
        /// Session entry for a tab that is not shown at the moment
        /// </summary>
        /// <param name="state">File of the tab</param>
        /// <param name="isDirty">True when the tab has unsaved changes</param>
        public static SessionDocument FromState(DocumentState state, bool isDirty)
        {
            return new SessionDocument()
            {
                FileToken = state.IsSaved ? state.FileToken : null,
                FilePath = state.FilePath,
                FileName = state.FileName,
                FileType = state.FileType,
                IsDirty = isDirty,
                Text = isDirty ? state.Text : null
            };
        }

        /// <summary>
        /// Writes the session file. Does nothing when the setting is off.
        /// </summary>
        /// <param name="documents">Open documents</param>
        /// <param name="activeIndex">Index of the shown document</param>
        public static void Save(IEnumerable<DocumentModel> documents, int activeIndex = 0)
        {
            List<SessionDocument> entries = new List<SessionDocument>();
            foreach (DocumentModel document in documents)
            {
                entries.Add(FromDocument(document));
            }
            Save(entries, activeIndex);
        }

        /// <summary>
        /// Writes the session file with one entry per tab. Does nothing when the setting is off.
        /// </summary>
        /// <param name="documents">One entry per tab, in tab order</param>
        /// <param name="activeIndex">Index of the selected tab</param>
        public static void Save(List<SessionDocument> documents, int activeIndex = 0)
        {
            if (!IsEnabled)
            {
                return;
            }

            SessionState state = new SessionState() { ActiveIndex = activeIndex, Documents = documents };

            try
            {
                // Writes a temporary file first, so a crash during the write keeps the old session
                string tempPath = FilePath + ".tmp";
                File.WriteAllText(tempPath, JsonSerializer.Serialize(state));
                File.Move(tempPath, FilePath, true);
            }
            catch
            {
                // The session is a convenience, a failed write must not stop closing the app
            }
        }

        /// <summary>
        /// Reads the session file. Returns null when there is nothing to restore or the setting is off.
        /// </summary>
        public static SessionState Load()
        {
            if (!IsEnabled)
            {
                return null;
            }

            try
            {
                if (File.Exists(FilePath))
                {
                    return JsonSerializer.Deserialize<SessionState>(File.ReadAllText(FilePath));
                }
            }
            catch
            {
                // A broken session file starts an empty document
            }
            return null;
        }

        /// <summary>
        /// Deletes the session file
        /// </summary>
        public static void Clear()
        {
            try
            {
                File.Delete(FilePath);
            }
            catch
            {
                // Nothing to delete
            }
        }
    }
}
