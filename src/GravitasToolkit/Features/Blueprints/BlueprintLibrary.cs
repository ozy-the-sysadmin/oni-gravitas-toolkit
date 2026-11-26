using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>Why a library operation was refused or failed. <see cref="LibraryResult.Message"/> words it for the player.</summary>
    public enum LibraryError
    {
        None,
        EmptyName,
        TooLong,
        IllegalCharacter,
        EndsWithDotOrSpace,
        ReservedName,
        NameClash,
        NotFound,
        IntoItself,
        TooDeep,
        PathTooLong,
        IoError,
        InvalidFile,
        TooLarge,
        NewerVersion,
        NotText,
        TextDamaged,
        UndoExpired,
        NotInLibrary,
    }

    public struct LibraryResult
    {
        public LibraryError Error;

        /// <summary>Technical detail for the log.</summary>
        public string Detail;

        public bool Ok => Error == LibraryError.None;

        public static readonly LibraryResult Success = default(LibraryResult);

        public static LibraryResult Fail(LibraryError error, string detail = null)
        {
            return new LibraryResult { Error = error, Detail = detail ?? string.Empty };
        }

        /// <summary>One sentence for a toast or a tooltip; empty on success.</summary>
        public string Message => MessageFor(Error);

        public static string MessageFor(LibraryError error)
        {
            switch (error)
            {
                case LibraryError.None:
                    return string.Empty;
                case LibraryError.EmptyName:
                    return BlueprintsText.ErrorEmptyName;
                case LibraryError.TooLong:
                    return BlueprintsText.ErrorTooLong;
                case LibraryError.IllegalCharacter:
                    return BlueprintsText.ErrorIllegalCharacter;
                case LibraryError.EndsWithDotOrSpace:
                    return BlueprintsText.ErrorEndsWithDotOrSpace;
                case LibraryError.ReservedName:
                    return BlueprintsText.ErrorReservedName;
                case LibraryError.NameClash:
                    return BlueprintsText.ErrorNameClash;
                case LibraryError.NotFound:
                    return BlueprintsText.ErrorNotFound;
                case LibraryError.IntoItself:
                    return BlueprintsText.ErrorIntoItself;
                case LibraryError.TooDeep:
                    return BlueprintsText.ErrorTooDeep;
                case LibraryError.PathTooLong:
                    return BlueprintsText.ErrorPathTooLong;
                case LibraryError.InvalidFile:
                    return BlueprintsText.ErrorInvalidFile;
                case LibraryError.TooLarge:
                    return BlueprintsText.ErrorTooLarge;
                case LibraryError.NewerVersion:
                    return BlueprintsText.ErrorNewerVersion;
                case LibraryError.NotText:
                    return BlueprintsText.ErrorNotText;
                case LibraryError.TextDamaged:
                    return BlueprintsText.ErrorTextDamaged;
                case LibraryError.UndoExpired:
                    return BlueprintsText.ErrorUndoExpired;
                case LibraryError.NotInLibrary:
                    return BlueprintsText.ErrorNotInLibrary;
                default:
                    return BlueprintsText.ErrorIo;
            }
        }

        internal static LibraryError FromLoad(LoadError error)
        {
            switch (error)
            {
                case LoadError.None:
                    return LibraryError.None;
                case LoadError.TooLarge:
                    return LibraryError.TooLarge;
                case LoadError.NewerVersion:
                    return LibraryError.NewerVersion;
                case LoadError.IoError:
                    return LibraryError.IoError;
                case LoadError.NotBlueprintText:
                    return LibraryError.NotText;
                case LoadError.TextDamaged:
                    return LibraryError.TextDamaged;
                default:
                    return LibraryError.InvalidFile;
            }
        }
    }

    public enum LibrarySort
    {
        /// <summary>A to Z.</summary>
        Name,
        /// <summary>Newest first.</summary>
        Date,
        /// <summary>Largest first (blueprint area; folders by how many blueprints they hold).</summary>
        Size,
    }

    /// <summary>A folder or a blueprint file in the library tree. Node objects are kept across refreshes while their
    /// path exists, so the UI can hold them (expanded folders, selection).</summary>
    public abstract class LibraryNode
    {
        public string Name { get; internal set; }

        public LibraryFolder Parent { get; internal set; }

        public System.DateTime ModifiedUtc { get; internal set; }

        /// <summary>Path below the library root with '/' separators ("Plumbing/Locks/Lock.blueprint.json"); "" for the root.</summary>
        public string RelativePath { get; internal set; }

        /// <summary>0 for the root, 1 for its children...</summary>
        public int Depth { get; internal set; }

        public abstract bool IsFolder { get; }

        /// <summary>Absolute path on disk; for tooltips. Computed from the root and the node names only.</summary>
        public string FullPath => BlueprintLibrary.FullPathOf(this);
    }

    public sealed class LibraryFolder : LibraryNode
    {
        internal readonly List<LibraryNode> children = new List<LibraryNode>();

        public override bool IsFolder => true;

        /// <summary>Children in disk order; use <see cref="BlueprintLibrary.Children"/> for the sorted view.</summary>
        public IReadOnlyList<LibraryNode> Children => children;

        public int FolderCount { get; internal set; }

        public int BlueprintCount { get; internal set; }

        /// <summary>Blueprints in this folder and all folders below it.</summary>
        public int TotalBlueprints { get; internal set; }
    }

    public sealed class LibraryEntry : LibraryNode
    {
        public override bool IsFolder => false;

        public long Length { get; internal set; }

        internal BlueprintHeader header;
        internal System.DateTime headerStamp;
        internal long headerLength = -1;
        internal LoadResult loaded;
        internal System.DateTime loadedStamp;
        internal long loadedLength = -1;
    }

    /// <summary>Lets the UI undo a delete until the library session closes.</summary>
    public sealed class TrashTicket
    {
        internal string TrashPath;
        internal string OriginalRelativeParent;
        internal bool IsFolder;

        public string Name { get; internal set; }

        public bool Expired { get; internal set; }
    }

    /// <summary>
    /// The blueprint library: real folders and <c>&lt;name&gt;.blueprint.json</c> files under
    /// Documents\Klei\OxygenNotIncluded\BlueprintLibrary (Util.RootFolder(), which follows a redirected Documents
    /// folder). Main thread only; every operation is short file IO run on a player action, never per frame, and
    /// returns a result instead of throwing. Deletes go to a hidden session trash inside the library so they can be
    /// undone until <see cref="CloseSession"/> (library closed, feature turned off, game exit); a trash left by a
    /// crash is purged at the next <see cref="Refresh"/>.
    /// </summary>
    public static class BlueprintLibrary
    {
        public const string FolderName = "BlueprintLibrary";
        public const int MaxNameLength = 64;
        public const int MaxDepth = 8;

        /// <summary>Windows MAX_PATH; paths are kept under it so the files stay usable everywhere.</summary>
        public const int MaxPathLength = 259;

        private const string TrashFolder = ".bp-trash";
        private const int MaxNodes = 10000;

        private static readonly string sessionId = Guid.NewGuid().ToString("N").Substring(0, 12);
        private static string rootPath;
        private static LibraryFolder root;
        private static int trashCounter;
        private static bool staleTrashPurged;
        private static readonly List<TrashTicket> tickets = new List<TrashTicket>();
        private static readonly HashSet<string> warnedFiles = new HashSet<string>();

        private static System.Action changedHandlers;

        /// <summary>Raised on the main thread after the tree changed (any operation below, or a refresh).
        /// Explicit accessors: publicizing makes a field-like event's backing field public, and the compiler then sees
        /// two members of that name (the test harness publicizes GravitasToolkit).</summary>
        public static event System.Action Changed
        {
            add => changedHandlers += value;
            remove => changedHandlers -= value;
        }

        /// <summary>The library folder (not created until first needed).</summary>
        public static string RootPath
        {
            get
            {
                if (rootPath == null)
                {
                    rootPath = Path.GetFullPath(Path.Combine(Util.RootFolder(), FolderName));
                }
                return rootPath;
            }
        }

        /// <summary>The tree as of the last <see cref="Refresh"/>; refreshed on first access.</summary>
        public static LibraryFolder Root
        {
            get
            {
                if (root == null)
                {
                    Refresh();
                }
                return root;
            }
        }

        /// <summary>Points the library at another folder (tests use a temporary one); null goes back to the real
        /// library. Ends the session first, so nothing in the old trash survives.</summary>
        internal static void UseRootForTests(string path)
        {
            CloseSession();
            rootPath = path != null ? Path.GetFullPath(path) : null;
            root = null;
            staleTrashPurged = false;
        }

        // ---- Tree ------------------------------------------------------------------------------------

        /// <summary>Rescans the folders (creating the root if missing). Files dropped in by hand appear; nodes whose
        /// path still exists keep their identity. Cost: one directory listing per folder; headers stay lazy.</summary>
        public static void Refresh()
        {
            Dictionary<string, LibraryNode> old = new Dictionary<string, LibraryNode>(StringComparer.OrdinalIgnoreCase);
            if (root != null)
            {
                Collect(root, old);
            }
            LibraryFolder newRoot = old.TryGetValue(string.Empty, out LibraryNode r) ? (LibraryFolder)r : new LibraryFolder();
            newRoot.Name = string.Empty;
            newRoot.Parent = null;
            newRoot.RelativePath = string.Empty;
            newRoot.Depth = 0;
            try
            {
                Directory.CreateDirectory(RootPath);
                PurgeStaleTrash();
                int budget = MaxNodes;
                Scan(newRoot, RootPath, old, ref budget);
            }
            catch (Exception e)
            {
                Log.Warn("Blueprints: could not read the library at " + RootPath + ": " + e.Message);
                newRoot.children.Clear();
            }
            root = newRoot;
            RaiseChanged();
        }

        private static void Collect(LibraryFolder folder, Dictionary<string, LibraryNode> into)
        {
            into[folder.RelativePath] = folder;
            foreach (LibraryNode child in folder.children)
            {
                if (child is LibraryFolder sub)
                {
                    Collect(sub, into);
                }
                else
                {
                    into[child.RelativePath] = child;
                }
            }
        }

        private static void Scan(LibraryFolder folder, string path, Dictionary<string, LibraryNode> old, ref int budget)
        {
            folder.children.Clear();
            folder.FolderCount = 0;
            folder.BlueprintCount = 0;
            folder.TotalBlueprints = 0;
            DirectoryInfo dir = new DirectoryInfo(path);
            folder.ModifiedUtc = dir.LastWriteTimeUtc;
            if (folder.Depth < MaxDepth)
            {
                foreach (DirectoryInfo sub in dir.GetDirectories())
                {
                    if (budget <= 0)
                    {
                        break;
                    }
                    if ((folder.Depth == 0 && sub.Name == TrashFolder) || (sub.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0
                        || sub.Name.Length > MaxNameLength)
                    {
                        continue;
                    }
                    budget--;
                    string rel = Join(folder.RelativePath, sub.Name);
                    LibraryFolder child = old.TryGetValue(rel, out LibraryNode n) && n is LibraryFolder f ? f : new LibraryFolder();
                    child.Name = sub.Name;
                    child.Parent = folder;
                    child.RelativePath = rel;
                    child.Depth = folder.Depth + 1;
                    folder.children.Add(child);
                    folder.FolderCount++;
                    try
                    {
                        Scan(child, sub.FullName, old, ref budget);
                    }
                    catch (Exception e)
                    {
                        // One unreadable folder (permissions, a file system error) shows empty; the rest still lists.
                        Log.Warn("Blueprints: could not read the folder " + sub.FullName + ": " + e.Message);
                        child.children.Clear();
                    }
                    folder.TotalBlueprints += child.TotalBlueprints;
                }
            }
            foreach (FileInfo file in dir.GetFiles("*" + BlueprintFormat.FileSuffix))
            {
                if (budget <= 0)
                {
                    break;
                }
                if (!file.Name.EndsWith(BlueprintFormat.FileSuffix, StringComparison.OrdinalIgnoreCase)
                    || (file.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0)
                {
                    continue;
                }
                string name = file.Name.Substring(0, file.Name.Length - BlueprintFormat.FileSuffix.Length);
                if (name.Length == 0)
                {
                    continue;
                }
                budget--;
                string rel = Join(folder.RelativePath, file.Name);
                LibraryEntry entry = old.TryGetValue(rel, out LibraryNode n) && n is LibraryEntry e ? e : new LibraryEntry();
                entry.Name = name;
                entry.Parent = folder;
                entry.RelativePath = rel;
                entry.Depth = folder.Depth + 1;
                entry.ModifiedUtc = file.LastWriteTimeUtc;
                entry.Length = file.Length;
                folder.children.Add(entry);
                folder.BlueprintCount++;
            }
            folder.TotalBlueprints += folder.BlueprintCount;
        }

        /// <summary>A folder's children sorted for display: folders first, then blueprints.</summary>
        public static List<LibraryNode> Children(LibraryFolder folder, LibrarySort sort)
        {
            List<LibraryNode> list = new List<LibraryNode>(folder.children);
            list.Sort((a, b) =>
            {
                if (a.IsFolder != b.IsFolder)
                {
                    return a.IsFolder ? -1 : 1;
                }
                int c = 0;
                if (sort == LibrarySort.Date)
                {
                    c = b.ModifiedUtc.CompareTo(a.ModifiedUtc);
                }
                else if (sort == LibrarySort.Size)
                {
                    c = SizeKey(b).CompareTo(SizeKey(a));
                }
                return c != 0 ? c : StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name);
            });
            return list;
        }

        private static long SizeKey(LibraryNode node)
        {
            if (node is LibraryFolder folder)
            {
                return folder.TotalBlueprints;
            }
            BlueprintHeader header = GetHeader((LibraryEntry)node);
            return header.Error == LoadError.None ? (long)header.Width * header.Height : -1;
        }

        /// <summary>Blueprints in every folder whose name contains <paramref name="query"/> (case-insensitive), by name.</summary>
        public static List<LibraryEntry> Search(string query)
        {
            List<LibraryEntry> hits = new List<LibraryEntry>();
            if (!string.IsNullOrWhiteSpace(query))
            {
                SearchIn(Root, query.Trim(), hits);
                hits.Sort((a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name));
            }
            return hits;
        }

        private static void SearchIn(LibraryFolder folder, string query, List<LibraryEntry> hits)
        {
            foreach (LibraryNode child in folder.children)
            {
                if (child is LibraryFolder sub)
                {
                    SearchIn(sub, query, hits);
                }
                else if (child.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0)
                {
                    hits.Add((LibraryEntry)child);
                }
            }
        }

        /// <summary>The node at a relative path (as stored by the UI), or null.</summary>
        public static LibraryNode Find(string relativePath)
        {
            if (relativePath == null)
            {
                return null;
            }
            LibraryFolder folder = Root;
            if (relativePath.Length == 0)
            {
                return folder;
            }
            string[] parts = relativePath.Split('/');
            for (int i = 0; i < parts.Length; i++)
            {
                LibraryNode found = null;
                foreach (LibraryNode child in folder.children)
                {
                    string key = child.IsFolder ? child.Name : child.Name + BlueprintFormat.FileSuffix;
                    if (string.Equals(key, parts[i], StringComparison.OrdinalIgnoreCase))
                    {
                        found = child;
                        break;
                    }
                }
                if (found == null)
                {
                    return null;
                }
                if (i == parts.Length - 1)
                {
                    return found;
                }
                folder = found as LibraryFolder;
                if (folder == null)
                {
                    return null;
                }
            }
            return null;
        }

        // ---- Reading ---------------------------------------------------------------------------------

        /// <summary>Size, part count and saved time without loading the parts; cached until the file changes.</summary>
        public static BlueprintHeader GetHeader(LibraryEntry entry)
        {
            if (entry.header != null && entry.headerStamp == entry.ModifiedUtc && entry.headerLength == entry.Length)
            {
                return entry.header;
            }
            entry.header = BlueprintFormat.ReadHeader(FullPathOf(entry));
            entry.headerStamp = entry.ModifiedUtc;
            entry.headerLength = entry.Length;
            if (entry.header.Error != LoadError.None)
            {
                WarnBadFile(entry, entry.header.Error.ToString());
            }
            return entry.header;
        }

        /// <summary>The whole blueprint, cached until the file changes. The name is the file name.
        /// The returned blueprint is shared: clone it before changing it (or save it back with <see cref="Overwrite"/>).</summary>
        public static LoadResult Load(LibraryEntry entry)
        {
            if (entry.loaded != null && entry.loadedStamp == entry.ModifiedUtc && entry.loadedLength == entry.Length)
            {
                return entry.loaded;
            }
            string path = FullPathOf(entry);
            LoadResult result = IsInsideRoot(path) ? BlueprintFormat.ReadFile(path) : LoadResult.Fail(LoadError.IoError, "outside the library");
            if (result.Ok)
            {
                result.Blueprint.Name = entry.Name;
                if (result.DroppedParts > 0 || result.DroppedOther > 0)
                {
                    WarnBadFile(entry, result.DroppedParts + " parts and " + result.DroppedOther + " other entries were malformed and left out");
                }
            }
            else
            {
                WarnBadFile(entry, result.Error + " " + result.Detail);
            }
            entry.loaded = result;
            entry.loadedStamp = entry.ModifiedUtc;
            entry.loadedLength = entry.Length;
            return result;
        }

        private static void WarnBadFile(LibraryEntry entry, string why)
        {
            if (warnedFiles.Add(entry.RelativePath + "|" + entry.ModifiedUtc.Ticks))
            {
                Log.Warn("Blueprints: " + entry.RelativePath + ": " + why);
            }
        }

        // ---- Names -----------------------------------------------------------------------------------

        /// <summary>Checks a folder or blueprint name. Refused: empty, over 64 characters, \ / : * ? " &lt; &gt; | or
        /// control characters, a trailing dot or space, a Windows device name (CON, PRN, AUX, NUL, COM1-9, LPT1-9).</summary>
        public static LibraryError ValidateName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return LibraryError.EmptyName;
            }
            if (name.Length > MaxNameLength)
            {
                return LibraryError.TooLong;
            }
            foreach (char c in name)
            {
                if (char.IsControl(c) || c == '\\' || c == '/' || c == ':' || c == '*' || c == '?' || c == '"' || c == '<' || c == '>' || c == '|')
                {
                    return LibraryError.IllegalCharacter;
                }
            }
            char last = name[name.Length - 1];
            if (last == '.' || last == ' ')
            {
                return LibraryError.EndsWithDotOrSpace;
            }
            string stem = name;
            int dot = stem.IndexOf('.');
            if (dot >= 0)
            {
                stem = stem.Substring(0, dot);
            }
            stem = stem.TrimEnd(' ').ToUpperInvariant();
            if (stem == "CON" || stem == "PRN" || stem == "AUX" || stem == "NUL"
                || (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal))
                    && stem[3] >= '1' && stem[3] <= '9')
                || string.Equals(name, TrashFolder, StringComparison.OrdinalIgnoreCase))
            {
                return LibraryError.ReservedName;
            }
            return LibraryError.None;
        }

        /// <summary>Turns any text (a pasted blueprint's name, a dropped file's name) into a valid name.</summary>
        public static string MakeSafeName(string text, string fallback)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in text ?? string.Empty)
            {
                bool bad = char.IsControl(c) || c == '\\' || c == '/' || c == ':' || c == '*' || c == '?' || c == '"' || c == '<' || c == '>' || c == '|';
                sb.Append(bad ? '_' : c);
                if (sb.Length >= MaxNameLength)
                {
                    break;
                }
            }
            string name = sb.ToString().Trim().TrimEnd('.', ' ');
            if (name.Length == 0)
            {
                name = fallback;
            }
            if (ValidateName(name) == LibraryError.ReservedName)
            {
                name = BlueprintGame.Clip(name, MaxNameLength - 1) + "_";
            }
            return ValidateName(name) == LibraryError.None ? name : fallback;
        }

        /// <summary>The name as is when free in <paramref name="folder"/>, else "name (2)", "name (3)"...</summary>
        public static string UniqueName(LibraryFolder folder, string name, bool isFolder, LibraryNode except = null)
        {
            if (!Clashes(folder, name, isFolder, except))
            {
                return name;
            }
            for (int n = 2; n < 10000; n++)
            {
                string suffix = " (" + n + ")";
                string candidate = BlueprintGame.Clip(name, MaxNameLength - suffix.Length).TrimEnd('.', ' ') + suffix;
                if (!Clashes(folder, candidate, isFolder, except))
                {
                    return candidate;
                }
            }
            return name + " " + Guid.NewGuid().ToString("N").Substring(0, 6);
        }

        private static bool Clashes(LibraryFolder folder, string name, bool isFolder, LibraryNode except)
        {
            foreach (LibraryNode child in folder.children)
            {
                if (child != except && child.IsFolder == isFolder && string.Equals(child.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            // Something on disk the tree does not show (hidden, or created since the last refresh).
            string path = Path.Combine(FullPathOf(folder), isFolder ? name : name + BlueprintFormat.FileSuffix);
            if (except != null && string.Equals(path, FullPathOf(except), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            return isFolder ? Directory.Exists(path) : File.Exists(path);
        }

        private static LibraryResult CheckNew(LibraryFolder folder, string name, bool isFolder, LibraryNode except)
        {
            LibraryError error = ValidateName(name);
            if (error != LibraryError.None)
            {
                return LibraryResult.Fail(error);
            }
            if (Clashes(folder, name, isFolder, except))
            {
                return LibraryResult.Fail(LibraryError.NameClash);
            }
            string path = Path.Combine(FullPathOf(folder), isFolder ? name : name + BlueprintFormat.FileSuffix);
            if (path.Length > MaxPathLength)
            {
                return LibraryResult.Fail(LibraryError.PathTooLong);
            }
            return LibraryResult.Success;
        }

        // ---- Operations ------------------------------------------------------------------------------

        public static LibraryResult CreateFolder(LibraryFolder parent, string name, out LibraryFolder created)
        {
            created = null;
            if (!Alive(parent))
            {
                return LibraryResult.Fail(LibraryError.NotFound);
            }
            if (parent.Depth + 1 > MaxDepth)
            {
                return LibraryResult.Fail(LibraryError.TooDeep);
            }
            LibraryResult check = CheckNew(parent, name, true, null);
            if (!check.Ok)
            {
                return check;
            }
            string path = Path.Combine(FullPathOf(parent), name);
            LibraryResult io = Io(() => Directory.CreateDirectory(path), "create folder " + path);
            if (!io.Ok)
            {
                return io;
            }
            Refresh();
            created = Find(Join(parent.RelativePath, name)) as LibraryFolder;
            return LibraryResult.Success;
        }

        /// <summary>Renames a folder or a blueprint (the file; its stored name follows).</summary>
        public static LibraryResult Rename(LibraryNode node, string newName)
        {
            if (!Alive(node) || node.Parent == null)
            {
                return LibraryResult.Fail(LibraryError.NotFound);
            }
            if (newName == node.Name)
            {
                return LibraryResult.Success;
            }
            LibraryResult check = CheckNew(node.Parent, newName, node.IsFolder, node);
            if (!check.Ok)
            {
                return check;
            }
            string from = FullPathOf(node);
            string to = Path.Combine(FullPathOf(node.Parent), node.IsFolder ? newName : newName + BlueprintFormat.FileSuffix);
            LibraryResult io = Io(() => MovePath(from, to, node.IsFolder), "rename " + from);
            if (!io.Ok)
            {
                return io;
            }
            if (!node.IsFolder)
            {
                SyncStoredName(to, newName);
            }
            Repath(node, node.Parent, newName);
            Refresh();
            return LibraryResult.Success;
        }

        /// <summary>Moves a node into <paramref name="destination"/>. A name clash there is solved with " (2)";
        /// <paramref name="finalName"/> tells the UI which name it got.</summary>
        public static LibraryResult Move(LibraryNode node, LibraryFolder destination, out string finalName)
        {
            finalName = node?.Name;
            if (!Alive(node) || !Alive(destination) || node.Parent == null)
            {
                return LibraryResult.Fail(LibraryError.NotFound);
            }
            if (node.Parent == destination)
            {
                return LibraryResult.Success;
            }
            if (node is LibraryFolder folder)
            {
                for (LibraryFolder f = destination; f != null; f = f.Parent)
                {
                    if (f == folder)
                    {
                        return LibraryResult.Fail(LibraryError.IntoItself);
                    }
                }
                if (destination.Depth + 1 + Height(folder) > MaxDepth)
                {
                    return LibraryResult.Fail(LibraryError.TooDeep);
                }
            }
            finalName = UniqueName(destination, node.Name, node.IsFolder);
            string to = Path.Combine(FullPathOf(destination), node.IsFolder ? finalName : finalName + BlueprintFormat.FileSuffix);
            if (to.Length > MaxPathLength)
            {
                return LibraryResult.Fail(LibraryError.PathTooLong);
            }
            string from = FullPathOf(node);
            LibraryResult io = Io(() => MovePath(from, to, node.IsFolder), "move " + from);
            if (!io.Ok)
            {
                return io;
            }
            if (!node.IsFolder && finalName != node.Name)
            {
                SyncStoredName(to, finalName);
            }
            Repath(node, destination, finalName);
            Refresh();
            return LibraryResult.Success;
        }

        /// <summary>Gives a renamed or moved node, and everything under it, its new path before the rescan, so
        /// <see cref="Refresh"/> keeps the same objects (it matches nodes by path): the UI holds nodes across these
        /// operations (selection, expanded folders, the open viewer).</summary>
        private static void Repath(LibraryNode node, LibraryFolder parent, string name)
        {
            node.Name = name;
            node.Parent = parent;
            if (node is LibraryEntry entry && entry.loaded != null && entry.loaded.Ok)
            {
                entry.loaded.Blueprint.Name = name;
            }
            SetPaths(node, Join(parent.RelativePath, node.IsFolder ? name : name + BlueprintFormat.FileSuffix));
        }

        private static void SetPaths(LibraryNode node, string relativePath)
        {
            node.RelativePath = relativePath;
            if (node is LibraryFolder folder)
            {
                foreach (LibraryNode child in folder.children)
                {
                    SetPaths(child, Join(relativePath, child.IsFolder ? child.Name : child.Name + BlueprintFormat.FileSuffix));
                }
            }
        }

        /// <summary>Moves a node to the session trash. Undo with <see cref="Undelete"/> until <see cref="CloseSession"/>.</summary>
        public static LibraryResult Delete(LibraryNode node, out TrashTicket ticket)
        {
            ticket = null;
            if (!Alive(node) || node.Parent == null)
            {
                return LibraryResult.Fail(LibraryError.NotFound);
            }
            string slot = Path.Combine(Path.Combine(Path.Combine(RootPath, TrashFolder), sessionId), (++trashCounter).ToString());
            string from = FullPathOf(node);
            string to = Path.Combine(slot, node.IsFolder ? node.Name : node.Name + BlueprintFormat.FileSuffix);
            LibraryResult io = Io(() =>
            {
                DirectoryInfo trash = Directory.CreateDirectory(Path.Combine(RootPath, TrashFolder));
                trash.Attributes |= FileAttributes.Hidden;
                Directory.CreateDirectory(slot);
                MovePath(from, to, node.IsFolder);
            }, "delete " + from);
            if (!io.Ok)
            {
                return io;
            }
            ticket = new TrashTicket { TrashPath = to, OriginalRelativeParent = node.Parent.RelativePath, IsFolder = node.IsFolder, Name = node.Name };
            tickets.Add(ticket);
            Refresh();
            return LibraryResult.Success;
        }

        /// <summary>Puts a deleted node back where it was (its folder is recreated if needed; a clash gets " (2)").</summary>
        public static LibraryResult Undelete(TrashTicket ticket, out LibraryNode restored)
        {
            restored = null;
            if (ticket == null || ticket.Expired || !(ticket.IsFolder ? Directory.Exists(ticket.TrashPath) : File.Exists(ticket.TrashPath)))
            {
                return LibraryResult.Fail(LibraryError.UndoExpired);
            }
            string parentPath = Path.Combine(RootPath, ticket.OriginalRelativeParent.Replace('/', Path.DirectorySeparatorChar));
            if (!IsInsideRoot(parentPath) && !SamePath(parentPath, RootPath))
            {
                return LibraryResult.Fail(LibraryError.NotInLibrary);
            }
            LibraryResult io = Io(() => Directory.CreateDirectory(parentPath), "recreate " + parentPath);
            if (!io.Ok)
            {
                return io;
            }
            Refresh();
            LibraryFolder parent = Find(ticket.OriginalRelativeParent) as LibraryFolder ?? Root;
            string name = UniqueName(parent, ticket.Name, ticket.IsFolder);
            string to = Path.Combine(FullPathOf(parent), ticket.IsFolder ? name : name + BlueprintFormat.FileSuffix);
            io = Io(() => MovePath(ticket.TrashPath, to, ticket.IsFolder), "undelete " + ticket.Name);
            if (!io.Ok)
            {
                return io;
            }
            if (!ticket.IsFolder && name != ticket.Name)
            {
                SyncStoredName(to, name);
            }
            ticket.Expired = true;
            tickets.Remove(ticket);
            Refresh();
            restored = Find(Join(parent.RelativePath, ticket.IsFolder ? name : name + BlueprintFormat.FileSuffix));
            return LibraryResult.Success;
        }

        /// <summary>Copies a blueprint next to itself as "name (2)".</summary>
        public static LibraryResult Duplicate(LibraryEntry entry, out LibraryEntry copy)
        {
            copy = null;
            if (!Alive(entry))
            {
                return LibraryResult.Fail(LibraryError.NotFound);
            }
            string name = UniqueName(entry.Parent, entry.Name, false);
            string to = Path.Combine(FullPathOf(entry.Parent), name + BlueprintFormat.FileSuffix);
            if (to.Length > MaxPathLength)
            {
                return LibraryResult.Fail(LibraryError.PathTooLong);
            }
            string from = FullPathOf(entry);
            LibraryResult io = Io(() => File.Copy(from, to), "duplicate " + from);
            if (!io.Ok)
            {
                return io;
            }
            SyncStoredName(to, name);
            Refresh();
            copy = Find(Join(entry.Parent.RelativePath, name + BlueprintFormat.FileSuffix)) as LibraryEntry;
            return LibraryResult.Success;
        }

        /// <summary>Writes a new blueprint file named <paramref name="name"/> in <paramref name="folder"/>. Refused with
        /// NameClash when one exists (the UI may then offer a unique name via <see cref="UniqueName"/>).</summary>
        public static LibraryResult Save(LibraryFolder folder, string name, Blueprint blueprint, out LibraryEntry entry)
        {
            entry = null;
            if (!Alive(folder))
            {
                return LibraryResult.Fail(LibraryError.NotFound);
            }
            LibraryResult check = CheckNew(folder, name, false, null);
            if (!check.Ok)
            {
                return check;
            }
            string path = Path.Combine(FullPathOf(folder), name + BlueprintFormat.FileSuffix);
            blueprint.Name = name;
            LibraryResult io = WriteBlueprint(path, blueprint);
            if (!io.Ok)
            {
                return io;
            }
            Refresh();
            entry = Find(Join(folder.RelativePath, name + BlueprintFormat.FileSuffix)) as LibraryEntry;
            return LibraryResult.Success;
        }

        /// <summary>Writes a changed blueprint back to its file (port labels, notes). The name stays the file name.</summary>
        public static LibraryResult Overwrite(LibraryEntry entry, Blueprint blueprint)
        {
            if (!Alive(entry))
            {
                return LibraryResult.Fail(LibraryError.NotFound);
            }
            blueprint.Name = entry.Name;
            LibraryResult io = WriteBlueprint(FullPathOf(entry), blueprint);
            if (io.Ok)
            {
                Refresh();
            }
            return io;
        }

        /// <summary>Imports a blueprint file from anywhere (a file the player picked). It is read with the usual limits
        /// and written back normalised, so only known fields reach the library. Named after the source file.</summary>
        public static LibraryResult ImportFile(string sourcePath, LibraryFolder destination, out LibraryEntry entry)
        {
            entry = null;
            if (!Alive(destination))
            {
                return LibraryResult.Fail(LibraryError.NotFound);
            }
            LoadResult loaded = BlueprintFormat.ReadFile(sourcePath);
            if (!loaded.Ok)
            {
                return LibraryResult.Fail(LibraryResult.FromLoad(loaded.Error), loaded.Detail);
            }
            string fileName = Path.GetFileName(sourcePath) ?? string.Empty;
            string stem = fileName.EndsWith(BlueprintFormat.FileSuffix, StringComparison.OrdinalIgnoreCase)
                ? fileName.Substring(0, fileName.Length - BlueprintFormat.FileSuffix.Length)
                : Path.GetFileNameWithoutExtension(fileName);
            string name = UniqueName(destination, MakeSafeName(stem, BlueprintsText.NewBlueprint), false);
            return Save(destination, name, loaded.Blueprint, out entry);
        }

        /// <summary>Imports pasted share text. The name comes from the text's stored name, made safe and unique.</summary>
        public static LibraryResult ImportText(string text, LibraryFolder destination, out LibraryEntry entry)
        {
            entry = null;
            if (!Alive(destination))
            {
                return LibraryResult.Fail(LibraryError.NotFound);
            }
            LoadResult loaded = BlueprintFormat.FromShareText(text);
            if (!loaded.Ok)
            {
                return LibraryResult.Fail(LibraryResult.FromLoad(loaded.Error), loaded.Detail);
            }
            string name = UniqueName(destination, MakeSafeName(loaded.Blueprint.Name, BlueprintsText.NewBlueprint), false);
            return Save(destination, name, loaded.Blueprint, out entry);
        }

        /// <summary>The share text of a library blueprint ("Copy as text"); null with the reason when it cannot be made.</summary>
        public static string ExportText(LibraryEntry entry, out LibraryResult result)
        {
            LoadResult loaded = Load(entry);
            if (!loaded.Ok)
            {
                result = LibraryResult.Fail(LibraryResult.FromLoad(loaded.Error), loaded.Detail);
                return null;
            }
            string text;
            try
            {
                text = BlueprintFormat.ToShareText(loaded.Blueprint);
            }
            catch (Exception e)
            {
                Log.Warn("Blueprints: could not make the share text: " + e);
                result = LibraryResult.Fail(LibraryError.IoError, e.Message);
                return null;
            }
            if (text.Length > BlueprintFormat.MaxTextChars)
            {
                result = LibraryResult.Fail(LibraryError.TooLarge);
                return null;
            }
            result = LibraryResult.Success;
            return text;
        }

        /// <summary>Copies the share text to the system clipboard (GUIUtility.systemCopyBuffer).</summary>
        public static LibraryResult CopyTextToClipboard(LibraryEntry entry)
        {
            string text = ExportText(entry, out LibraryResult result);
            if (text != null)
            {
                GUIUtility.systemCopyBuffer = text;
            }
            return result;
        }

        // ---- Showing files ---------------------------------------------------------------------------

        /// <summary>Opens a library folder in the system file manager (created first if missing).</summary>
        public static LibraryResult OpenFolder(LibraryFolder folder)
        {
            string path = folder != null ? FullPathOf(folder) : RootPath;
            if (!IsInsideRoot(path) && !SamePath(path, RootPath))
            {
                return LibraryResult.Fail(LibraryError.NotInLibrary);
            }
            return Io(() =>
            {
                Directory.CreateDirectory(path);
                Application.OpenURL(new Uri(path).AbsoluteUri);
            }, "open folder " + path);
        }

        /// <summary>Shows a blueprint file selected in Explorer (Windows) or Finder (macOS); on other systems opens its folder.</summary>
        public static LibraryResult Reveal(LibraryEntry entry)
        {
            if (!Alive(entry))
            {
                return LibraryResult.Fail(LibraryError.NotFound);
            }
            string path = Path.GetFullPath(FullPathOf(entry));
            if (!IsInsideRoot(path))
            {
                return LibraryResult.Fail(LibraryError.NotInLibrary);
            }
            try
            {
                if (Application.platform == RuntimePlatform.WindowsPlayer)
                {
                    System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + path + "\"");
                    return LibraryResult.Success;
                }
                if (Application.platform == RuntimePlatform.OSXPlayer)
                {
                    System.Diagnostics.Process.Start("open", "-R \"" + path + "\"");
                    return LibraryResult.Success;
                }
            }
            catch (Exception e)
            {
                Log.Warn("Blueprints: could not show the file, opening its folder instead: " + e.Message);
            }
            return OpenFolder(entry.Parent);
        }

        /// <summary>The platform's words for the reveal action.</summary>
        public static string RevealLabel => Application.platform == RuntimePlatform.WindowsPlayer ? Ui.BlueprintsUiText.RevealExplorer
            : Application.platform == RuntimePlatform.OSXPlayer ? Ui.BlueprintsUiText.RevealFinder : Ui.BlueprintsUiText.RevealFolder;

        public static string OpenFolderLabel => Application.platform == RuntimePlatform.WindowsPlayer ? Ui.BlueprintsUiText.OpenExplorer
            : Application.platform == RuntimePlatform.OSXPlayer ? Ui.BlueprintsUiText.RevealFinder : Ui.BlueprintsUiText.OpenFolder;

        // ---- Session ---------------------------------------------------------------------------------

        /// <summary>Ends the undo window: deletions become final and the session trash is removed. Call when the
        /// selector closes; also runs when the feature is turned off and at game exit.</summary>
        public static void CloseSession()
        {
            foreach (TrashTicket ticket in tickets)
            {
                ticket.Expired = true;
            }
            tickets.Clear();
            string mine = Path.Combine(Path.Combine(RootPath, TrashFolder), sessionId);
            try
            {
                if (Directory.Exists(mine))
                {
                    Directory.Delete(mine, true);
                }
            }
            catch (Exception e)
            {
                Log.Warn("Blueprints: could not empty the trash " + mine + ": " + e.Message);
            }
        }

        private static void PurgeStaleTrash()
        {
            if (staleTrashPurged)
            {
                return;
            }
            staleTrashPurged = true;
            string trash = Path.Combine(RootPath, TrashFolder);
            if (!Directory.Exists(trash))
            {
                return;
            }
            foreach (string dir in Directory.GetDirectories(trash))
            {
                if (!string.Equals(Path.GetFileName(dir), sessionId, StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        Directory.Delete(dir, true);
                    }
                    catch (Exception e)
                    {
                        Log.Warn("Blueprints: could not remove an old trash folder " + dir + ": " + e.Message);
                    }
                }
            }
        }

        // ---- Paths and IO ----------------------------------------------------------------------------

        /// <summary>Absolute path of a node, built from the root and the node names only (never from file content).</summary>
        public static string FullPathOf(LibraryNode node)
        {
            if (node == null || node.Parent == null)
            {
                return RootPath;
            }
            string parent = FullPathOf(node.Parent);
            return Path.Combine(parent, node.IsFolder ? node.Name : node.Name + BlueprintFormat.FileSuffix);
        }

        /// <summary>True when <paramref name="path"/> is strictly inside the library root.</summary>
        public static bool IsInsideRoot(string path)
        {
            try
            {
                string full = Path.GetFullPath(path);
                string rootWithSep = RootPath.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                return full.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool SamePath(string a, string b)
        {
            try
            {
                return string.Equals(Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar), Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool Alive(LibraryNode node)
        {
            if (node == null)
            {
                return false;
            }
            string path = FullPathOf(node);
            return node.IsFolder ? Directory.Exists(path) : File.Exists(path);
        }

        private static int Height(LibraryFolder folder)
        {
            int height = 0;
            foreach (LibraryNode child in folder.children)
            {
                if (child is LibraryFolder sub)
                {
                    height = Math.Max(height, 1 + Height(sub));
                }
            }
            return height;
        }

        private static string Join(string parent, string name)
        {
            return parent.Length == 0 ? name : parent + "/" + name;
        }

        /// <summary>Moves a file or folder; a change of letter case alone goes through a temporary name, because
        /// Directory.Move refuses paths that differ only in case.</summary>
        private static void MovePath(string from, string to, bool isFolder)
        {
            if (!IsInsideRoot(from) || !IsInsideRoot(to))
            {
                throw new IOException("path outside the library");
            }
            if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
            {
                string temp = from + ".renaming-" + Guid.NewGuid().ToString("N").Substring(0, 6);
                MovePath(from, temp, isFolder);
                from = temp;
            }
            if (isFolder)
            {
                Directory.Move(from, to);
            }
            else
            {
                File.Move(from, to);
            }
        }

        /// <summary>Serialises and writes through a temporary file, so a failed write never leaves half a file.</summary>
        private static LibraryResult WriteBlueprint(string path, Blueprint blueprint)
        {
            if (!IsInsideRoot(path))
            {
                return LibraryResult.Fail(LibraryError.NotInLibrary);
            }
            string text;
            try
            {
                text = BlueprintFormat.Serialize(blueprint, true);
            }
            catch (Exception e)
            {
                Log.Warn("Blueprints: could not serialise " + blueprint.Name + ": " + e);
                return LibraryResult.Fail(LibraryError.IoError, e.Message);
            }
            if (Encoding.UTF8.GetByteCount(text) > BlueprintFormat.MaxFileBytes)
            {
                return LibraryResult.Fail(LibraryError.TooLarge);
            }
            return Io(() =>
            {
                string temp = path + ".tmp";
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                File.Move(temp, path);
            }, "write " + path);
        }

        /// <summary>Keeps the stored "name" in step with the file name after a rename, move or copy (best effort:
        /// a damaged file is left as it is, and the file name wins when reading anyway).</summary>
        private static void SyncStoredName(string path, string name)
        {
            LoadResult loaded = BlueprintFormat.ReadFile(path);
            if (loaded.Ok && loaded.Blueprint.Name != name)
            {
                loaded.Blueprint.Name = name;
                WriteBlueprint(path, loaded.Blueprint);
            }
        }

        private static LibraryResult Io(System.Action action, string what)
        {
            try
            {
                action();
                return LibraryResult.Success;
            }
            catch (PathTooLongException e)
            {
                return LibraryResult.Fail(LibraryError.PathTooLong, e.Message);
            }
            catch (Exception e)
            {
                Log.Warn("Blueprints: could not " + what + ": " + e.Message);
                return LibraryResult.Fail(LibraryError.IoError, e.Message);
            }
        }

        private static void RaiseChanged()
        {
            try
            {
                changedHandlers?.Invoke();
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Library.Changed", e);
            }
        }
    }
}
