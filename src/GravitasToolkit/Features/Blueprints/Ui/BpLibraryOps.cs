using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;
using T = GravitasToolkit.Features.Blueprints.Ui.BlueprintsUiText;

namespace GravitasToolkit.Features.Blueprints.Ui
{
    /// <summary>
    /// Library actions as the UI performs them: each calls <see cref="BlueprintLibrary"/>, keeps the selection and
    /// expanded folders by relative path, and reports only what the player cannot already see: a refusal message
    /// (never the detail) or "Deleted X · Undo" in the selector's status line. Successes whose result is visible in the
    /// tree (rename, move, new folder, duplicate) say nothing and clear the status line.
    /// </summary>
    internal static class BpLibraryOps
    {
        public static LibraryNode Selected()
        {
            return string.IsNullOrEmpty(BpHost.SelectedPath) ? null : BlueprintLibrary.Find(BpHost.SelectedPath);
        }

        /// <summary>The selected folder, or the selected blueprint's folder, or the root.</summary>
        public static LibraryFolder SelectedFolder()
        {
            LibraryNode node = Selected();
            if (node is LibraryFolder folder)
            {
                return folder;
            }
            if (node != null && node.Parent != null)
            {
                return node.Parent;
            }
            return BlueprintLibrary.Root;
        }

        public static string FolderName(LibraryFolder folder)
        {
            return folder == null || folder.Parent == null ? T.RootName : folder.Name;
        }

        /// <summary>"Blueprints › Plumbing › Locks".</summary>
        public static string FolderLabel(LibraryFolder folder)
        {
            if (folder == null || folder.Parent == null)
            {
                return T.RootName;
            }
            List<string> names = new List<string>();
            for (LibraryFolder f = folder; f != null; f = f.Parent)
            {
                names.Add(FolderName(f));
            }
            names.Reverse();
            return string.Join(T.PathSeparator, names.ToArray());
        }

        /// <summary>The folder path of a search hit, without the root ("Plumbing › Locks"; empty at the root).</summary>
        public static string PathWithoutRoot(LibraryFolder folder)
        {
            if (folder == null || folder.Parent == null)
            {
                return string.Empty;
            }
            List<string> names = new List<string>();
            for (LibraryFolder f = folder; f != null && f.Parent != null; f = f.Parent)
            {
                names.Add(f.Name);
            }
            names.Reverse();
            return string.Join(T.PathSeparator, names.ToArray());
        }

        public static void AllFolders(LibraryFolder folder, List<LibraryFolder> into)
        {
            into.Add(folder);
            foreach (LibraryNode child in BlueprintLibrary.Children(folder, LibrarySort.Name))
            {
                if (child is LibraryFolder sub)
                {
                    AllFolders(sub, into);
                }
            }
        }

        /// <summary>True when <paramref name="inner"/> is <paramref name="outer"/> or below it.</summary>
        public static bool IsInside(LibraryFolder outer, LibraryFolder inner)
        {
            for (LibraryFolder f = inner; f != null; f = f.Parent)
            {
                if (f == outer)
                {
                    return true;
                }
            }
            return false;
        }

        public static int CountFolders(LibraryFolder folder)
        {
            int count = 0;
            foreach (LibraryNode child in folder.Children)
            {
                if (child is LibraryFolder sub)
                {
                    count += 1 + CountFolders(sub);
                }
            }
            return count;
        }

        public static void ExpandTo(LibraryNode node)
        {
            for (LibraryFolder f = node?.Parent; f != null && f.Parent != null; f = f.Parent)
            {
                BpHost.Expanded.Add(f.RelativePath);
            }
        }

        /// <summary>Selects a node, opens its folders and shows the selector scrolled to it.</summary>
        public static void SelectAndShow(LibraryNode node)
        {
            if (node == null)
            {
                return;
            }
            BpHost.SelectedPath = node.RelativePath;
            ExpandTo(node);
            if (!BpHost.SelectorVisible && !BpHost.ViewerOpen)
            {
                BpHost.ShowSelector();
            }
            BpHost.Selector?.ClearSearch();
            BpHost.Selector?.LibraryChanged();
            BpHost.Selector?.RevealSelected();
        }

