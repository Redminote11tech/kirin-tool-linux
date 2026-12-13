// Licensed to the repository's Business Source License 1.1. See LICENSE.
using System;
using System.IO;

namespace Kirin_Tool.Services.USBUpdate;

/// <summary>
/// The one way the USB-update workflow removes its scratch directory (D-14 / audit BB-13+BB-16).
/// The old code called <c>Directory.Delete(directory, recursive: true)</c> directly from three call
/// sites; this wrapper asks <see cref="DloadSentinel"/> first and, when the sentinel refuses,
/// deletes nothing and logs the refusal instead of continuing silently.
/// </summary>
public static class DloadDirectoryCleaner
{
    /// <summary>
    /// Delete <paramref name="directory"/> only when <see cref="DloadSentinel"/> recognises it as the
    /// workflow's own scratch directory. Returns the verdict so the caller can log/report it; a
    /// refusal is not an exception (the caller continues, exactly like a failed delete did before).
    /// </summary>
    public static DloadCleanupVerdict Clean(string directory, Action<string>? log = null)
    {
        DloadCleanupVerdict verdict = DloadSentinel.EvaluateDirectory(directory);
        if (verdict.MayDelete)
        {
            try
            {
                if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
            }
            catch (IOException ex)
            {
                log?.Invoke("dload directory delete failed (" + ex.GetType().Name + "): " + verdict.Reason);
                return verdict;
            }
            catch (UnauthorizedAccessException ex)
            {
                log?.Invoke("dload directory delete failed (" + ex.GetType().Name + "): " + verdict.Reason);
                return verdict;
            }

            log?.Invoke("dload directory removed: " + verdict.Reason);
            return verdict;
        }

        // Evidence that the delete was refused on purpose, with what was actually found.
        log?.Invoke("refusing to delete the dload directory: " + verdict.Reason
            + (verdict.Unexpected.Count == 0 ? "" : " (unexpected: " + string.Join(", ", verdict.Unexpected) + ")"));
        return verdict;
    }
}
