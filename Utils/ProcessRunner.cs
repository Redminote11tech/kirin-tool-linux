// Licensed to Kethily Daniel & NDXCode under one or more agreements.
// Kethily Daniel & NDXCode licenses this file to you under the Business Source License 1.1.
// See the LICENSE file in the project root for more information.

/*
 * Copyright (c) 2026 Kethily Daniel & NDXCode. All rights reserved.
 * 
 * Use of this software is governed by the Business Source License included 
 * in the LICENSE file and at www.mariadb.com/bsl11.
 * 
 * Change Date: Four years from the date each version of the Licensed Work 
 * is first publicly distributed.
 * 
 * On the Change Date, in accordance with the Business Source License, 
 * use of this software will be governed by the GNU General Public License v3.0 
 * or later (GPL-3.0-or-later).
 * 
 * Contact Information: https://kirintool.cfd
 */

using Kirin_Tool.Models;
using System.Diagnostics;
using System.Threading.Tasks;
using System;
using System.Threading;
using System.IO;
using System.Collections.Generic;
using System.Linq;

namespace Kirin_Tool.Utils
{
    public static class ProcessRunner
    {
        private static readonly object LogLock = new object();

        public static Task<ProcessResult> RunAsync(string executablePath, string arguments, int timeoutMinutes = 300, int timeoutSeconds = 0)
        {
            var info = StartInfo(executablePath);
            info.Arguments = arguments;
            return RunAsync(info, arguments, timeoutMinutes, timeoutSeconds);
        }

        public static Task<ProcessResult> RunAsync(string executablePath, IReadOnlyList<string> arguments, int timeoutMinutes = 300, int timeoutSeconds = 0)
        {
            var info = StartInfo(executablePath);
            foreach (string arg in arguments) info.ArgumentList.Add(arg);
            return RunAsync(info, string.Join(" ", arguments.Select(a => System.Text.Json.JsonSerializer.Serialize(a))), timeoutMinutes, timeoutSeconds);
        }

        private static ProcessStartInfo StartInfo(string executablePath) => new ProcessStartInfo
        {
            FileName = executablePath, RedirectStandardOutput = true, RedirectStandardError = true,
            UseShellExecute = false, CreateNoWindow = true
        };

        private static async Task<ProcessResult> RunAsync(ProcessStartInfo processStartInfo, string arguments, int timeoutMinutes, int timeoutSeconds)
        {
            string executablePath = processStartInfo.FileName;
            using var process = new Process { StartInfo = processStartInfo };
            process.Start();

            var timeout = timeoutSeconds > 0 ? TimeSpan.FromSeconds(timeoutSeconds) : TimeSpan.FromMinutes(timeoutMinutes);
            using var cts = new CancellationTokenSource(timeout);

            try
            {
                var outputTask = process.StandardOutput.ReadToEndAsync();
                var errorTask = process.StandardError.ReadToEndAsync();

                await process.WaitForExitAsync(cts.Token);

                string output = await outputTask;
                string error = await errorTask;

                var result = new ProcessResult
                {
                    ExitCode = process.ExitCode,
                    Output = output + error,
                    StandardOutput = output,
                    ErrorOutput = error,
                    Arguments = arguments
                };

                WriteLog(executablePath, arguments, result.Output);

                return result;
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(); } catch (InvalidOperationException) { }
                WriteLog(executablePath, arguments, $"[Process Timed Out after {timeout.TotalSeconds} seconds]");
                throw new TimeoutException($"Process timed out after {(int)timeout.TotalSeconds} seconds");
            }
        }

        private static void WriteLog(string executablePath, string arguments, string output)
        {
            if (!executablePath.Contains("fastboot", StringComparison.OrdinalIgnoreCase)) return;
            WriteDiagnostic($"{Path.GetFileName(executablePath)} {arguments}", output);
        }

        public static void WriteDiagnostic(string source, string output)
        {
            try
            {
                string fileName = $"kirintool_log_{DateTime.Now:yyyy_MM_dd}.log";
                string timestamp = DateTime.Now.ToString("HH:mm:ss");
                string cmdText = source;
                string logMessage = $"[{timestamp}] {cmdText}\n{output}\n\n";

                // Prefer a log dir next to the executable; when that is not
                // writable (AppImage squashfs, root-owned pacman install),
                // fall back to the user's XDG state directory.
                string exeLogDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "log");
                string xdgState = Environment.GetEnvironmentVariable("XDG_STATE_HOME");
                if (string.IsNullOrWhiteSpace(xdgState))
                {
                    xdgState = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "state");
                }
                string userLogDir = Path.Combine(xdgState, "Kirin-Tool", "log");

                foreach (var logDir in new[] { exeLogDir, userLogDir })
                {
                    try
                    {
                        Directory.CreateDirectory(logDir);
                        lock (LogLock)
                        {
                            File.AppendAllText(Path.Combine(logDir, fileName), logMessage);
                        }
                        return;
                    }
                    catch
                    {
                        // try the next candidate
                    }
                }
            }
            catch {}
        }
    }
}