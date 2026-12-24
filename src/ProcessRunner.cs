using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace YouTubeDownloader
{
    internal sealed class ProcessOutput
    {
        public int ExitCode;
        public string StandardOutput = "";
        public string StandardError = "";
        public bool WasCancelled;
    }

    internal static class ProcessRunner
    {
        public static Task<ProcessOutput> RunAsync(
            string fileName,
            string arguments,
            Action<string> onStdOut,
            Action<string> onStdErr,
            CancellationToken cancellationToken)
        {
            return RunAsync(fileName, arguments, onStdOut, onStdErr, cancellationToken, null);
        }

        public static Task<ProcessOutput> RunAsync(
            string fileName,
            string arguments,
            Action<string> onStdOut,
            Action<string> onStdErr,
            CancellationToken cancellationToken,
            string workingDirectory)
        {
            TaskCompletionSource<ProcessOutput> completion =
                new TaskCompletionSource<ProcessOutput>(TaskCreationOptions.RunContinuationsAsynchronously);
            StringBuilder stdout = new StringBuilder();
            StringBuilder stderr = new StringBuilder();

            Process process = new Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = string.IsNullOrEmpty(workingDirectory)
                    ? AppDomain.CurrentDomain.BaseDirectory
                    : workingDirectory
            };

            object sync = new object();
            process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
            {
                if (e.Data == null) return;
                lock (sync) stdout.AppendLine(e.Data);
                if (onStdOut != null)
                {
                    try { onStdOut(e.Data); }
                    catch { }
                }
            };
            process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
            {
                if (e.Data == null) return;
                lock (sync) stderr.AppendLine(e.Data);
                if (onStdErr != null)
                {
                    try { onStdErr(e.Data); }
                    catch { }
                }
            };

            CancellationTokenRegistration registration = new CancellationTokenRegistration();
            try
            {
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                if (cancellationToken.CanBeCanceled)
                {
                    registration = cancellationToken.Register(delegate
                    {
                        KillProcessTree(process);
                    });
                }

                Task.Run(delegate
                {
                    try
                    {
                        process.WaitForExit();
                        // The parameterless overload also waits for redirected streams to drain.
                        process.WaitForExit();
                        string outText;
                        string errText;
                        lock (sync)
                        {
                            outText = stdout.ToString();
                            errText = stderr.ToString();
                        }
                        ProcessOutput result = new ProcessOutput();
                        result.ExitCode = process.ExitCode;
                        result.StandardOutput = outText;
                        result.StandardError = errText;
                        result.WasCancelled = cancellationToken.IsCancellationRequested;
                        completion.TrySetResult(result);
                    }
                    catch (Exception ex)
                    {
                        completion.TrySetException(ex);
                    }
                    finally
                    {
                        try { registration.Dispose(); } catch { }
                        try { process.Dispose(); } catch { }
                    }
                });
            }
            catch (Exception ex)
            {
                try { registration.Dispose(); } catch { }
                try { process.Dispose(); } catch { }
                completion.TrySetException(ex);
            }

            return completion.Task;
        }

        private static void KillProcessTree(Process process)
        {
            if (process == null) return;
            try
            {
                if (process.HasExited) return;
                ProcessStartInfo info = new ProcessStartInfo("taskkill",
                    "/PID " + process.Id + " /T /F");
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                info.WindowStyle = ProcessWindowStyle.Hidden;
                using (Process killer = Process.Start(info))
                {
                    if (killer != null) killer.WaitForExit(4000);
                }
            }
            catch
            {
                try
                {
                    if (!process.HasExited) process.Kill();
                }
                catch { }
            }
        }

        public static string Quote(string value)
        {
            if (value == null) return "\"\"";
            if (value.Length == 0) return "\"\"";
            if (value.IndexOfAny(new char[] { ' ', '\t', '"', '\\' }) < 0) return value;

            StringBuilder sb = new StringBuilder();
            sb.Append('"');
            int backslashes = 0;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '\\')
                {
                    backslashes++;
                    continue;
                }
                if (c == '"')
                {
                    // Экранируем все накопленные слэши и саму кавычку.
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                    backslashes = 0;
                    continue;
                }
                sb.Append('\\', backslashes);
                backslashes = 0;
                sb.Append(c);
            }
            // Слэши перед закрывающей кавычкой должны быть удвоены, иначе они
            // экранируют кавычку и аргумент «съедает» следующие параметры.
            sb.Append('\\', backslashes * 2);
            sb.Append('"');
            return sb.ToString();
        }
    }
}
