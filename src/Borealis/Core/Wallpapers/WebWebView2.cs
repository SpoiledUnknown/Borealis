using Borealis.Common;
using Borealis.Common.Exceptions;
using Borealis.Common.Extensions;
using Borealis.Common.Helpers;
using Borealis.Common.Helpers.Pinvoke;
using Borealis.Common.JsonConverters;
using Borealis.Models;
using Borealis.Models.Enums;
using Borealis.Models.Message;
using Microsoft.Extensions.Primitives;
using Newtonsoft.Json;
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Borealis.Core.Wallpapers
{
    public class WebWebView2 : IWallpaper
    {
        private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
        private readonly TaskCompletionSource<Exception> tcsProcessWait = new();
        private readonly TaskCompletionSource contentReadyTcs = new();
        private bool IsContentReady => contentReadyTcs.Task.IsCompleted;
        private readonly Process process;
        private static int globalCount;
        private readonly int uniqueId;
        private int currentVolume = 0;
        private bool isInitialized;
        private bool isMuted;

        public event EventHandler Exited;
        public event EventHandler Loaded;

        public bool IsLoaded { get; private set; } = false;

        public WallpaperType Category => Model.LivelyInfo.Type;

        public LibraryModel Model { get; }

        public IntPtr Handle { get; private set; }

        public IntPtr InputHandle { get; private set; }

        public int? Pid { get; private set; } = null;

        public DisplayMonitor Screen { get; set; }

        public string LivelyPropertyCopyPath { get; }

        public bool IsExited { get; private set; }

        public WebWebView2(string path,
            LibraryModel model,
            DisplayMonitor display,
            string debugPort,
            string livelyPropertyPath,
            string userDataDir,
            AppTheme theme,
            int volume,
            double? scale = null,
            string audioVisualizerId = null)
        {
            var filePath = ResolveFilePath(path, model);
            LivelyPropertyCopyPath = livelyPropertyPath;

            var cmdArgs = new StringBuilder();
            cmdArgs.Append(" --wallpaper-pause-media ");
            cmdArgs.Append(" --wallpaper-volume " + volume);
            cmdArgs.Append(scale != null ? " --wallpaper-scale " + JsonConvert.SerializeObject(scale.Value) : " ");
            cmdArgs.Append(" --wallpaper-url " + "\"" + filePath + "\"");
            cmdArgs.Append(" --wallpaper-color-scheme " + theme + " ");
            cmdArgs.Append(" --wallpaper-user-data " + "\"" + userDataDir + "\"");
            cmdArgs.Append(" --wallpaper-display " + "\"" + display.DeviceId + "\"");
            cmdArgs.Append(" --wallpaper-property " + "\"" + LivelyPropertyCopyPath + "\"");
            cmdArgs.Append(" --wallpaper-geometry " + display.Bounds.Width + "x" + display.Bounds.Height);
            // --audio false Issue: https://github.com/commandlineparser/commandline/issues/702
            cmdArgs.Append(model.LivelyInfo.Type == WallpaperType.webaudio ? " --wallpaper-audio true" : " ");
            cmdArgs.Append(!string.IsNullOrEmpty(audioVisualizerId) ? $" --wallpaper-audio-id \"{audioVisualizerId}\"" : " ");
            cmdArgs.Append(!string.IsNullOrWhiteSpace(debugPort) ? " --wallpaper-debug " + debugPort : " ");
            cmdArgs.Append(model.LivelyInfo.Type.IsOnlineWallpaper() ? " --wallpaper-type online" : " --wallpaper-type local");
            if (TryParseUserCommandArgs(model.LivelyInfo.Arguments, out string parsedArgs))
                cmdArgs.Append(" " + parsedArgs);

            this.process = new Process
            {
                EnableRaisingEvents = true,
                StartInfo = new ProcessStartInfo
                {
                    Arguments = cmdArgs.ToString(),
                    FileName = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Constants.PlayerPartialPaths.WebView2Path),
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = false,
                    UseShellExecute = false,
                    StandardInputEncoding = Encoding.UTF8,
                    //StandardOutputEncoding = Encoding.UTF8,
                    WorkingDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Constants.PlayerPartialPaths.WebView2Dir)
                },
            };
            this.Model = model;
            this.Screen = display;

            //for logging purpose
            uniqueId = globalCount++;
        }

        public void Close()
        {
            if (IsExited)
                return;

            SendMessage(new BorealisCloseCmd());
        }

        public void Pause()
        {
            if (!IsContentReady)
                return;

            SendMessage(new BorealisSuspendCmd()); //"{\"Type\":7}"
        }

        public void Play()
        {
            if (!IsContentReady)
                return;

            SendMessage(new BorealisResumeCmd()); //"{\"Type\":8}"
        }

        private void SendMessage(string msg)
        {
            if (IsExited)
                return;

            try
            {
                // Setting process StandardInputEncoding to UTF8.
                process?.StandardInput.WriteLine(msg);
                // Or convert message to UTF8.
                //byte[] bytes = Encoding.UTF8.GetBytes(msg);
                //Proc.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
            }
            catch (Exception e)
            {
                Logger.Error($"Stdin write fail: {e.Message}");
            }
        }

        public void SendMessage(IpcMessage obj)
        {
            SendMessage(JsonConvert.SerializeObject(obj));
        }

        public void SetVolume(int volume)
        {
            currentVolume = volume;

            if (!isMuted)
                SendMessage(new BorealisVolumeCmd() { Volume = volume });
        }

        public void SetMute(bool mute)
        {
            isMuted = mute;
            // WebView2 does not have volume control, only IsMuted property, so we use that to set volume internally.
            // Ref: https://github.com/MicrosoftEdge/WebView2Feedback/issues/41
            if (isMuted)
                SendMessage(new BorealisVolumeCmd() { Volume = 0 });
            else
                SendMessage(new BorealisVolumeCmd { Volume = currentVolume });
        }

        public async Task ShowAsync()
        {
            if (process is null)
                return;

            try
            {
                process.Exited += Proc_Exited;
                process.OutputDataReceived += Proc_OutputDataReceived;
                process.Start();
                Pid = process.Id;
                process.BeginOutputReadLine();

                await tcsProcessWait.Task;
                if (tcsProcessWait.Task.Result is not null)
                    throw tcsProcessWait.Task.Result;
            }
            catch (Exception)
            {
                Terminate();

                throw;
            }
        }

        private void Proc_Exited(object sender, EventArgs e)
        {
            Logger.Info($"Wv2{uniqueId}: Process exited with exit code: {process?.ExitCode}");
            if (!isInitialized)
            {
                // 2 = ERROR_FILE_NOT_FOUND
                // 87 = ERROR_INVALID_PARAMETER
                // Ref: <https://learn.microsoft.com/en-us/windows/win32/debug/system-error-codes--0-499->
                if (process is not null && process.ExitCode == 2)
                    tcsProcessWait.TrySetResult(new WallpaperWebView2NotFoundException());
                else if (process is not null && process.ExitCode == 87)
                    tcsProcessWait.TrySetResult(new WallpaperPluginException("Error initializing. Unknown options are passed."));
                else
                    tcsProcessWait.TrySetResult(new InvalidOperationException(Properties.Resources.LivelyExceptionGeneral));
            }
            process.OutputDataReceived -= Proc_OutputDataReceived;
            process?.Dispose();
            IsExited = true;
            Exited?.Invoke(this, EventArgs.Empty);
        }

        private async void Proc_OutputDataReceived(object sender, DataReceivedEventArgs e)
        {
            //When the redirected stream is closed, a null line is sent to the event handler.
            if (!string.IsNullOrEmpty(e.Data))
            {
                IpcMessage obj = null;
                try
                {
                    obj = JsonConvert.DeserializeObject<IpcMessage>(e.Data, new JsonSerializerSettings() { Converters = { new IpcMessageConverter() } });
                }
                catch (Exception ex)
                {
                    Logger.Error($"Wv2{uniqueId}: Ipc parse error: {e.Data}.\n\nException: {ex.Message}");
                }

                if (obj is null)
                    return;

                // Log message
                switch (obj.Type)
                {
                    case MessageType.msg_console:
                        var msg = obj as BorealisMessageConsole;
                        switch (msg.Category)
                        {
                            case ConsoleMessageType.log:
                                Logger.Info($"Wv2{uniqueId}: {msg.Message}");
                                break;
                            case ConsoleMessageType.error:
                                Logger.Error($"Wv2{uniqueId}: {msg.Message}");
                                break;
                            case ConsoleMessageType.console:
                                Logger.Info($"Wv2{uniqueId}: {msg.Message}");
                                break;
                        }
                        break;
                    default:
                        Logger.Info($"Wv2{uniqueId}: {e.Data}");
                        break;
                }

                // Process message
                switch (obj.Type)
                {
                    case MessageType.msg_hwnd:
                        if (!isInitialized)
                        {
                            Exception error = null;
                            try
                            {
                                //CefBrowserWindow
                                var handle = new IntPtr(((BorealisMessageHwnd)obj).Hwnd);
                                //WindowsForms10.Window.8.app.0.141b42a_r9_ad1
                                var chrome_WidgetWin_0 = NativeMethods.FindWindowEx(handle, IntPtr.Zero, "Chrome_WidgetWin_0", null);
                                if (!chrome_WidgetWin_0.Equals(IntPtr.Zero))
                                {
                                    this.InputHandle = NativeMethods.FindWindowEx(chrome_WidgetWin_0, IntPtr.Zero, "Chrome_WidgetWin_1", null);
                                }
                                Handle = process.GetProcessWindow(true);

                                if (IntPtr.Equals(Handle, IntPtr.Zero) || IntPtr.Equals(InputHandle, IntPtr.Zero))
                                    throw new Exception("Browser input/window handle NULL.");

                                // We are doing this player side.
                                // WindowUtil.RemoveWindowFromTaskbar(Handle);
                            }
                            catch (Exception ie)
                            {
                                error = ie;
                            }
                            finally
                            {
                                isInitialized = true;
                                tcsProcessWait.TrySetResult(error);
                            }
                        }
                        break;
                    case MessageType.msg_wploaded:
                        if (!IsLoaded)
                        {
                            IsLoaded = true;
                            Loaded?.Invoke(this, EventArgs.Empty);

                            // Wait before pausing or other internal fn since some pages can have transition.
                            await Task.Delay(1000);
                            if (!IsExited)
                                contentReadyTcs.TrySetResult();
                            else
                                contentReadyTcs.TrySetException(new InvalidOperationException("Process exited."));
                        }
                        break;
                }
            }
        }

        public void Terminate()
        {
            if (IsExited)
                return;

            try
            {
                process.Kill();
            }
            catch { }
        }

        public void SetPlaybackPos(float pos, PlaybackPosType type)
        {
            if (pos == 0 && type != PlaybackPosType.relativePercent)
            {
                SendMessage(new BorealisReloadCmd());
            }
        }

        public async Task ScreenCapture(string filePath)
        {
            await WaitForContentReadyAsync(TimeSpan.FromSeconds(5));

            if (IsExited)
                throw new InvalidOperationException("Process exited unexpectedly.");

            var tcs = new TaskCompletionSource();
            void LocalOutputDataReceived(object sender, DataReceivedEventArgs e)
            {
                if (string.IsNullOrEmpty(e.Data))
                {
                    tcs.TrySetException(new InvalidOperationException("Process exited unexpectedly."));
                }
                else
                {
                    IpcMessage obj = null;
                    try
                    {
                        obj = JsonConvert.DeserializeObject<IpcMessage>(e.Data, new JsonSerializerSettings() { Converters = { new IpcMessageConverter() } });
                    }
                    catch
                    {
                        return;
                    }

                    if (obj?.Type == MessageType.msg_screenshot)
                    {
                        var msg = (BorealisMessageScreenshot)obj;
                        if (msg.FileName == Path.GetFileName(filePath))
                        {
                            if (msg.Success)
                                tcs.TrySetResult();
                            else
                                tcs.TrySetException(new InvalidOperationException($"Failed to take screenshot."));
                        }
                    }
                }
            }
            process.OutputDataReceived += LocalOutputDataReceived;

            try
            {
                Logger.Info($"Wv2{uniqueId}: Taking screenshot: {filePath}");
                SendMessage(new BorealisScreenshotCmd()
                {
                    FilePath = Path.GetExtension(filePath) != ".jpg" ? filePath + ".jpg" : filePath,
                    Format = ScreenshotFormat.jpeg,
                    Delay = 0 //unused
                });

                // Timeout
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                using (cts.Token.Register(() => tcs.TrySetException(new TimeoutException($"Screenshot timed out."))))
                    await tcs.Task;
            }
            finally
            {
                if (!IsExited)
                    process.OutputDataReceived -= LocalOutputDataReceived;
            }
        }

        public void Dispose()
        {
            // Process object is disposed in Exit event.
            Terminate();
        }

        private async Task WaitForContentReadyAsync(TimeSpan timeout)
        {
            using var cts = new CancellationTokenSource(timeout);
            await contentReadyTcs.Task.WaitAsync(cts.Token);
        }

        private static string ResolveFilePath(string path, LibraryModel model)
        {
            var filePath = path;
            if (PackageUtil.IsRunningAsPackaged)
            {
                try
                {
                    if (!model.LivelyInfo.Type.IsOnlineWallpaper())
                        filePath = PackageUtil.ValidateAndResolvePath(path);
                }
                catch (Exception ex)
                {
                    Logger.Error(ex);
                }
            }

            return filePath;
        }

        /// <summary>
        /// Backward compatibility, appends --wallpaper- to arguments if required while preserving quoted values.
        /// </summary>
        private static bool TryParseUserCommandArgs(string args, out string result)
        {
            if (string.IsNullOrWhiteSpace(args))
            {
                result = null;
                return false;
            }

            var tokens = new System.Collections.Generic.List<string>();
            var current = new StringBuilder();
            bool inQuotes = false;

            foreach (char c in args)
            {
                if (c == '"')
                {
                    inQuotes = !inQuotes;
                    current.Append(c);
                }
                else if (char.IsWhiteSpace(c) && !inQuotes)
                {
                    if (current.Length > 0)
                    {
                        tokens.Add(current.ToString());
                        current.Clear();
                    }
                }
                else
                {
                    current.Append(c);
                }
            }
            if (current.Length > 0)
                tokens.Add(current.ToString());

            if (tokens.Count == 0)
            {
                result = null;
                return false;
            }

            for (int i = 0; i < tokens.Count; i++)
            {
                var token = tokens[i];
                if (token.StartsWith("--") && !token.StartsWith("--wallpaper-", StringComparison.OrdinalIgnoreCase))
                {
                    tokens[i] = string.Concat("--wallpaper-", token.AsSpan(2));
                }
            }
            result = string.Join(" ", tokens);
            return true;
        }
    }
}
