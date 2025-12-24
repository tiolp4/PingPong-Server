using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Buffers;
using System.Text.Json;
using PingPongServer.Core;

namespace PingPongServer.Network
{
    // Управляет отдельным подключением: чтение входящих сообщений и отправка сообщений
    public class ClientHandler : IDisposable
    {
        public int Id { get; }
        private readonly TcpClient _tcp;
        private readonly NetworkStream _stream;
        private readonly CancellationTokenSource _cts = new();
        public Action<InputMessage, ClientHandler> OnInputReceived { get; set; }
        public Action<ClientHandler> OnDisconnected { get; set; }
        public bool IsDisposed { get; private set; } = false;

        public ClientHandler(int id, TcpClient tcp)
        {
            Id = id;
            _tcp = tcp;
            _stream = tcp.GetStream();
            Task.Run(ReceiveLoopAsync);
        }

        // Async receive loop with framed messages
        private async Task ReceiveLoopAsync()
        {
            try
            {
                var lenBuf = new byte[4];
                while (!_cts.IsCancellationRequested)
                {
                    // Read 4 bytes length
                    int read = 0;
                    while (read < 4)
                    {
                        int r = await _stream.ReadAsync(lenBuf, read, 4 - read, _cts.Token);
                        if (r == 0) throw new IOException("Disconnected");
                        read += r;
                    }
                    int len = BitConverter.ToInt32(lenBuf, 0);
                    if (len <= 0 || len > 1_000_000) throw new IOException("Invalid length");

                    var buf = new byte[len];
                    int received = 0;
                    while (received < len)
                    {
                        int r = await _stream.ReadAsync(buf, received, len - received, _cts.Token);
                        if (r == 0) throw new IOException("Disconnected");
                        received += r;
                    }

                    string json = Encoding.UTF8.GetString(buf);
                    try
                    {
                        using var doc = JsonDocument.Parse(json);
                        if (doc.RootElement.TryGetProperty("type", out var t))
                        {
                            string type = t.GetString();
                            if (type == "input")
                            {
                                var input = JsonSerializer.Deserialize<InputMessage>(json);
                                OnInputReceived?.Invoke(input, this);
                            }
                            else if (type == "join")
                            {
                                // For simplicity ignore
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Malformed JSON from client {Id}: {ex.Message}");
                    }
                }
            }
            catch (Exception)
            {
                // Disconnected
            }
            finally
            {
                OnDisconnected?.Invoke(this);
                Dispose();
            }
        }

        // Send JSON framed message
        public async Task SendAsync(object obj)
        {
            if (IsDisposed) return;
            string json = JsonSerializer.Serialize(obj);
            byte[] payload = Encoding.UTF8.GetBytes(json);
            byte[] len = BitConverter.GetBytes(payload.Length);
            try
            {
                await _stream.WriteAsync(len, 0, 4, _cts.Token);
                await _stream.WriteAsync(payload, 0, payload.Length, _cts.Token);
                await _stream.FlushAsync(_cts.Token);
            }
            catch
            {
                // ignore; receive loop will pick up disconnection
            }
        }

        public void Dispose()
        {
            if (IsDisposed) return;
            IsDisposed = true;
            try { _cts.Cancel(); } catch { }
            try { _stream.Close(); } catch { }
            try { _tcp.Close(); } catch { }
        }
    }
}
