using System;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Guiwei
{
    internal sealed class NoStandardException : InvalidOperationException
    {
        public NoStandardException() : base("当前屏幕组合尚未保存标准布局，请先保存当前布局。") {}
    }

    internal sealed class UndoUnavailableException : InvalidOperationException
    {
        internal readonly bool DifferentScreens;
        internal UndoUnavailableException(bool different = false)
            : base(different ? "撤销备份属于另一组显示器。请切回原组合后再撤销。" : "没有可撤销的复原记录。")
        {
            DifferentScreens = different;
        }
    }

    // Values 1 and 2 are also understood by 1.8. Unknown operations must never fall through to restore.
    internal enum LayoutCommand : byte { Restore=1, Instant=2, Undo=3, UndoInstant=4, Save=5, SaveProfile=6, SaveGlobal=7 }

    internal static class RestoreCommand
    {
        internal static bool Parse(string[] args, out LayoutCommand command)
        {
            command = 0;
            if (args == null || args.Length < 1 || args.Length > 2) return false;
            bool hasOption = args.Length == 2;
            string extra = hasOption ? args[1] : null;
            bool extraInstant = hasOption && (string.Equals(extra, "--instant", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extra, "-i", StringComparison.OrdinalIgnoreCase));
            switch ((args[0] ?? "").ToLowerInvariant())
            {
                case "save": case "--save": case "-s":
                    if (!hasOption) command = LayoutCommand.Save;
                    else if (string.Equals(extra, "--profile", StringComparison.OrdinalIgnoreCase)) command = LayoutCommand.SaveProfile;
                    else if (string.Equals(extra, "--global", StringComparison.OrdinalIgnoreCase)) command = LayoutCommand.SaveGlobal;
                    else return false;
                    return true;
                case "restore": case "--restore":
                    if (hasOption && !extraInstant) return false;
                    command = hasOption ? LayoutCommand.Instant : LayoutCommand.Restore;
                    return true;
                case "undo": case "--undo": case "-z":
                    if (hasOption && !extraInstant) return false;
                    command = hasOption ? LayoutCommand.UndoInstant : LayoutCommand.Undo;
                    return true;
                default: return false;
            }
        }

        internal static async Task<int> Execute(Controller controller, LayoutCommand command, bool exiting)
        {
            if (exiting || controller.IsBusy) return 5;
            try
            {
                switch (command)
                {
                    case LayoutCommand.Save:
                        controller.SaveCurrent();
                        break;
                    case LayoutCommand.SaveProfile:
                        controller.SaveProfile();
                        break;
                    case LayoutCommand.SaveGlobal:
                        controller.SaveGlobal();
                        break;
                    case LayoutCommand.Restore: case LayoutCommand.Instant:
                        await controller.RestoreAsync(command == LayoutCommand.Instant);
                        break;
                    case LayoutCommand.Undo: case LayoutCommand.UndoInstant:
                        await controller.UndoAsync(command == LayoutCommand.UndoInstant);
                        break;
                    default: return 2;
                }
                return 0;
            }
            catch (Exception ex)
            {
                controller.Status = ex.Message;
                var undo = ex as UndoUnavailableException;
                if (undo != null) return undo.DifferentScreens ? 8 : 7;
                return ex is NoStandardException ? 4 : 1;
            }
            finally { controller.NotifyChanged(); }
        }

        internal static int Run(string name, LayoutCommand command)
        {
            try
            {
                bool owner;
                using (var mutex = new Mutex(true, name, out owner))
                {
                    if (!owner) return RestoreChannel.Send(name, command);
                    // No resident instance. Do one operation, without hooks, sampling or a window.
                    try { return Execute(new Controller(true), command, false).GetAwaiter().GetResult(); }
                    finally { mutex.ReleaseMutex(); }
                }
            }
            catch (Exception) { return 1; }
        }
    }

    // A single byte per request, scoped to the same user/session as the app mutex.
    // Never pass a command line, paths or desktop contents through the channel.
    internal sealed class RestoreChannel : IDisposable
    {
        private readonly string name;
        private readonly Dispatcher ui;
        private readonly Func<LayoutCommand,Task<int>> run;
        private readonly object gate = new object();
        private NamedPipeServerStream listener;
        private bool stopped;

        private static string ChannelName(string key) { return key.Replace('\\','_') + "_Restore18"; }
        internal RestoreChannel(string key, Dispatcher dispatcher, Func<LayoutCommand,Task<int>> action)
        {
            name = ChannelName(key);
            ui = dispatcher;
            run = action;
            Listen();
        }

        private void Listen()
        {
            lock (gate)
            {
                if (stopped) return;
                var security = new PipeSecurity();
                using (var user = WindowsIdentity.GetCurrent())
                    security.AddAccessRule(new PipeAccessRule(user.User, PipeAccessRights.FullControl, AccessControlType.Allow));
                security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null),
                    PipeAccessRights.FullControl, AccessControlType.Deny));
                listener = new NamedPipeServerStream(name, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 128, 128, security);
                listener.BeginWaitForConnection(Connected, listener);
            }
        }

        private async void Connected(IAsyncResult result)
        {
            using (var pipe = (NamedPipeServerStream)result.AsyncState)
            {
                try
                {
                    pipe.EndWaitForConnection(result);
                    lock (gate)
                    {
                        if (stopped) return;
                        listener = null;
                    }
                    Listen();
                    var request = new byte[1];
                    using (var timeout = new Timer(delegate { try { pipe.Dispose(); } catch {} }, null, 3000, Timeout.Infinite))
                    {
                        if (await pipe.ReadAsync(request,0,1).ConfigureAwait(false) != 1) return;
                    }
                    if (request[0] < 1 || request[0] > (byte)LayoutCommand.SaveGlobal) return;
                    Task<int> pending = await ui.InvokeAsync<Task<int>>(() => run((LayoutCommand)request[0])).Task.ConfigureAwait(false);
                    int code = await pending.ConfigureAwait(false);
                    pipe.WriteByte((byte)code);
                }
                catch (Exception) { /* Client closed, channel unavailable, or shutting down. Never replay a write. */ }
            }
        }

        internal static int Send(string key, LayoutCommand command)
        {
            try
            {
                using (var pipe = new NamedPipeClientStream(".",ChannelName(key),PipeDirection.InOut,
                    PipeOptions.Asynchronous,TokenImpersonationLevel.Identification))
                {
                    pipe.Connect(4000);
                    pipe.WriteByte((byte)command);
                    var reply = new byte[1];
                    var read = pipe.ReadAsync(reply,0,1);
                    return read.Wait(30000) && read.Result == 1 ? reply[0] : 6;
                }
            }
            catch (Exception) { return 6; }
        }

        public void Dispose()
        {
            lock (gate)
            {
                stopped = true;
                if (listener != null) listener.Dispose();
            }
        }
    }
}