        /// <summary>Show in Explorer / Open folder from the selector: a refusal goes to the status line.</summary>
        public static void Reveal(LibraryNode node)
        {
            string error = TryReveal(node);
            if (error != null)
            {
                BpHost.StatusError(error);
            }
            else
            {
                BpHost.ClearStatus();
            }
        }

        /// <summary>Show in Explorer / Open folder; returns the refusal message (null on success) for the caller to
        /// show in its own panel.</summary>
        public static string TryReveal(LibraryNode node)
        {
            LibraryResult result = node is LibraryEntry entry ? BlueprintLibrary.Reveal(entry) : BlueprintLibrary.OpenFolder(node as LibraryFolder);
            return result.Ok ? null : result.Message;
        }

        /// <summary>Redraws the tree and scrolls the selected row into view (the visible result of an action).</summary>
        private static void ShowSelected()
        {
            BpHost.Selector?.LibraryChanged();
            BpHost.Selector?.RevealSelected();
        }

        /// <summary>A menu of folders (indented) under a button; <paramref name="exclude"/> and its subfolders are left out.</summary>
        public static void PickFolder(RectTransform anchor, LibraryFolder current, LibraryFolder exclude, System.Action<LibraryFolder> picked)
        {
            BpMenu menu = BpHost.GetMenu();
            if (menu == null)
            {
                return;
            }
            List<LibraryFolder> folders = new List<LibraryFolder>();
            AllFolders(BlueprintLibrary.Root, folders);
            List<BpMenuItem> items = new List<BpMenuItem>();
            foreach (LibraryFolder folder in folders)
            {
                if (exclude != null && IsInside(exclude, folder))
                {
                    continue;
                }
                LibraryFolder captured = folder;
                items.Add(new BpMenuItem
                {
                    Label = new string(' ', 3 * folder.Depth) + FolderName(folder),
                    Checked = folder == current,
                    OnClick = () => picked(captured),
                });
                if (items.Count >= 60)
                {
                    break;
                }
            }
            menu.ShowBelow(anchor, items);
        }

        // ---- Operations (no floating notices; see the class summary) ------------------------------------

        public static LibraryFolder NewFolderIn(LibraryFolder parent)
        {
            parent = parent ?? BlueprintLibrary.Root;
            LibraryResult result = BlueprintLibrary.CreateFolder(parent, BlueprintLibrary.UniqueName(parent, T.NewFolderName, true), out LibraryFolder created);
            if (!result.Ok)
            {
                BpHost.StatusError(result.Message);
                return null;
            }
            BpHost.ClearStatus();
            if (parent.Parent != null)
            {
                BpHost.Expanded.Add(parent.RelativePath);
                ExpandTo(parent);
            }
            BpHost.SelectedPath = created.RelativePath;
            return created;
        }

        /// <summary>Renames; a refusal comes back in <paramref name="error"/> for the row's inline error line. The new
        /// name is visible in the row, so success says nothing.</summary>
        public static bool Rename(LibraryNode node, string newName, bool fresh, out string error)
        {
            error = null;
            string before = node.Name;
            string trimmed = (newName ?? string.Empty).Trim();
            if (trimmed == before)
            {
                return true;
            }
            bool wasSelected = string.Equals(BpHost.SelectedPath, node.RelativePath, StringComparison.OrdinalIgnoreCase);
            LibraryResult result = BlueprintLibrary.Rename(node, trimmed);
            if (!result.Ok)
            {
                error = result.Message;
                return false;
            }
            BpHost.ClearStatus();
            RenameExpanded(node);
            if (wasSelected)
            {
                BpHost.SelectedPath = node.RelativePath;
            }
            return true;
        }

