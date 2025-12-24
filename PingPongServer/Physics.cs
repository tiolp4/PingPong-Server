using PingPongServer.Core;
using System;

namespace PingPongServer.GameLogic
{
    public static class Physics
    {
        public static float TableHalfWidth = 1.6f;
        public static float TableHalfLength = 2.4f;

        public static float PaddleHalfWidth = 0.25f;
        public static float PaddleZOffset = 2.2f;

        public static float BallRadius = 0.05f;

        // Gravity
        private static float Gravity = -9.8f; // units/sec^2
        private static float BounceFactor = 0.8f;

        // ================= Paddle collisions =================
        public static bool CheckPaddleCollision(ref Vec3 ballPos, ref Vec3 ballVel, int paddleIndex, float paddleX, float dt)
        {
            float paddleZ = paddleIndex == 0 ? -PaddleZOffset : PaddleZOffset;
            float prevZ = ballPos.z - ballVel.z * dt;

            if ((prevZ - BallRadius <= paddleZ && ballPos.z + BallRadius >= paddleZ) ||
                (prevZ + BallRadius >= paddleZ && ballPos.z - BallRadius <= paddleZ))
            {
                if (Math.Abs(ballPos.x - paddleX) <= (PaddleHalfWidth + BallRadius))
                {
                    ballVel.z = -ballVel.z;

                    float hitOffset = (ballPos.x - paddleX) / (PaddleHalfWidth + BallRadius);
                    ballVel.x += hitOffset * 0.7f;

                    float speed = MathF.Sqrt(ballVel.x * ballVel.x + ballVel.z * ballVel.z);
                    if (speed < 1.4f)
                    {
                        float factor = 1.4f / speed;
                        ballVel.x *= factor;
                        ballVel.z *= factor;
                    }

                    return true;
                }
            }
            return false;
        }

        // ================= Wall collisions =================
        public static void CheckWallCollision(ref Vec3 ballPos, ref Vec3 ballVel)
        {
            if (ballPos.x - BallRadius <= -TableHalfWidth)
            {
                ballPos.x = -TableHalfWidth + BallRadius;
                ballVel.x = -ballVel.x;
            }
            else if (ballPos.x + BallRadius >= TableHalfWidth)
            {
                ballPos.x = TableHalfWidth - BallRadius;
                ballVel.x = -ballVel.x;
            }
        }

        // ================= Gravity + Table collision =================
        public static void ApplyGravity(ref Vec3 ballPos, ref Vec3 ballVel, float dt)
        {
            ballVel.y += Gravity * dt;
            ballPos.y += ballVel.y * dt;

            // Стол на y=0
            if (ballPos.y - BallRadius < 0)
            {
                ballPos.y = BallRadius;
                ballVel.y = -ballVel.y * BounceFactor;
            }
        }
    }
}
