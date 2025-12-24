using System;
using System.Threading;
using System.Threading.Tasks;
using PingPongServer.Core;
using PingPongServer.Network;
using System.Numerics;

namespace PingPongServer.GameLogic
{
    // Основной класс сервера: принимает ввод от клиентов, обновляет состояние и рассылает GameState
    public class GameServer
    {
        private readonly TcpServer _tcpServer;
        private readonly int _tickRate;
        private readonly int _maxPlayers = 2;

        // game state
        private Vec3 _ballPos;
        private Vec3 _ballVel;
        private float[] _paddleX = new float[2]; // x positions for player0 and player1
        private int[] _scores = new int[2];
        private bool[] _ballHitPaddle = new bool[2]; // track if ball already hit paddle this pass
        private readonly object _lock = new();
        private ClientHandler[] _players = new ClientHandler[2];
        private CancellationTokenSource _cts = new();
        private bool _roundStarted = false;

        private float _ballSpeedBase = 1.4f;

        public GameServer(string ip, int port, int tickRate = 60)
        {
            _tcpServer = new TcpServer(System.Net.IPAddress.Parse(ip), port);
            _tcpServer.OnClientConnected = OnClientConnected;
            _tickRate = tickRate;
            ResetRound();
        }

        public void Start()
        {
            _tcpServer.Start();
            Task.Run(GameLoop);
        }

        public void Stop()
        {
            _cts.Cancel();
            _tcpServer.Stop();
        }

        private void OnClientConnected(ClientHandler client)
        {
            client.OnInputReceived = HandleInput;
            client.OnDisconnected = OnClientDisconnected;

            lock (_lock)
            {
                // assign player slot
                for (int i = 0; i < _maxPlayers; i++)
                {
                    if (_players[i] == null)
                    {
                        _players[i] = client;
                        Console.WriteLine($"Assigned client {client.Id} to player slot {i}");
                        // Send initial info (playerId)
                        var info = new { type = "welcome", playerId = i };
                        _ = client.SendAsync(info);
                        return;
                    }
                }
            }

            // if full, tell them and close
            _ = client.SendAsync(new { type = "full" });
            client.Dispose();
        }

        private void OnClientDisconnected(ClientHandler client)
        {
            lock (_lock)
            {
                for (int i = 0; i < _players.Length; i++)
                    if (_players[i] == client) _players[i] = null;

                // reset scores and round when a player leaves
                _scores[0] = _scores[1] = 0;
                ResetRound();
            }
        }

        private void HandleInput(InputMessage input, ClientHandler client)
        {
            // apply input message (paddle X requested position)
            lock (_lock)
            {
                // find which player this is
                int idx = Array.IndexOf(_players, client);
                if (idx >= 0 && idx < _paddleX.Length)
                {
                    // clamp within table
                    float half = Physics.TableHalfWidth - Physics.PaddleHalfWidth;
                    _paddleX[idx] = MathF.Max(-half, MathF.Min(half, input.paddleX));
                }
            }
        }

        private void ResetRound()
        {
            lock (_lock)
            {
                _ballPos = new Vec3(0, 0.05f, 0);
                var rnd = new Random();
                // initial random direction towards random player
                float ang = (float)(rnd.NextDouble() * Math.PI * 2.0);
                _ballVel = new Vec3(MathF.Cos(ang), 0, MathF.Sin(ang));
                // normalize and scale
                Normalize(ref _ballVel);
                _ballVel.x *= _ballSpeedBase;
                _ballVel.z *= _ballSpeedBase;
                // reset paddles
                _paddleX[0] = 0;
                _paddleX[1] = 0;
            }
        }

        private void Normalize(ref Vec3 v)
        {
            float len = MathF.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z);
            if (len > 0)
            {
                v.x /= len; v.y /= len; v.z /= len;
            }
        }

