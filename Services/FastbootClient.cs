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
using Kirin_Tool.Services.Verdict;
using Kirin_Tool.Utils;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Kirin_Tool.Services
{
    public class FastbootClient
    {
        private readonly string _fastbootPath;

        private const int UnlockTimeoutMinutes = 300;

        public FastbootClient(string executablePath = null)
        {
            _fastbootPath = !string.IsNullOrWhiteSpace(executablePath)
                ? ResolveExecutablePath(executablePath)
                : ResolveDefaultFastbootPath();
        }

        public async Task<bool> IsDeviceConnected()
        {
            try
            {
                var result = await ProcessRunner.RunAsync(_fastbootPath, "devices");
                return result.IsSuccess && result.Output
                    .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(line => line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                    .Any(columns => columns.Length >= 2 &&
                        string.Equals(columns[1], "fastboot", StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string ResolveDefaultFastbootPath()
        {
            if (OperatingSystem.IsWindows())
            {
                return Path.Combine(AppContext.BaseDirectory, "fastboot", "fastboot.exe");
            }

            // Linux releases bundle the native Huawei client. Keep the system
            // fallback for manually built app directories without that binary.
            string bundledPath = Path.Combine(AppContext.BaseDirectory, "fastboot", "fastboot");
            if (File.Exists(bundledPath))
            {
                return bundledPath;
            }

            const string systemPath = "/usr/bin/fastboot";
            return File.Exists(systemPath) ? systemPath : "fastboot";
        }

        private static string ResolveExecutablePath(string executablePath)
        {
            return Path.IsPathRooted(executablePath)
                ? executablePath
                : Path.Combine(AppContext.BaseDirectory, executablePath);
        }

        public async Task<string> ReadNveVariable(string variable)
        {
            var result = await QueryVariableAsync($"nve:{variable}");
            return FastbootReadResponses.Variable(result, $"nve:{variable}");
        }

        public async Task<IReadOnlyDictionary<string, string>> ReadPsidAsync()
        {
            var result = await ProcessRunner.RunAsync(_fastbootPath, new[] { "oem", "get-psid" }, timeoutSeconds: 10);
            return FastbootReadResponses.Psid(result);
        }

        public Task<ProcessResult> QueryVariableAsync(string variable) =>
            ProcessRunner.RunAsync(_fastbootPath, new[] { "getvar", variable }, timeoutSeconds: 10);

        public async Task<ProcessResult> WriteNveVariable(string variable, string value)
        {
            return await ProcessRunner.RunAsync(_fastbootPath, $"getvar nve:{variable}@{value}");
        }

        public async Task<ProcessResult> FlashPartition(string partitionName, string filePath)
        {
            return await ProcessRunner.RunAsync(_fastbootPath, new[] { "flash", partitionName, filePath });
        }

        public async Task<FrpBypassResult> EraseFrpWithSteps()
        {
            var result = new FrpBypassResult();

            var step1Result = await ProcessRunner.RunAsync(_fastbootPath, "erase frp");
            // D-10: success only when a line ends in OKAY/SUCCESS (either stream); a
            // failure token anywhere (e.g. "FAILED (remote: ...)") wins over a stray OKAY.
            result.Step1Success = step1Result.IsSuccess && CommandOutput.Classify(step1Result) == CommandOutputVerdict.Succeeded;
            result.Step1Output = step1Result.Output;

            var step2Result = await ProcessRunner.RunAsync(_fastbootPath, "erase config");
            result.Step2Success = step2Result.IsSuccess && CommandOutput.Classify(step2Result) == CommandOutputVerdict.Succeeded;
            result.Step2Output = step2Result.Output;

            var step3Result = await ProcessRunner.RunAsync(_fastbootPath, "oem frp-erase");
            result.Step3Success = step3Result.IsSuccess && CommandOutput.Classify(step3Result) == CommandOutputVerdict.Succeeded;
            result.Step3Output = step3Result.Output;


            return result;
        }

        public async Task<EnableDowngradeResult> EnableDowngradeWithSteps()
        {
            var result = new EnableDowngradeResult();

            var step1Result = await ProcessRunner.RunAsync(_fastbootPath, "oem oeminfoerase-amssver");
            result.Step1Success = step1Result.IsSuccess && CommandOutput.Classify(step1Result) == CommandOutputVerdict.Succeeded;
            result.Step1Output = step1Result.Output;

            var step2Result = await ProcessRunner.RunAsync(_fastbootPath, "oem oeminfoerase-basever");
            result.Step2Success = step2Result.IsSuccess && CommandOutput.Classify(step2Result) == CommandOutputVerdict.Succeeded;
            result.Step2Output = step2Result.Output;

            var step3Result = await ProcessRunner.RunAsync(_fastbootPath, "oem oeminfoerase-custver");
            result.Step3Success = step3Result.IsSuccess && CommandOutput.Classify(step3Result) == CommandOutputVerdict.Succeeded;
            result.Step3Output = step3Result.Output;

            var step4Result = await ProcessRunner.RunAsync(_fastbootPath, "oem oeminfoerase-preloadver");
            result.Step4Success = step4Result.IsSuccess && CommandOutput.Classify(step4Result) == CommandOutputVerdict.Succeeded;
            result.Step4Output = step4Result.Output;

            return result;
        }

        public async Task<ProcessResult> PullOemInfo(string outputPath)
        {
            return await ProcessRunner.RunAsync(_fastbootPath, $"oem dump-emmc oeminfo \"{outputPath}\"");
        }

        public async Task<ProcessResult> FlashOemInfo(string filePath)
        {
            return await ProcessRunner.RunAsync(_fastbootPath, $"flash oeminfo \"{filePath}\"");
        }

        public async Task<string> GetVarAsync(string variable)
        {
            var result = await ProcessRunner.RunAsync(_fastbootPath, $"getvar {variable}", timeoutSeconds: 10);
            return result.Output;
        }

        public async Task<string> OemCommandAsync(string command, int timeoutMinutes = 300)
        {
            var result = await ProcessRunner.RunAsync(_fastbootPath, $"oem {command}", timeoutMinutes: timeoutMinutes);
            return result.Output;
        }

        public async Task<string> CommandAsync(string arguments, int timeoutMinutes = 300)
        {
            var result = await ProcessRunner.RunAsync(_fastbootPath, arguments, timeoutMinutes: timeoutMinutes);
            return result.Output;
        }

        public async Task<string> RebootBootloaderAsync()
        {
            return await CommandAsync("reboot-bootloader");
        }

        public async Task<(bool IsSuccess, string Output)> UnlockBootloaderAsync(IProgress<string> progress = null, CancellationToken cancellationToken = default)
        {
            var processStartInfo = new ProcessStartInfo
            {
                FileName = _fastbootPath,
                Arguments = "oem unlock UUUUUUUUUUUUUUUU",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            using var process = new Process { StartInfo = processStartInfo };
            
            var outputBuilder = new StringBuilder();
            var errorBuilder = new StringBuilder();
            var combinedBuilder = new StringBuilder();
            var outputLock = new object();

            process.Start();

            var outputTask = Task.Run(async () =>
            {
                try
                {
                    using var reader = process.StandardOutput;
                    char[] chunk = new char[256];
                    while (true)
                    {
                        int read = await reader.ReadAsync(chunk, 0, chunk.Length);
                        if (read == 0)
                        {
                            break;
                        }

                        lock (outputLock)
                        {
                            outputBuilder.Append(chunk, 0, read);
                            combinedBuilder.Append(chunk, 0, read);
                            progress?.Report(combinedBuilder.ToString());
                        }
                    }
                }
                catch (Exception ex)
                {
                }
            });

            var errorTask = Task.Run(async () =>
            {
                try
                {
                    using var reader = process.StandardError;
                    char[] chunk = new char[256];
                    while (true)
                    {
                        int read = await reader.ReadAsync(chunk, 0, chunk.Length);
                        if (read == 0)
                        {
                            break;
                        }

                        lock (outputLock)
                        {
                            errorBuilder.Append(chunk, 0, read);
                            combinedBuilder.Append(chunk, 0, read);
                            progress?.Report(combinedBuilder.ToString());
                        }
                    }
                }
                catch (Exception ex)
                {
                }
            });

            using var timeoutCts = new CancellationTokenSource(TimeSpan.FromMinutes(UnlockTimeoutMinutes));
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(timeoutCts.Token, cancellationToken);
            try
            {
                await process.WaitForExitAsync(linkedCts.Token);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(); } catch (InvalidOperationException) { }
                try { process.WaitForExit(2000); } catch (InvalidOperationException) { }
                if (cancellationToken.IsCancellationRequested)
                {
                    return (false, "Unlock cancelled by user.");
                }
                return (false, $"Process timed out after {UnlockTimeoutMinutes} minutes");
            }

            await Task.Delay(500);
            try
            {
                await Task.WhenAny(Task.WhenAll(outputTask, errorTask), Task.Delay(2000));
            }
            catch { }

            string output;
            lock (outputLock)
            {
                output = combinedBuilder.ToString();
            }
            return (process.ExitCode == 0, output);
        }

        public async Task<ProcessResult> RebootAsync()
        {
            return await ProcessRunner.RunAsync(_fastbootPath, "reboot");
        }
    }
}
