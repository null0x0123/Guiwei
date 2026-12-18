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

    internal static class RestoreCommand
    {
        internal static bool Parse(string[] args, out bool instant)
        {
            instant = false;
            if (args == null || args.Length < 1 || args.Length > 2) return false;
            if (!string.Equals(args[0], "restore", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(args[0], "--restore", StringComparison.OrdinalIgnoreCase)) return false;
            instant = args.Length == 2;
            return !instant || string.Equals(args[1], "--instant", StringComparison.OrdinalIgnoreCase);
        }

        internal static async Task<int> Execute(Controller controller, bool instant, bool exiting)
        {
            if (exiting || controller.IsBusy) return 5;
            try
            {
                await controller.RestoreAsync(instant);
                return 0;
            }
            catch (Exception ex)
            {
                controller.Status = ex.Message;
                return ex is NoStandardException ? 4 : 1;
            }
            finally { controller.NotifyChanged(); }
        }

        internal static int Run(string name, bool instant)
        {
            try
            {
                bool owner;
                using (var mutex = new Mutex(true, name, out owner))
                {
                    if (!owner) return RestoreChannel.Send(name, instant);
                    // No resident instance. Do one operation, without hooks, sampling or a window.
                    try { return Execute(new Controller(true), instant, false).GetAwaiter().GetResult(); }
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
        private readonly Func<bool,Task<int>> run;
        private readonly object gate = new object();
        private NamedPipeServerStream listener;
        private bool stopped;

        private static string ChannelName(string key) { return key.Replace('\\','_') + "_Restore18"; }
        internal RestoreChannel(string key, Dispatcher dispatcher, Func<bool,Task<int>> action)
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
                    if (request[0] != 1 && request[0] != 2) return;
                    Task<int> pending = await ui.InvokeAsync<Task<int>>(() => run(request[0] == 2)).Task.ConfigureAwait(false);
                    int code = await pending.ConfigureAwait(false);
                    pipe.WriteByte((byte)code);
                }
                catch (Exception) { /* Client closed, channel unavailable, or shutting down. Never replay a write. */ }
            }
        }

        internal static int Send(string key, bool instant)
        {
            try
            {
                using (var pipe = new NamedPipeClientStream(".",ChannelName(key),PipeDirection.InOut,
                    PipeOptions.Asynchronous,TokenImpersonationLevel.Identification))
                {
                    pipe.Connect(4000);
                    pipe.WriteByte((byte)(instant ? 2 : 1));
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
