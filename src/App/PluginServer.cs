using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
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
        private const int WriteTimeoutMs = 5000;

        private readonly Func<string> describe;
        private readonly Action<PluginCommand, int> run;
        private readonly List<Client> clients = new List<Client>();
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
            foreach (Client client in clients.ToArray()) Send(client, state);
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
                        Client client = new Client(waiting);
                        waiting = null;
                        if (disposed)
                        {
                            client.Pipe.Dispose();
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

        private async void Serve(Client client)
        {
            lastSent = describe();
            Send(client, lastSent);
            byte[] buffer = new byte[256];
            StringBuilder line = new StringBuilder();
            try
            {
                int length;
                while ((length = await client.Pipe.ReadAsync(buffer, 0, buffer.Length)) > 0)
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
            catch (OperationCanceledException) { }
            finally
            {
                // Also where a client that says anything unexpected ends up.
                clients.Remove(client);
                client.Pipe.Dispose();
            }
        }

        /// <summary>
        /// Writes one message at a time. While a plugin is still reading, only the newest state waits for it, and
        /// one that has stopped reading is disconnected.
        /// </summary>
        private static async void Send(Client client, string message)
        {
            client.Next = message;
            if (client.IsWriting) return;
            client.IsWriting = true;
            try
            {
                while (client.Next != null)
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(client.Next);
                    client.Next = null;
                    using (CancellationTokenSource timeout = new CancellationTokenSource(WriteTimeoutMs))
                    using (timeout.Token.Register(client.Pipe.Dispose))
                    {
                        await client.Pipe.WriteAsync(bytes, 0, bytes.Length);
                    }
                }
            }
            catch (IOException) { }
            catch (InvalidOperationException) { }
            catch (OperationCanceledException) { }
            finally
            {
                client.IsWriting = false;
            }
        }

        public void Dispose()
        {
            disposed = true;
            if (waiting != null) waiting.Dispose();
            foreach (Client client in clients.ToArray()) client.Pipe.Dispose();
        }

        private sealed class Client
        {
            public readonly NamedPipeServerStream Pipe;

            /// <summary>The state to send after the current write, or null.</summary>
            public string Next;

            public bool IsWriting;

            public Client(NamedPipeServerStream pipe)
            {
                Pipe = pipe;
            }
        }
    }
}
