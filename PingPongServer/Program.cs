using System;
using PingPongServer.GameLogic;

namespace PingPongServer
{
    class Program
    {
        // Configuration
        private const string IP = "127.0.0.1";
        private const int PORT = 5000;
        static void Main(string[] args)
        {
            Console.WriteLine("PingPongServer starting...");
            var server = new GameServer(IP, PORT, tickRate: 60);
            server.Start();
            Console.WriteLine($"Server started at {IP}:{PORT}. Press Enter to stop.");
            Console.ReadLine();
            server.Stop();
        }
    }
}