        /// <summary>Keeps a renamed or moved folder open (expanded state is kept by path).</summary>
        private static void RenameExpanded(LibraryNode node)
        {
            if (node is LibraryFolder)
            {
                BpHost.Expanded.Add(node.RelativePath);
            }
        }

        public static bool CanDrop(LibraryNode node, LibraryFolder dest)
        {
            return node != null && dest != null && dest != node && dest != node.Parent
                && !(node is LibraryFolder folder && IsInside(folder, dest));
        }

        /// <summary>Moves; the moved row is selected and scrolled into view in its new folder, so success says
        /// nothing. A refusal goes to the status line.</summary>
        public static void Move(LibraryNode node, LibraryFolder dest)
        {
            if (!CanDrop(node, dest))
            {
                if (node is LibraryFolder folder && dest != null && IsInside(folder, dest))
                {
                    BpHost.StatusError(BlueprintsText.ErrorIntoItself);
                }
                return;
            }
            bool expanded = node is LibraryFolder && BpHost.Expanded.Contains(node.RelativePath);
            LibraryResult result = BlueprintLibrary.Move(node, dest, out string _);
            if (!result.Ok)
            {
                BpHost.StatusError(result.Message);
                return;
            }
            BpHost.ClearStatus();
            if (expanded)
            {
                BpHost.Expanded.Add(node.RelativePath);
            }
            if (dest.Parent != null)
            {
                BpHost.Expanded.Add(dest.RelativePath);
                ExpandTo(dest);
            }
            BpHost.SelectedPath = node.RelativePath;
            ShowSelected();
        }

        /// <summary>Delete: empty things go at once with Undo; a folder with things in it asks first.</summary>
        public static void AskDelete(LibraryNode node)
        {
            if (node == null || node.Parent == null)
            {
                return;
            }
            if (node is LibraryFolder folder && folder.Children.Count > 0)
            {
                BpDialogs.ShowDeleteFolder(folder);
                return;
            }
            Delete(node);
        }

        /// <summary>Deletes; the row is gone, so the status line says what went and offers Undo (also Ctrl+Z in the
        /// selector) until the next action, its ✕, or the selector closing (which ends the library session).</summary>
        public static void Delete(LibraryNode node)
        {
            string name = node.Name;
            LibraryResult result = BlueprintLibrary.Delete(node, out TrashTicket ticket);
            if (!result.Ok)
            {
                BpHost.StatusError(result.Message);
                return;
            }
            BpHost.Status(string.Format(T.StatusDeletedFormat, name), false, T.Undo, () =>
            {
                LibraryResult undo = BlueprintLibrary.Undelete(ticket, out LibraryNode restored);
                if (!undo.Ok)
                {
                    BpHost.StatusError(undo.Message);
                    return;
                }
                if (restored != null)
                {
                    BpHost.SelectedPath = restored.RelativePath;
                    ExpandTo(restored);
                    ShowSelected();
                }
            }, true);
        }

        /// <summary>Duplicates; the copy is selected and scrolled into view, so success says nothing.</summary>
        public static void Duplicate(LibraryEntry entry)
        {
            LibraryResult result = BlueprintLibrary.Duplicate(entry, out LibraryEntry copy);
            if (!result.Ok)
            {
                BpHost.StatusError(result.Message);
                return;
            }
            BpHost.ClearStatus();
            BpHost.SelectedPath = copy.RelativePath;
            ShowSelected();
        }

        /// <summary>Copies the blueprint's text. True on success (the menu item shows "Copied" in place); a refusal
        /// goes to the status line.</summary>
        public static bool CopyText(LibraryEntry entry)
        {
            LibraryResult result = BlueprintLibrary.CopyTextToClipboard(entry);
            if (!result.Ok)
            {
                BpHost.StatusError(result.Message);
                return false;
            }
            BpHost.ClearStatus();
            return true;
        }
        public static void SafeRun(string what, System.Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Ui.Op." + what, e);
            }
        }
    }
}