        private async Task GameLoop()
        {
            var tickInterval = TimeSpan.FromMilliseconds(1000.0 / _tickRate);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            long prev = sw.ElapsedMilliseconds;

            while (!_cts.IsCancellationRequested)
            {
                long now = sw.ElapsedMilliseconds;
                float dt = (now - prev) / 1000f;
                if (dt <= 0) dt = 1f / _tickRate;
                prev = now;

                lock (_lock)
                {
                    if (_players[0] != null && _players[1] != null)
                    {
                        if (!_roundStarted)
                        {
                            ResetRound(); // запускаем мяч один раз
                            _roundStarted = true;
                        }

                        Step(dt);
                        BroadcastState(CreateGameState());
                    }
                    else
                    {
                        // не оба игрока
                        _roundStarted = false; // ждём следующего подключения
                        _ballPos = new Vec3(0, 0.05f, 0);
                        _ballVel = new Vec3(0, 0, 0);
                    }
                }

                await Task.Delay(tickInterval);
            }
        }


        private void Step(float dt)
        {
            lock (_lock)
            {
                // интеграция позиции мяча
                _ballPos.x += _ballVel.x * dt;
                _ballPos.z += _ballVel.z * dt;

                // проверка столкновений со стенами по X
                Physics.CheckWallCollision(ref _ballPos, ref _ballVel);

                // paddle collisions
                for (int i = 0; i < 2; i++)
                {
                    if (Physics.CheckPaddleCollision(ref _ballPos, ref _ballVel, i, _paddleX[i], dt))
                    {
                        if (!_ballHitPaddle[i])
                        {
                            // ускоряем мяч только один раз за удар
                            MultiplyBallSpeed(1.05f);
                            _ballHitPaddle[i] = true;
                        }

                        // корректируем позицию мяча, чтобы он оказался снаружи ракетки
                        float paddleZ = i == 0 ? -Physics.PaddleZOffset : Physics.PaddleZOffset;
                        _ballPos.z = paddleZ + MathF.Sign(_ballVel.z) * (Physics.BallRadius + 0.01f);
                    }
                    else
                    {
                        // сбрасываем флаг удара, когда мяч уходит от ракетки
                        _ballHitPaddle[i] = false;
                    }
                }

                // проверка на гол
                if (_ballPos.z < -(Physics.TableHalfLength + 0.3f))
                {
                    // игрок 1 забивает
                    _scores[1]++;
                    Console.WriteLine($"Score: {_scores[0]} - {_scores[1]}");
                    ResetRound();
                    return; // выходим, чтобы не применять velocity correction после сброса
                }
                else if (_ballPos.z > (Physics.TableHalfLength + 0.3f))
                {
                    // игрок 0 забивает
                    _scores[0]++;
                    Console.WriteLine($"Score: {_scores[0]} - {_scores[1]}");
                    ResetRound();
                    return;
                }

                // сохраняем минимальную скорость мяча
                float speed = MathF.Sqrt(_ballVel.x * _ballVel.x + _ballVel.z * _ballVel.z);
                if (speed < _ballSpeedBase)
                {
                    float factor = _ballSpeedBase / speed;
                    _ballVel.x *= factor;
                    _ballVel.z *= factor;
                }
            }
        }


        private void MultiplyBallSpeed(float f)
        {
            lock (_lock)
            {
                _ballVel.x *= f; _ballVel.z *= f;
                // cap
                float max = 6f;
                float mag = MathF.Sqrt(_ballVel.x * _ballVel.x + _ballVel.z * _ballVel.z);
                if (mag > max)
                {
                    _ballVel.x = (_ballVel.x / mag) * max;
                    _ballVel.z = (_ballVel.z / mag) * max;
                }
            }
        }

        private GameState CreateGameState()
        {
            lock (_lock)
            {
                return new GameState
                {
                    timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    ball = new Vec3(_ballPos.x, _ballPos.y, _ballPos.z),
                    ballVel = new Vec3(_ballVel.x, _ballVel.y, _ballVel.z),
                    paddles = new PaddleDto[] {
                        new PaddleDto { x = _paddleX[0] },
                        new PaddleDto { x = _paddleX[1] }
                    },
                    scores = new int[] { _scores[0], _scores[1] }
                };
            }
        }

        private void BroadcastState(GameState state)
        {
            var clients = _tcpServer.GetClients();
            foreach (var c in clients)
            {
                _ = c.SendAsync(state); // fire-and-forget
            }
        }
    }
}
