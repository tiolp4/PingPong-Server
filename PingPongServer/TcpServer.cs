using System;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using System.Threading;
using PingPongServer.Core;

namespace PingPongServer.Network
{
    public class TcpServer
    {
        private readonly TcpListener _listener;
        private readonly CancellationTokenSource _cts = new();
        private readonly ConcurrentDictionary<int, ClientHandler> _clients = new();
        private int _nextClientId = 1;

        public Action<ClientHandler> OnClientConnected { get; set; }

        public TcpServer(IPAddress ip, int port)
        {
            _listener = new TcpListener(ip, port);
        }

        public void Start()
        {
            _listener.Start();
            Console.WriteLine($"Server listening on {_listener.LocalEndpoint}");
            Task.Run(AcceptLoopAsync);
        }

        public void Stop()
        {
            _cts.Cancel();
            _listener.Stop();
            foreach (var c in _clients.Values) c.Dispose();
        }

        private async Task AcceptLoopAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                try
                {
                    var tcp = await _listener.AcceptTcpClientAsync();
                    tcp.NoDelay = true;
                    int id = Interlocked.Increment(ref _nextClientId);
                    var client = new ClientHandler(id, tcp);
                    _clients.TryAdd(id, client);
                    Console.WriteLine($"Client #{id} connected from {tcp.Client.RemoteEndPoint}");
                    OnClientConnected?.Invoke(client);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"AcceptLoop error: {ex.Message}");
                    await Task.Delay(100);
                }
            }
        }

        public ClientHandler[] GetClients()
        {
            return _clients.Values.ToArray();
        }

        public void RemoveClient(int clientId)
        {
            if (_clients.TryRemove(clientId, out var c))
            {
                c.Dispose();
                Console.WriteLine($"Client #{clientId} removed");
            }
        }
    }
}
