using System;
using System.Text.Json.Serialization;

namespace PingPongServer.Core
{
    public class Vec3
    {
        public float x { get; set; }
        public float y { get; set; }
        public float z { get; set; }

        public Vec3() { }
        public Vec3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
    }

    public class InputMessage
    {
        public string type { get; set; } = "input";
        public int playerId { get; set; }   // 0 or 1
        public float paddleX { get; set; }  // target paddle X position (-tableHalfWidth..tableHalfWidth)
    }

    public class JoinMessage
    {
        public string type { get; set; } = "join";
        public string name { get; set; }
    }

    public class GameState
    {
        public string type { get; set; } = "state";
        public long timestamp { get; set; } // Unix ms
        public Vec3 ball { get; set; }
        public Vec3 ballVel { get; set; }
        public PaddleDto[] paddles { get; set; }
        public int[] scores { get; set; }
    }

    public class PaddleDto
    {
        public float x { get; set; }
    }
}
