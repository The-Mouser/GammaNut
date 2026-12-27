using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using GammaNut.Core;

namespace GammaNut.App
{
    /// <summary>
    /// The local door for the stream deck plugin: a named pipe that only this Windows user can open, and only
    /// from this PC. There is no network port. All of it runs on the window's thread, so it can use the state
    /// without locks.
    /// </summary>
    internal sealed class PluginServer : IDisposable
    {
        private const int MaxClients = 4;
        private const int RetryDelayMs = 5000;

        private readonly Func<string> describe;
        private readonly Action<PluginCommand, int> run;
        private readonly List<NamedPipeServerStream> clients = new List<NamedPipeServerStream>();
        private NamedPipeServerStream waiting;
        private string lastSent = "";
        private bool disposed;

        public PluginServer(Func<string> describe, Action<PluginCommand, int> run)
        {
            this.describe = describe;
            this.run = run;
            Accept();
        }

        private static string PipeName
        {
            get { return "GammaNut-" + Environment.UserName.ToLowerInvariant(); }
        }

        /// <summary>Tells every connected plugin about a change. Does nothing when nothing changed.</summary>
        public void Publish()
        {
            if (clients.Count == 0) return;
            string state = describe();
            if (state == lastSent) return;
            lastSent = state;
            foreach (NamedPipeServerStream client in clients.ToArray()) Send(client, state);
        }

        private async void Accept()
        {
            while (!disposed)
            {
                try
                {
                    if (clients.Count < MaxClients)
                    {
                        waiting = Open();
                        await Task.Factory.FromAsync(waiting.BeginWaitForConnection, waiting.EndWaitForConnection, null);
                        NamedPipeServerStream client = waiting;
                        waiting = null;
                        if (disposed)
                        {
                            client.Dispose();
                            return;
                        }
                        clients.Add(client);
                        Serve(client);
                        continue;
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (ObjectDisposedException) { return; }
                // All places are taken, or another program holds the name. Look again later.
                await Task.Delay(RetryDelayMs);
            }
        }

        private static NamedPipeServerStream Open()
        {
            PipeSecurity security = new PipeSecurity();
            security.AddAccessRule(new PipeAccessRule(
                new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
            using (WindowsIdentity user = WindowsIdentity.GetCurrent())
            {
                security.AddAccessRule(new PipeAccessRule(user.User, PipeAccessRights.FullControl, AccessControlType.Allow));
            }
            return new NamedPipeServerStream(PipeName, PipeDirection.InOut, MaxClients,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, security);
        }

        private async void Serve(NamedPipeServerStream client)
        {
            lastSent = describe();
            Send(client, lastSent);
            byte[] buffer = new byte[256];
            StringBuilder line = new StringBuilder();
            try
            {
                int length;
                while ((length = await client.ReadAsync(buffer, 0, buffer.Length)) > 0)
                {
                    for (int i = 0; i < length; i++)
                    {
                        if (buffer[i] != '\n')
                        {
                            line.Append((char)buffer[i]);
                            if (line.Length > PluginProtocol.MaxLineLength) return;
                            continue;
                        }
                        PluginCommand command;
                        int slot;
                        if (!PluginProtocol.TryRead(line.ToString(), out command, out slot)) return;
                        line.Clear();
                        run(command, slot);
                    }
                }
            }
            catch (IOException) { }
            catch (ObjectDisposedException) { }
            finally
            {
                // Also where a client that says anything unexpected ends up.
                clients.Remove(client);
                client.Dispose();
            }
        }

        private static async void Send(NamedPipeServerStream client, string message)
        {
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(message);
                await client.WriteAsync(bytes, 0, bytes.Length);
            }
            catch (IOException) { }
            catch (InvalidOperationException) { }
        }

        public void Dispose()
        {
            disposed = true;
            if (waiting != null) waiting.Dispose();
            foreach (NamedPipeServerStream client in clients.ToArray()) client.Dispose();
        }
    }
}
